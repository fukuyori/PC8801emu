#!/usr/bin/env python3
"""Render all eight FM SSG-EG modes to fixed-ymfm reference states, not Forth PCM."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
SHA = '7c14828549bcfc0fde5347aa32518eb25386d68b'
COLUMNS = ['tick','eg_counter','attenuation','stage','raw_phase','applied_key',
           'key_sources','ssg_inverted','operator_raw','attack_rate','decay_rate',
           'sustain_rate','release_rate','sustain_level','total_level']


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_suite(path):
    suite = json.loads(path.read_bytes())
    if (suite.get('format_version') != 1 or suite.get('reference_revision') != SHA
            or suite.get('device') != 'YM2203 FM operator0 SSG-EG'
            or suite.get('time_unit') != 'fm_engine_tick' or suite.get('ticks_per_case') != 2048):
        raise ValueError('Unsupported suite header')
    cases = suite.get('cases')
    if not isinstance(cases, list) or len(cases) != 18:
        raise ValueError('Expected 8 modes and disabled for each of two profiles')
    pairs, names = set(), set()
    for case in cases:
        name, profile, mode = case['id'], case['profile'], case['initial_mode']
        if (not isinstance(name, str) or re.fullmatch(r'[a-z0-9_]+', name) is None
                or name in names or profile not in ('fast','slow_attack')
                or type(mode) is not int or not -1 <= mode < 8 or (profile, mode) in pairs):
            raise ValueError('Duplicate/invalid case')
        names.add(name)
        pairs.add((profile, mode))
        if not isinstance(case['events'], list) or not case['events']:
            raise ValueError('Missing events')
        previous = 0
        for event in case['events']:
            if set(event) != {'tick','register','value'} or any(type(v) is not int for v in event.values()):
                raise ValueError('Invalid event fields')
            if not previous <= event['tick'] < 2048 or not 0 <= event['register'] < 256 or not 0 <= event['value'] < 256:
                raise ValueError('Invalid event range/order')
            previous = event['tick']
        initial = {e['register']:e['value'] for e in case['events'] if e['tick'] == 0}
        if initial.get(0x90) != (0 if mode < 0 else 8|mode) or initial.get(0x50) != (31 if profile == 'fast' else 20):
            raise ValueError('Initial patch does not match mode/profile')
    return suite


def text_input(case):
    grouped = {}
    for event in case['events']:
        grouped.setdefault(event['tick'], []).append(event)
    lines = []
    for tick in range(2048):
        lines += [f'W {e["register"]} {e["value"]}' for e in grouped.get(tick, [])]
        lines.append(f'T {tick}')
    return ('\n'.join(lines)+'\n').encode('ascii')


def parse(data):
    rows = []
    for line in data.decode('ascii').splitlines():
        if re.fullmatch(r'(?:\s*-?\d+){15}\s*', line) is None:
            raise ValueError('Malformed native row')
        rows.append(tuple(map(int, line.split())))
    if len(rows) != 2048 or any(row[0] != i for i,row in enumerate(rows)):
        raise ValueError('Wrong state sequence length/order')
    return rows


def verify(case, rows):
    if any(not 0 <= row[2] <= 1023 or row[3] not in (1,2,3,4)
           or row[5] not in (0,1) or row[7] not in (0,1) for row in rows):
        raise ValueError('State outside expected bounds')
    # Entry key-on, key-off and re-key are independent of envelope shape.
    for tick, expected in ((0,1),(767,1),(768,0),(895,0),(896,1),(1792,0)):
        if rows[tick][5] != expected:
            raise ValueError('KEY edge not observed')
    if rows[1600][7] != 0:
        raise ValueError('Disabling SSG-EG failed to clear inversion at clock')
    mode = case['initial_mode']
    if mode < 0:
        if any(row[7] for row in rows):
            raise ValueError('Disabled control unexpectedly inverted')
        return
    if case['profile'] != 'fast':
        return
    window = rows[512:768]
    if mode & 1:
        expected = (512,1) if mode in (3,5) else (1023,0)
        if any((row[2],row[7]) != expected for row in window):
            raise ValueError('Hold mode failed final level/inversion')
    elif mode in (0,4):
        if sum(row[4] == 4936 for row in rows[1:768]) < 4:
            raise ValueError('Continuous reset-phase mode did not repeat multiple cycles')
    else:
        if {row[7] for row in window} != {0,1}:
            raise ValueError('Alternating mode did not alternate')
        if any(rows[t][4] != (rows[t-1][4]+4936)&0xffffffff for t in range(1,768)):
            raise ValueError('Alternating SSG-EG reset phase unexpectedly')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--zig', default='zig', help='Zig C++ compiler')
    parser.add_argument('--suite', type=Path, default=ROOT/'tests/audio/fm-ssgeg-cases.json')
    args = parser.parse_args()
    build = (ROOT/'.work/fm-ssgeg-reference').resolve()
    if not build.is_relative_to((ROOT/'.work').resolve()):
        parser.error('Build directory leaves .work')
    build.mkdir(parents=True, exist_ok=True)
    report = build/'result.json'
    report.unlink(missing_ok=True)
    suite = load_suite(args.suite)
    zig = shutil.which(args.zig)
    if zig is None:
        parser.error('--zig executable missing')
    env = os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local',
                       'TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        directory = build/folder
        directory.mkdir(exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe = build/('ssgeg.exe' if os.name=='nt' else 'ssgeg')
    command = [zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),
               str(ROOT/'tests/audio/reference/ssgeg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),
               str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    results = []
    negatives = 0
    for case in suite['cases']:
        source = build/(case['id']+'.input.txt')
        output = build/(case['id']+'.states.txt')
        source.write_bytes(text_input(case))
        run = subprocess.check_output([str(exe)],input=source.read_bytes(),cwd=ROOT,env=env,timeout=30)
        repeat = subprocess.check_output([str(exe)],input=source.read_bytes(),cwd=ROOT,env=env,timeout=30)
        if run != repeat:
            raise ValueError('Reference is not reproducible')
        rows = parse(run)
        verify(case, rows)
        broken = list(rows)
        row = list(broken[768]);row[5]=1;broken[768]=tuple(row)
        try:
            verify(case,broken)
        except ValueError:
            negatives += 1
        else:
            raise ValueError('Changed KEY edge accepted')
        output.write_bytes(run)
        results.append({'case_id':case['id'],'rows':len(rows),'input_sha256':digest(source),
                        'states_sha256':digest(output),'repeat_exact':True})
    data = {'reference_revision':SHA,'columns':COLUMNS,'cases':results,
            'rows':sum(r['rows'] for r in results),'negative_mutations_rejected':negatives,
            'suite_sha256':digest(args.suite),'wrapper_sha256':digest(ROOT/'tests/audio/reference/ssgeg.cpp'),
            'checker_sha256':digest(Path(__file__)),'manifest_sha256':digest(ROOT/'vendor/ymfm/manifest.json'),
            'executable_sha256':digest(exe),'command':command,
            'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),
            'forth_checked':False,'hardware_checked':False,'native_pcm_checked':False}
    report.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'{len(results)} reference cases / {data["rows"]} state rows reproducible; {negatives} negative edges rejected; Forth not checked')


if __name__=='__main__':
    main()
