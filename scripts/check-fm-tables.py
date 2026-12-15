#!/usr/bin/env python3
"""Compare Forth integer tables and DAC helpers against the fixed ymfm oracle."""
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


def extract_tables():
    text = (ROOT / "vendor/ymfm/src/ymfm_fm.ipp").read_text(encoding="utf-8")
    result = []
    for name in ("s_sin_table", "s_power_table"):
        match = re.search(r"\b" + name + r"\[256\]\s*=\s*\{(.*?)\};", text, re.S)
        if match is None:
            raise ValueError(f"Missing original table {name}")
        values = [int(v, 16) for v in re.findall(r"0x([0-9a-fA-F]+)", match[1])]
        if len(values) != 256:
            raise ValueError(f"Unexpected {name} length {len(values)}")
        if name == "s_power_table":
            values = [(v | 0x400) << 2 for v in values]
        result.append(values)
    return result


def forth_program():
    source = (ROOT / "src/audio/fm-tables.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM-TABLES DEFINITIONS DECIMAL\n"
    # Emit typed triples so a missing/duplicated/reordered line cannot pass.
    text += ': ROW { kind input value -- } kind EMIT SPACE input . value . CR ;\n'
    specs = [("S", 0, 256, "CELLS FM-SIN-TABLE + @"),
             ("P", 0, 256, "CELLS FM-POWER-TABLE + @"),
             ("W", 0, 1024, "FM-WAVE@"), ("A", 0, 8192, "FM-ATTEN>VOLUME"),
             ("E", -32768, 32768, "FM-DAC-ENCODE"),
             ("R", -32768, 32768, "FM-DAC-ROUNDTRIP"),
             ("D", 0, 8192, "FM-DAC-DECODE")]
    text += ': DUMP-ALL ( -- )\n'
    for kind, start, end, word in specs:
        text += f" {end} {start} DO {ord(kind)} I I {word} ROW LOOP\n"
    for value in (-2147483648, -100000, -32769, 32768, 100000, 2147483647):
        text += f" {ord('e')} {value} {value} FM-DAC-ENCODE ROW\n"
        text += f" {ord('r')} {value} {value} FM-DAC-ROUNDTRIP ROW\n"
    return text + ';\nDUMP-ALL BYE\n'


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([SPWAERDer])\s+(-?\d+)\s+(-?\d+)\s*", line)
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
    build = ROOT / ".work/fm-tables"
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
    executable = build / ("tables.exe" if os.name == "nt" else "tables")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/tables.cpp"), "-o", str(executable)]
    print("Building verification-only C++ oracle", flush=True)
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    program = build / "dump.fs"
    program.write_text(forth_program(), encoding="utf-8", newline="\n")
    oracle = subprocess.run([str(executable)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    actual = subprocess.run([sigma, str(program)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    (build / "oracle.txt").write_bytes(oracle)
    (build / "forth.txt").write_bytes(actual)
    expected, observed = rows(oracle), rows(actual)
    sine, power = extract_tables()
    if expected[:512] != [("S", i, value) for i, value in enumerate(sine)] + [("P", i, value) for i, value in enumerate(power)]:
        raise ValueError("Oracle output differs from original constant table extraction")
    compare(expected, observed)
    # A mutation must fail at an interior table value, not just at an endpoint.
    for index in (123, 256 + 173, 512 + 700):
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
    report = {"reference_revision": SHA, "rows_exact": len(observed), "table_elements_exact": 512,
              "negative_mutations_rejected": 3, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma,
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-tables.fs", ROOT / "tests/audio/reference/tables.cpp", program]}}
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; 512 table elements; 3 negative mutations rejected")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM table verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
