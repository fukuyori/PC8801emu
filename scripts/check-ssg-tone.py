#!/usr/bin/env python3
"""Compare Forth SSG tones/noise and OPN registers with fixed ymfm PCM."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import sys
import types

ROOT = Path(__file__).resolve().parents[1]
BASE = types.SimpleNamespace(**runpy.run_path(str(ROOT / 'scripts/check-audio-reference.py')))
CASE_IDS = ('ssg_three_tones', 'ssg_zero_and_one_tone_period',
            'ssg_mixer_gate_and_volume_mute', 'ssg_noise_lfsr', 'ssg_envelope_repeat_and_hold')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def program(case):
    text = '\n'.join([
        f'INCLUDE {(ROOT / "src/audio/opn-io.fs").as_posix()}',
        f'INCLUDE {(ROOT / "src/audio/ssg-noise.fs").as_posix()}',
        f'INCLUDE {(ROOT / "src/audio/ssg-envelope.fs").as_posix()}',
        'ONLY FORTH ALSO PC88-FM ALSO PC88-OPN ALSO PC88-SSG ALSO PC88-SSG-NOISE ALSO PC88-SSG-ENVELOPE DEFINITIONS DECIMAL',
        'CREATE FM-C /FM ALLOT CREATE OPN-C /OPN ALLOT CREATE TONE-C /SSG-TONE ALLOT',
        'CREATE NOISE-C /SSG-NOISE ALLOT',
        'CREATE ENV-C /SSG-ENVELOPE ALLOT VARIABLE ENV-LEVEL',
        'CREATE HELD 3 CELLS ALLOT',
        'FM-C FM-RESET FM-C OPN-C OPN-INIT OPN-C OPN>SSG + TONE-C SSG-TONE-INIT',
        'OPN-C OPN>SSG + NOISE-C SSG-NOISE-INIT',
        'OPN-C OPN>SSG + ENV-C SSG-ENVELOPE-INIT',
        ': UPDATE-TONE ( -- ) TONE-C SSG-TONE-CLOCK NOISE-C SSG-NOISE-CLOCK ENV-C SSG-ENVELOPE-CLOCK ENV-C SSG-ENVELOPE-VOLUME ENV-LEVEL ! 3 0 DO NOISE-C SSG-NOISE-BIT@ ENV-LEVEL @ I TONE-C SSG-OUTPUT HELD I CELLS + ! LOOP ;',
        ': ROW ( -- ) 3 0 DO HELD I CELLS + @ . LOOP CR ;',
        ': RUN ( -- )',
    ]) + '\n'
    events = {}
    for event in case['events']:
        if event['op'] != 'write_register' or not 0 <= event['register'] < 16:
            raise ValueError('Tone case contains an unsupported operation')
        events.setdefault(event['t'], []).append(event)
    # The renderer advances timer deadlines, applies explicit writes, then
    # calls generate(). SSG clocks inside generate, after same-time writes.
    for t in range(0, case['duration_clocks'], 4):
        for event in events.get(t, []):
            text += f' {event["register"]} {t} OPN-C OPN-ADDRESS! {event["value"]} {t} OPN-C OPN-DATA!\n'
            if event['register'] == 13:
                text += ' ENV-C SSG-ENVELOPE-RETRIGGER\n'
        if t % 16 == 0:
            text += ' UPDATE-TONE\n'
        text += ' ROW\n'
    return text + '; RUN BYE\n'


def parse(data):
    result = []
    for line in data.decode('ascii').splitlines():
        if re.fullmatch(r'\s*\d+\s+\d+\s+\d+\s*', line) is None:
            raise ValueError(f'Unexpected Forth output: {line!r}')
        result.append(tuple(map(int, line.split())))
    return result


def compare(expected, actual):
    if len(expected) != len(actual):
        raise ValueError(f'Frame count mismatch: {len(expected)} vs {len(actual)}')
    for i, (left, right) in enumerate(zip(expected, actual)):
        if left != right:
            raise ValueError(f'Frame {i} mismatch: ymfm {left}, Forth {right}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma', required=True, help='Forth Sigma executable')
    parser.add_argument('--reference-dir', type=Path, default=ROOT / '.work/audio-main-check',
                        help='Existing fixed ymfm rendering directory')
    args = parser.parse_args()
    sigma = shutil.which(args.sigma)
    if sigma is None:
        parser.error('--sigma executable does not exist')
    output = BASE.work_path(ROOT / '.work/ssg-tone')
    output.mkdir(parents=True, exist_ok=True)
    report = output / 'result.json'
    report.unlink(missing_ok=True)
    subprocess.run([sys.executable, str(ROOT / 'scripts/snapshot-ymfm.py'), '--verify'], check=True, cwd=ROOT)
    suite_path = ROOT / 'tests/audio/ssg-timer-cases.json'
    reference = BASE.work_path(args.reference_dir)
    BASE.check_reference(reference, suite_path)
    suite = BASE.load_json(suite_path)
    manifest = BASE.load_json(reference / 'render-manifest.json')
    entries = {item['case_id']: item for item in manifest['cases']}
    cases = {case['id']: case for case in suite['cases']}
    results = []
    for case_id in CASE_IDS:
        case = cases[case_id]
        samples, _ = BASE.verify_case(reference, entries[case_id], suite_path, suite, case)
        expected = [tuple(row[1:]) for row in samples]
        source = output / (case_id + '.fs')
        source.write_text(program(case), encoding='utf-8', newline='\n')
        run = subprocess.run([sigma, str(source)], check=True, capture_output=True, cwd=ROOT, timeout=90)
        (output / (case_id + '.txt')).write_bytes(run.stdout)
        actual = parse(run.stdout)
        compare(expected, actual)
        negative = list(actual)
        row = negative[len(negative) // 2]
        negative[len(negative) // 2] = (row[0] + 1, *row[1:])
        try:
            compare(expected, negative)
        except ValueError:
            pass
        else:
            raise ValueError('Changed sample was accepted')
        for changed in (actual[:-1], actual[1:] + actual[:1]):
            try:
                compare(expected, changed)
            except ValueError:
                pass
            else:
                raise ValueError('Truncated/shifted waveform was accepted')
        results.append({'case_id': case_id, 'frames_exact': len(actual),
                        'forth_program_sha256': digest(source),
                        'reference_metadata_sha256': entries[case_id]['metadata_sha256']})
    data = {'reference_revision': BASE.REVISION, 'cases': results,
            'frames_exact': sum(row['frames_exact'] for row in results),
            'integer_tolerance': 0, 'alignment_shift': 0, 'negative_mutations_rejected': 3 * len(results),
            'sigma_sha256': digest(Path(sigma)), 'checker_sha256': digest(Path(__file__)),
            'tone_source_sha256': digest(ROOT / 'src/audio/ssg-tone.fs'),
            'noise_source_sha256': digest(ROOT / 'src/audio/ssg-noise.fs'),
            'envelope_source_sha256': digest(ROOT / 'src/audio/ssg-envelope.fs'),
            'opn_source_sha256': digest(ROOT / 'src/audio/opn-io.fs'),
            'hardware_checked': False, 'host_audio_checked': False}
    report.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8', newline='\n')
    print(f'{data["frames_exact"]} frames exact across {len(results)} SSG cases; {data["negative_mutations_rejected"]} negatives rejected')


if __name__ == '__main__':
    main()
