#!/usr/bin/env python3
"""Compare Forth attack/decay/sustain/release envelope updates against the fixed ymfm oracle."""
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
SHA = "7c14828549bcfc0fde5347aa32518eb25386d68b"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def extract_table():
    text = (ROOT / "vendor/ymfm/src/ymfm_fm.ipp").read_text(encoding="utf-8")
    body = re.search(r"s_increment_table\[64\]\s*=\s*\{(.*?)\};", text, re.S)
    if body is None:
        raise ValueError("Missing increment table")
    body = re.sub(r"//[^\n]*", "", body[1])
    values = [int(v, 16) for v in re.findall(r"0x[0-9a-fA-F]+", body)]
    if len(values) != 64:
        raise ValueError("Wrong increment table length")
    return values


def forth_program():
    source = (ROOT / "src/audio/fm-envelope.fs").as_posix()
    keys = [next(p for p in range(16384) if ((((p >> 10) & 15) << 1) | ((0xfe80 >> ((p >> 7) & 15)) & 1)) == k)
            for k in range(32)]
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE DEFINITIONS DECIMAL\n"
    text += ': ROW { kind input value -- } kind EMIT SPACE input . value . CR ;\n'
    text += 'CREATE ORACLE-CONTEXT /FM ALLOT ORACLE-CONTEXT FM-RESET\n'
    text += 'CREATE KEYS ' + ''.join(f'{v} , ' for v in keys).rstrip() + '\n'
    text += 'VARIABLE SEQUENCE VARIABLE RATE-SEQUENCE VARIABLE ALL-SEQUENCE\n'
    text += ': W ( value reg -- ) ORACLE-CONTEXT FM-WRITE ;\n'
    text += ': PREPARE ( -- ) ORACLE-CONTEXT FM-EG-PREPARE ;\n'
    text += ': SNAP ( -- ) 65 SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-ATTEN@ ROW 83 SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-STAGE@ ROW 80 SEQUENCE @ 0 0 ORACLE-CONTEXT FM-PHASE@ 10 RSHIFT ROW 67 SEQUENCE @ ORACLE-CONTEXT FM-EG-COUNTER@ ROW 1 SEQUENCE +! ;\n'
    text += ': TICK ( -- ) PREPARE ORACLE-CONTEXT FM-EG-CLOCK 0 0 ORACLE-CONTEXT FM-PHASE-CLOCK SNAP ;\n'
    text += ': FREQUENCY { packed -- } packed 8 RSHIFT 164 W packed 255 AND 160 W ;\n'
    text += ': SETUP { packed ar ksr sl -- } ORACLE-CONTEXT FM-RESET packed FREQUENCY 1 48 W ar ksr 6 LSHIFT OR 80 W sl 4 LSHIFT 128 W 16 40 W PREPARE ;\n'
    text += ': STATIC-RATES { packed ksr -- } packed FREQUENCY 32 0 DO I ksr 6 LSHIFT OR 80 W 82 RATE-SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-ATTACK-RATE@ ROW 1 RATE-SEQUENCE +! LOOP ;\n'
    text += ': ALL-SNAP-OP { ch slot -- } ALL-SEQUENCE @ 12 * ch 4 * + slot + { index -- } 88 index ch slot ORACLE-CONTEXT FM-EG-ATTEN@ ROW 89 index ch slot ORACLE-CONTEXT FM-EG-STAGE@ ROW 90 index ch slot ORACLE-CONTEXT FM-PHASE@ ROW 84 index ORACLE-CONTEXT FM-EG-COUNTER@ ROW 75 index ch slot ORACLE-CONTEXT FM-EG-KEY@ ROW 86 index ch slot ORACLE-CONTEXT FM-KEY@ 1 AND ROW 85 index ch slot ORACLE-CONTEXT FM-OPERATOR FM-OP-EG-INVERT + @ ROW ;\n'
    text += ': ALL-SNAP ( -- ) 3 0 DO 4 0 DO J I ALL-SNAP-OP LOOP LOOP 1 ALL-SEQUENCE +! ;\n'
    text += ': ALL-TICK ( -- ) PREPARE ORACLE-CONTEXT FM-EG-CLOCK ORACLE-CONTEXT FM-PHASE-CLOCK-ALL ALL-SNAP ;\n'
    text += ': ALL-CONFIG { ch packed -- } packed 8 RSHIFT 164 ch + W packed 255 AND 160 ch + W 4 0 DO I 1+ 48 ch I FM-OP-OFFSET + W 20 I 6 LSHIFT OR 80 ch I FM-OP-OFFSET + W I 7 * 1+ 96 ch I FM-OP-OFFSET + W I 5 * 112 ch I FM-OP-OFFSET + W I 1+ 4 LSHIFT ch 4 * I + OR 128 ch I FM-OP-OFFSET + W LOOP ;\n'
    text += ': DUMP-ALL ( -- )\n'
    text += ' 64 0 DO 8 0 DO 73 J 8 * I + J I FM-EG-INCREMENT@ ROW LOOP LOOP\n'
    text += ' 64 0 DO 32 0 DO 69 J 32 * I + J I FM-EG-EFFECTIVE-RATE ROW LOOP LOOP\n'
    text += ' 0 RATE-SEQUENCE ! 32 0 DO 4 0 DO J CELLS KEYS + @ I STATIC-RATES LOOP LOOP\n'
    text += ' 0 SEQUENCE ! 4 0 DO 32 0 DO 8809 I J 15 SETUP SNAP 512 0 DO TICK LOOP LOOP LOOP\n'
    text += ' 0 1 0 15 SETUP 65536 0 DO TICK LOOP\n'
    text += ' 8809 20 0 15 SETUP SNAP 200 0 DO TICK LOOP\n'
    text += ' 31 80 W PREPARE SNAP 100 0 DO TICK LOOP\n'
    text += ' 0 40 W PREPARE SNAP 20 80 W 16 40 W PREPARE SNAP 200 0 DO TICK LOOP\n'
    text += ' 0 31 0 0 SETUP SNAP 3 0 DO TICK LOOP\n'
    text += ' 0 RATE-SEQUENCE ! 32 0 DO 4 0 DO J CELLS KEYS + @ FREQUENCY I 6 LSHIFT 80 W 32 0 DO I 96 W I 112 W 100 RATE-SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-DECAY-RATE@ ROW 115 RATE-SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-SUSTAIN-RATE@ ROW 1 RATE-SEQUENCE +! LOOP LOOP LOOP\n'
    text += ' 16 0 DO I 4 LSHIFT 128 W 76 I 0 0 ORACLE-CONTEXT FM-EG-SUSTAIN-LEVEL@ ROW LOOP\n'
    # Full static keyscale sweep above; temporal sweeps use KSR0 and3.
    for kind in range(2):
        for ksr in (0, 3):
            text += f' 32 0 DO 8809 31 {ksr} {15 if kind == 0 else 0} SETUP I {96 if kind == 0 else 112} W PREPARE SNAP 512 0 DO TICK LOOP LOOP\n'
    for kind in range(2):
        text += f' 0 31 0 {15 if kind == 0 else 0} SETUP 1 {96 if kind == 0 else 112} W PREPARE 32768 0 DO TICK LOOP\n'
    text += ' 16 0 DO 0 31 0 I SETUP 31 96 W PREPARE SNAP 512 0 DO TICK LOOP LOOP\n'
    text += ' 0 31 0 14 SETUP 31 96 W PREPARE SNAP 24 0 DO TICK LOOP\n'
    text += ' 16 128 W PREPARE SNAP 3 0 DO TICK LOOP 31 112 W PREPARE SNAP 3 0 DO TICK LOOP\n'
    text += ' 0 112 W PREPARE SNAP 100 0 DO TICK LOOP 240 128 W PREPARE SNAP 3 0 DO TICK LOOP 0 40 W PREPARE SNAP\n'
    text += ' 0 31 0 14 SETUP SNAP 100 0 DO TICK LOOP 31 96 W PREPARE SNAP 12 0 DO TICK LOOP\n'
    text += ' 0 96 W PREPARE SNAP 200 0 DO TICK LOOP 0 128 W PREPARE SNAP 3 0 DO TICK LOOP\n'
    text += ' 0 RATE-SEQUENCE ! 32 0 DO 4 0 DO J CELLS KEYS + @ FREQUENCY I 6 LSHIFT 80 W 16 0 DO I 128 W 114 RATE-SEQUENCE @ 0 0 ORACLE-CONTEXT FM-EG-RELEASE-RATE@ ROW 1 RATE-SEQUENCE +! LOOP LOOP LOOP\n'
    for ksr in (0,3):
        text += f' 16 0 DO 8809 31 {ksr} 15 SETUP I 240 OR 128 W 0 40 W PREPARE SNAP 512 0 DO TICK LOOP LOOP\n'
    text += ' 0 31 0 15 SETUP 0 40 W PREPARE 65536 0 DO TICK LOOP\n'
    text += ' 0 31 0 15 SETUP 0 40 W PREPARE SNAP 200 0 DO TICK LOOP\n'
    text += ' 255 128 W PREPARE SNAP 120 0 DO TICK LOOP 240 128 W PREPARE SNAP 8192 0 DO TICK LOOP\n'
    text += ' 20 80 W 16 40 W PREPARE SNAP 100 0 DO TICK LOOP\n'
    text += ' ORACLE-CONTEXT FM-RESET 0 8809 ALL-CONFIG 1 9001 ALL-CONFIG 2 9213 ALL-CONFIG PREPARE 0 ALL-SEQUENCE ! ALL-SNAP\n'
    text += ' 3 0 DO 16 0 DO I 4 LSHIFT J OR 40 W ALL-SNAP PREPARE ALL-SNAP 5 0 DO ALL-TICK LOOP I 4 LSHIFT J OR 40 W PREPARE ALL-SNAP 7 0 DO ALL-TICK LOOP LOOP LOOP\n'
    text += ' 243 40 W PREPARE ALL-SNAP 20 40 W PREPARE ALL-SNAP\n'
    text += ' 0 40 W 16 40 W ALL-SNAP PREPARE ALL-SNAP 0 40 W PREPARE ALL-SNAP 16 40 W PREPARE ALL-SNAP\n'
    text += ' 3 0 DO 240 I OR 40 W LOOP PREPARE ALL-SNAP\n'
    text += ' 3 0 DO 4 0 DO 4294967280 J 4 * + I + J I ORACLE-CONTEXT FM-PHASE! LOOP LOOP ALL-SNAP\n'
    text += ' 1000 0 DO ALL-TICK LOOP\n'
    return text + ';\nDUMP-ALL BYE\n'


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([IERASPCLdsrXYZTKVU])\s+(-?\d+)\s+(-?\d+)\s*", line)
        if not match:
            raise ValueError(f"Unexpected output line: {line!r}")
        result.append((match[1], int(match[2]), int(match[3])))
    return result


def compare(expected, actual):
    if len(expected) != len(actual):
        raise ValueError(f"Result length differs: {len(expected)} vs {len(actual)}")
    for index, (left, right) in enumerate(zip(expected, actual)):
        if left != right:
            raise ValueError(f"Row {index} differs: oracle {left}, Forth {right}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Forth Sigma executable")
    parser.add_argument("--zig", default="zig", help="Zig C++14 compiler executable")
    args = parser.parse_args()
    zig, sigma = shutil.which(args.zig), shutil.which(args.sigma)
    if zig is None or sigma is None:
        parser.error("Both --sigma and --zig executables must exist")
    build = ROOT / ".work/fm-envelope"
    build.mkdir(parents=True, exist_ok=True)
    if not build.resolve().is_relative_to((ROOT / ".work").resolve()):
        parser.error("Build directory leaves .work")
    env = os.environ.copy()
    for key, directory in {"ZIG_GLOBAL_CACHE_DIR": build / "cache-global",
                           "ZIG_LOCAL_CACHE_DIR": build / "cache-local",
                           "TEMP": build / "tmp", "TMP": build / "tmp", "TMPDIR": build / "tmp"}.items():
        directory.mkdir(exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
    executable = build / ("envelope.exe" if os.name == "nt" else "envelope")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/envelope.cpp"),
               str(ROOT / "vendor/ymfm/src/ymfm_ssg.cpp"), str(ROOT / "vendor/ymfm/src/ymfm_adpcm.cpp"),
               "-o", str(executable)]
    print("Building verification-only C++ oracle", flush=True)
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    program = build / "dump.fs"
    program.write_text(forth_program(), encoding="utf-8", newline="\n")
    oracle = subprocess.run([str(executable)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    actual = subprocess.run([sigma, str(program)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    (build / "oracle.txt").write_bytes(oracle)
    (build / "forth.txt").write_bytes(actual)
    expected, observed = rows(oracle), rows(actual)
    table = extract_table()
    increments = [("I", r * 8 + i, (table[r] >> (4 * i)) & 15) for r in range(64) for i in range(8)]
    if expected[:512] != increments:
        raise ValueError("Original increment table differs from actual oracle")
    if digest(json.dumps(expected[:533488], separators=(",", ":")).encode("ascii")) != "b44dd61ea845ef278239b8c16b00f1b9424aa1fbc6b5ad7d8b767c642d9e527c":
        raise ValueError("Original attack baseline prefix changed")
    if digest(json.dumps(expected[:1101160], separators=(",", ":")).encode("ascii")) != "a5484c1f07cd0de121076941fa159b1eee77e45c0a69d5c5cc28596e91e7bb21":
        raise ValueError("Original attack/decay/sustain baseline prefix changed")
    compare(expected, observed)
    # Reject increment/rate/temporal-state mutations.
    for index in (123, 512 + 1000, 512 + 2048 + 4096 + 1000, 533488 + 123, 533488 + 8208 + 1000, 1101160 + 123, len(observed) - 5, len(observed) - 3):
        negative = observed.copy()
        kind, value, result = negative[index]
        negative[index] = (kind, value, result + 1)
        try:
            compare(expected, negative)
        except ValueError:
            pass
        else:
            raise ValueError("Negative mutation was not rejected")
    canonical = json.dumps(observed, separators=(",", ":")).encode("ascii")
    report = {"reference_revision": SHA, "rows_exact": len(observed), "table_elements_exact": 64,
              "negative_mutations_rejected": 8, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma, "sigma_sha256": digest(Path(sigma).read_bytes()),
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-envelope.fs", ROOT / "src/audio/fm-phase.fs", ROOT / "src/audio/fm-state.fs", ROOT / "tests/audio/reference/envelope.cpp", program]}}
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; 64 table elements; 8 negative mutations rejected")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM envelope verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
