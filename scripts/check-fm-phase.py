#!/usr/bin/env python3
"""Compare Forth phase and frequency updates against the fixed ymfm oracle."""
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
    body = re.search(r"s_detune_adjustment\[32\]\[4\]\s*=\s*\{(.*?)\};", text, re.S)
    if body is None:
        raise ValueError("Missing original detune table")
    values = [int(v) for v in re.findall(r"\d+", body[1])]
    if len(values) != 128:
        raise ValueError("Wrong detune table size")
    return values


def forth_program():
    source = (ROOT / "src/audio/fm-phase.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE DEFINITIONS DECIMAL\n"
    text += ': ROW { kind input value -- } kind EMIT SPACE input . value . CR ;\n'
    text += 'CREATE ORACLE-CONTEXT /FM ALLOT ORACLE-CONTEXT FM-RESET\n'
    text += 'CREATE BOUNDARIES 0 , 1 , 2 , 127 , 128 , 255 , 256 , 511 , 512 , 617 , 809 , 1021 , 1023 , 1024 , 1535 , 2046 , 2047 ,\n'
    text += 'CREATE STARTS 0 , 1 , 1048575 , 4294967295 , 4294967290 ,\n'
    # The emitted M index is a running sequence, independent of packed FNUM gaps.
    text += 'VARIABLE SEQUENCE\n'
    text += ': BOUNDARY-ROWS { packed -- } 8 0 DO 16 0 DO 77 SEQUENCE @ packed J I FM-FREQ-STEP ROW 1 SEQUENCE +! LOOP LOOP ;\n'
    text += ': FREQ-WRITE { packed low -- } packed 8 RSHIFT low 4 OR ORACLE-CONTEXT FM-WRITE packed 255 AND low ORACLE-CONTEXT FM-WRITE ;\n'
    text += ': DUMP-ALL ( -- )\n'
    text += ' 32 0 DO 8 0 DO 68 J 8 * I + I J FM-DETUNE ROW LOOP LOOP\n'
    text += ' 16384 0 DO 75 I I FM-FREQ-KEYCODE ROW LOOP\n'
    text += ' 16384 0 DO 8 0 DO 83 J 8 * I + J I 1 FM-FREQ-STEP ROW LOOP LOOP\n'
    text += ' 0 SEQUENCE ! 8 0 DO 17 0 DO J 11 LSHIFT I CELLS BOUNDARIES + @ OR BOUNDARY-ROWS LOOP LOOP\n'
    for slot, packed, low in [(0, 8809, 169), (1, 9001, 170), (2, 9213, 168), (3, 8571, 162)]:
        text += f' {packed} {low} FREQ-WRITE 1 48 2 {slot} FM-OP-OFFSET + ORACLE-CONTEXT FM-WRITE\n'
    text += ' 64 39 ORACLE-CONTEXT FM-WRITE\n'
    text += ' 4 0 DO 67 I 2 I ORACLE-CONTEXT FM-PHASE-STEP@ ROW LOOP\n'
    text += ' ORACLE-CONTEXT FM-RESET 8809 160 FREQ-WRITE 1 48 ORACLE-CONTEXT FM-WRITE\n'
    text += ' 0 SEQUENCE ! 5 0 DO I CELLS STARTS + @ 0 0 ORACLE-CONTEXT FM-PHASE!\n'
    text += ' 4096 0 DO 0 0 ORACLE-CONTEXT FM-PHASE-CLOCK 84 SEQUENCE @ 0 0 ORACLE-CONTEXT FM-PHASE@ ROW 1 SEQUENCE +! LOOP LOOP\n'
    return text + ';\nDUMP-ALL BYE\n'


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([DKSMCT])\s+(-?\d+)\s+(-?\d+)\s*", line)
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
    build = ROOT / ".work/fm-phase"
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
    executable = build / ("phase.exe" if os.name == "nt" else "phase")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/phase.cpp"),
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
    detune = [("D", keycode * 8 + dt, (-1 if dt & 4 else 1) * table[keycode * 4 + (dt & 3)])
              for keycode in range(32) for dt in range(8)]
    if expected[:256] != detune:
        raise ValueError("Original detune table differs from actual oracle")
    compare(expected, observed)
    # Reject mutations in detune, keycode, and computed phase step.
    for index in (123, 256 + 1000, 256 + 16384 + 700):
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
    report = {"reference_revision": SHA, "rows_exact": len(observed), "table_elements_exact": 128,
              "negative_mutations_rejected": 3, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma, "sigma_sha256": digest(Path(sigma).read_bytes()),
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-phase.fs", ROOT / "src/audio/fm-state.fs", ROOT / "tests/audio/reference/phase.cpp", program]}}
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; 128 table elements; 3 negative mutations rejected")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM phase verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
