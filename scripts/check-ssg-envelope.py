#!/usr/bin/env python3
"""Compare every SSG envelope shape/state with the fixed native ymfm engine."""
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


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def program():
    return f'''INCLUDE {(ROOT / 'src/audio/ssg-envelope.fs').as_posix()}
ONLY FORTH ALSO PC88-SSG ALSO PC88-SSG-ENVELOPE DEFINITIONS DECIMAL
CREATE R 16 ALLOT CREATE E /SSG-ENVELOPE ALLOT CREATE TONE /SSG-TONE ALLOT
: W {{ value reg -- }} value R reg + C! reg 13 = IF E SSG-ENVELOPE-RETRIGGER THEN ;
: SETUP {{ shape -- }} R 16 ERASE R E SSG-ENVELOPE-INIT R TONE SSG-TONE-INIT
 63 7 W 3 11 W shape 13 W 3 0 DO 16 I 8 + W LOOP ;
: RUN {{ | level -- }}
 16 0 DO I SETUP
  2048 0 DO
   I 55 = IF J 13 W THEN I 143 = IF J 240 OR 13 W THEN
   I 256 = IF 0 11 W THEN I 320 = IF 15 9 W THEN
   I 352 = IF 0 10 W THEN I 384 = IF 16 9 W 16 10 W THEN
   I 512 = IF 255 11 W 255 12 W THEN
   I 1024 = IF 1 11 W 0 12 W THEN I 1500 = IF J SETUP THEN
   TONE SSG-TONE-CLOCK E SSG-ENVELOPE-CLOCK E SSG-ENVELOPE-VOLUME TO level
   J . I . E SSG-ENVELOPE-COUNT@ . E SSG-ENVELOPE-STATE@ .
   3 0 DO 1 level I TONE SSG-OUTPUT . LOOP CR
  LOOP
 LOOP ; RUN BYE
'''


def rows(data):
    result = []
    for line in data.decode('ascii').splitlines():
        if re.fullmatch(r'(?:\s*\d+){7}\s*', line) is None:
            raise ValueError(f'Invalid oracle row: {line!r}')
        result.append(tuple(map(int, line.split())))
    if len(result) != 16 * 2048:
        raise ValueError('Unexpected number of rows')
    if any(row[:2] != (i // 2048, i % 2048) for i, row in enumerate(result)):
        raise ValueError('Shape/tick ordering differs')
    return result


def compare(expected, actual):
    if len(expected) != len(actual):
        raise ValueError('Row count differs')
    for i, (left, right) in enumerate(zip(expected, actual)):
        if left != right:
            raise ValueError(f'Row {i} differs: native {left}, Forth {right}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma', required=True, help='Forth Sigma executable')
    parser.add_argument('--zig', default='zig', help='Zig C++ compiler')
    args = parser.parse_args()
    sigma, zig = shutil.which(args.sigma), shutil.which(args.zig)
    if sigma is None or zig is None:
        parser.error('Both --sigma and --zig must exist')
    build = (ROOT / '.work/ssg-envelope').resolve()
    if not build.is_relative_to((ROOT / '.work').resolve()):
        parser.error('Build directory leaves .work')
    build.mkdir(parents=True, exist_ok=True)
    report = build / 'result.json'
    report.unlink(missing_ok=True)
    env = os.environ.copy()
    for key, folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global', 'ZIG_LOCAL_CACHE_DIR':'cache-local',
                        'TEMP':'tmp', 'TMP':'tmp', 'TMPDIR':'tmp'}.items():
        directory = build / folder
        directory.mkdir(exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable, str(ROOT / 'scripts/snapshot-ymfm.py'), '--verify'], cwd=ROOT, check=True)
    exe = build / ('envelope.exe' if os.name == 'nt' else 'envelope')
    command = [zig, 'c++', '-std=c++14', '-O2', '-I', str(ROOT / 'vendor/ymfm/src'),
               str(ROOT / 'tests/audio/reference/ssg-envelope.cpp'),
               str(ROOT / 'vendor/ymfm/src/ymfm_ssg.cpp'), '-o', str(exe)]
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    forth = build / 'dump.fs'
    forth.write_text(program(), encoding='utf-8', newline='\n')
    native = subprocess.check_output([str(exe)], cwd=ROOT, env=env, timeout=30)
    actual = subprocess.check_output([sigma, str(forth)], cwd=ROOT, timeout=30)
    expected, observed = rows(native), rows(actual)
    compare(expected, observed)
    repeated = subprocess.check_output([sigma, str(forth)], cwd=ROOT, timeout=30)
    compare(observed, rows(repeated))
    for index, column in ((55,2), (143,3), (12*2048+320,4), (15*2048+352,6)):
        mutated = list(observed)
        row = list(mutated[index])
        row[column] += 1
        mutated[index] = tuple(row)
        try:
            compare(expected, mutated)
        except ValueError:
            pass
        else:
            raise ValueError('Changed counter/state/amplitude was accepted')
    (build / 'oracle.txt').write_bytes(native)
    (build / 'forth.txt').write_bytes(actual)
    inputs = [ROOT / 'src/audio/ssg-envelope.fs', ROOT / 'src/audio/ssg-tone.fs',
              ROOT / 'tests/audio/reference/ssg-envelope.cpp', Path(__file__),
              ROOT / 'vendor/ymfm/manifest.json', forth]
    data = {'reference_revision':SHA, 'shapes':16, 'rows_exact':len(observed),
            'integer_values_exact':7*len(observed), 'integer_tolerance':0,
            'repeat_exact':True, 'negative_mutations_rejected':4,
            'canonical_sha256':hashlib.sha256(json.dumps(observed, separators=(',',':')).encode()).hexdigest(),
            'sigma_sha256':digest(Path(sigma)), 'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),
            'command':command, 'inputs_sha256':{str(p.relative_to(ROOT)):digest(p) for p in inputs},
            'hardware_checked':False, 'host_audio_checked':False}
    report.write_text(json.dumps(data, indent=2)+'\n', encoding='utf-8', newline='\n')
    print(f'{len(observed)} rows / {7*len(observed)} integers exact; repeat exact; 4 negatives rejected')
    print(data['canonical_sha256'])


if __name__ == '__main__':
    main()
