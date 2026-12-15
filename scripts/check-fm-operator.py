#!/usr/bin/env python3
"""Compare Forth single-operator samples against the fixed ymfm oracle."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import struct
import types
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
SHA = "7c14828549bcfc0fde5347aa32518eb25386d68b"
FM = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-fm-reference.py")))
BASE = FM.BASE


def digest(data):
    return hashlib.sha256(data).hexdigest()


def forth_program():
    source = (ROOT / "src/audio/fm-operator.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR DEFINITIONS DECIMAL\n"
    text += 'CREATE OP-REF-CTX /FM ALLOT CREATE OP-REF-SNAPSHOT /FM ALLOT OP-REF-CTX FM-RESET VARIABLE OP-REF-SEQUENCE VARIABLE OP-REF-RAW-SEQUENCE\n'
    text += ': OP-REF-ROW { kind index value -- } kind EMIT SPACE index . value . CR ;\n'
    text += ': OP-REF-W ( value reg -- ) OP-REF-CTX FM-WRITE ;\n'
    text += ': OP-REF-CONFIG { eg tl -- } tl 64 OP-REF-W eg 0 0 OP-REF-CTX FM-OPERATOR FM-OP-EG-ATTEN + ! ;\n'
    text += ': OP-REF-SAVE ( -- ) OP-REF-CTX OP-REF-SNAPSHOT /FM MOVE ;\n'
    text += ': OP-REF-PURE ( -- ) OP-REF-CTX /FM OP-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    text += ': OP-REF-RAW { phase -- } 82 OP-REF-RAW-SEQUENCE @ phase 0 0 OP-REF-CTX FM-OPERATOR-SAMPLE OP-REF-ROW 1 OP-REF-RAW-SEQUENCE +! ;\n'
    text += ': OP-REF-PERIOD ( -- ) OP-REF-SAVE 1024 0 DO I OP-REF-RAW LOOP OP-REF-PURE ;\n'
    text += ': OP-REF-TEMP-SNAP ( -- ) OP-REF-SAVE 65 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-EG-ATTEN@ OP-REF-ROW 83 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-EG-STAGE@ OP-REF-ROW 80 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-PHASE@ OP-REF-ROW 67 OP-REF-SEQUENCE @ OP-REF-CTX FM-EG-COUNTER@ OP-REF-ROW 79 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-OPERATOR-OUTPUT OP-REF-ROW 69 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-OPERATOR-ATTEN@ OP-REF-ROW 81 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-OPERATOR-QUIET? 1 AND OP-REF-ROW OP-REF-PURE 1 OP-REF-SEQUENCE +! ;\n'
    text += ': OP-REF-TICK-EVENTS { tick -- } tick 128 = IF 63 64 OP-REF-W THEN tick 256 = IF 0 64 OP-REF-W THEN tick 384 = IF 0 40 OP-REF-W THEN tick 512 = IF 16 40 OP-REF-W THEN tick 700 = IF 127 64 OP-REF-W THEN tick 800 = IF 1 64 OP-REF-W THEN tick 1000 = IF 98 48 OP-REF-W THEN tick 1400 = IF 35 164 OP-REF-W 41 160 OP-REF-W THEN ;\n'
    text += ': OP-REF-TEMPORAL { ar -- } OP-REF-CTX FM-RESET 34 164 OP-REF-W 105 160 OP-REF-W 1 48 OP-REF-W ar 80 OP-REF-W 31 96 OP-REF-W 0 112 OP-REF-W 31 128 OP-REF-W 16 40 OP-REF-W OP-REF-CTX FM-EG-PREPARE OP-REF-TEMP-SNAP 2049 1 DO I OP-REF-TICK-EVENTS OP-REF-CTX FM-OPERATOR-CLOCK OP-REF-TEMP-SNAP LOOP ;\n'
    text += ': DUMP-ALL ( -- ) 0 OP-REF-RAW-SEQUENCE !\n'
    text += ' 128 0 DO 0 I OP-REF-CONFIG OP-REF-PERIOD LOOP\n'
    for eg in (0,1,7,8,15,127,511,512,895,896,897,1023):
        for tl in (0,1,63,126,127):
            text += f' {eg} {tl} OP-REF-CONFIG OP-REF-PERIOD\n'
    for tl in range(128):
        for delta in (-1,0,1):
            text += f' {max(0,min(1023,1023-tl*8+delta))} {tl} OP-REF-CONFIG '
            text += ' '.join(f'{phase} OP-REF-RAW' for phase in (0,255,256,511,512,767,768,1023))+'\n'
    text += ' 0 0 OP-REF-CONFIG '
    text += ' '.join(f'{phase} OP-REF-RAW' for phase in (0,255,256,511,512,767,768,1023,1024,2047,-1,-256))+'\n'
    text += ' 0 OP-REF-SEQUENCE !\n'
    # eg-major ordering matches C++.
    text += ' 1024 0 DO '
    for tl in (0,1,63,126,127):
        text += f'I {tl} OP-REF-CONFIG 101 OP-REF-SEQUENCE @ 0 0 OP-REF-CTX FM-OPERATOR-ATTEN@ OP-REF-ROW 1 OP-REF-SEQUENCE +! '
    text += 'LOOP\n'
    text += ' 1024 0 DO I 0 OP-REF-CONFIG 113 I 0 0 OP-REF-CTX FM-OPERATOR-QUIET? 1 AND OP-REF-ROW LOOP\n'
    text += ' 0 OP-REF-SEQUENCE ! 0 OP-REF-TEMPORAL 1 OP-REF-TEMPORAL 10 OP-REF-TEMPORAL 20 OP-REF-TEMPORAL 29 OP-REF-TEMPORAL 31 OP-REF-TEMPORAL\n'
    return text + ';\nDUMP-ALL BYE\n'


def isolated_case(case, slot):
    BASE.require(case["id"] == f"fm_single_operator_{slot + 1}", "Wrong isolated case")
    BASE.require(case["duration_clocks"] == 262144, "Unexpected isolated duration")
    registers = {}
    previous = 0
    for event in case["events"]:
        BASE.require(set(event) == {"t", "op", "register", "value"} and event["op"] == "write_register", "Unsupported isolated event")
        previous = BASE.number(event["t"], previous, case["duration_clocks"] - 1, "isolated event time")
        BASE.require(previous % 4 == 0, "Unaligned isolated event")
        BASE.number(event["register"], 0, 255, "register")
        BASE.number(event["value"], 0, 255, "value")
        if event["t"] == 0:
            registers[event["register"]] = event["value"]
        else:
            BASE.require(event["register"] == 0x28 and (event["t"], event["value"]) in
                         [(1024, 0x10 << slot), (131072, 0)], "Isolation changed after setup")
    BASE.require(registers.get(0xb0) == 7, "Isolation requires algorithm7/feedback0")
    allowed = {0xa0, 0xa4, 0xb0, 0x28}
    for number, offset in enumerate((0, 8, 4, 12)):
        expected = {0x30: 1, 0x40: 0 if number == slot else 127, 0x50: 31,
                    0x60: 0, 0x70: 0, 0x80: 15, 0x90: 0}
        for base, value in expected.items():
            BASE.require(registers.get(base + offset) == value, "Single carrier patch no longer isolated")
            allowed.add(base + offset)
    BASE.require(set(registers) <= allowed and registers.get(0xa4) == 34 and registers.get(0xa0) == 105,
                 "Unexpected isolated setup/frequency")
    BASE.require([(e["t"], e["value"]) for e in case["events"] if e["register"] == 0x28]
                 == [(1024, 0x10 << slot), (131072, 0)], "Wrong isolated key history")


def native_program(case, slot):
    source = (ROOT / "src/audio/fm-operator.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR DEFINITIONS DECIMAL\n"
    text += 'CREATE OP-REF-CTX /FM ALLOT CREATE OP-REF-SNAPSHOT /FM ALLOT OP-REF-CTX FM-RESET VARIABLE OP-REF-NEXT-EVENT VARIABLE OP-REF-HELD\n'
    text += 'CREATE OP-REF-EVENTS\n'
    for event in case["events"]:
        text += f" {event['t']} , {event['value']} , {event['register']} ,\n"
    text += f': OP-REF-APPLY {{ time | entry -- }} BEGIN OP-REF-NEXT-EVENT @ {len(case["events"])} < WHILE OP-REF-NEXT-EVENT @ 3 * CELLS OP-REF-EVENTS + TO entry entry @ time > IF EXIT THEN entry @ time < IF -8911 THROW THEN entry CELL+ @ entry 2 CELLS + @ OP-REF-CTX FM-WRITE 1 OP-REF-NEXT-EVENT +! REPEAT ;\n'
    text += ': OP-REF-PURE ( -- ) OP-REF-CTX /FM OP-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    text += f': OP-REF-RUN ( -- ) 0 OP-REF-NEXT-EVENT ! 0 OP-REF-HELD ! {case["duration_clocks"]} 0 DO I OP-REF-APPLY I 72 MOD 0= IF OP-REF-CTX FM-OPERATOR-CLOCK OP-REF-CTX OP-REF-SNAPSHOT /FM MOVE 0 {slot} OP-REF-CTX FM-OPERATOR-OUTPUT OP-REF-HELD ! OP-REF-PURE THEN I . OP-REF-HELD @ . OP-REF-HELD @ FM-DAC-ROUNDTRIP . CR 4 +LOOP ;\nOP-REF-RUN BYE\n'
    return text


def native_cases(directory, build, sigma, env):
    directory = BASE.work_path(directory)
    suite_path = ROOT / "tests/audio/fm-cases.json"
    suite = BASE.load_json(suite_path)
    required = {"format_version": 1, "device": "ym2203", "reference_revision": SHA, "clock_hz": 3993600,
                "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX", "sample_step_clocks": 4,
                "initial_prescale": 6, "reset_each_case": True}
    BASE.require(all(type(suite.get(key)) is type(value) and suite.get(key) == value for key, value in required.items()), "Wrong isolated suite header")
    manifest_path = directory / "render-manifest.json"
    manifest = BASE.load_json(manifest_path)
    BASE.require(manifest.get("reference_revision") == SHA, "Wrong reference manifest")
    entries = {}
    for entry in manifest["cases"]:
        BASE.validate_case_id(entry.get("case_id"))
        BASE.require(entry["case_id"] not in entries, "Duplicate reference case")
        entries[entry["case_id"]] = entry
    reports = []
    for slot in range(4):
        case = next(c for c in suite["cases"] if c["id"] == f"fm_single_operator_{slot+1}")
        isolated_case(case, slot)
        negative_isolation = []
        for register, value in [(0xb0, 6), (0x40 + (0, 8, 4, 12)[(slot+1) % 4], 0),
                                (0x28, 0x10 << ((slot+1) % 4))]:
            altered = json.loads(json.dumps(case))
            event = next(e for e in altered["events"] if e["register"] == register)
            event["value"] = value
            try:
                isolated_case(altered, slot)
            except ValueError:
                negative_isolation.append(register)
            else:
                raise ValueError("Unsupported isolation mutation accepted")
        samples, logs = BASE.verify_case(directory, entries[case["id"]], suite_path, suite, case)
        FM.verify_fm_case(case, samples, logs)
        expected = (directory / case["id"] / "samples.s32le").read_bytes()
        program = build / (case["id"] + ".fs")
        program.write_text(native_program(case, slot), encoding="utf-8", newline="\n")
        output = subprocess.run([sigma, str(program)], cwd=ROOT, env=env, check=True, capture_output=True, timeout=45).stdout
        (build / (case["id"] + ".txt")).write_bytes(output)
        lines = output.decode("ascii").splitlines()
        BASE.require(len(lines) == case["duration_clocks"] // 4, "Wrong Forth frame count")
        pcm = bytearray()
        raw = []
        dac = []
        for number, line in enumerate(lines):
            fields = line.split()
            BASE.require(len(fields) == 3, "Malformed Forth native output")
            clock, operator, converted = map(int, fields)
            BASE.require(clock == number * 4 and -8168 <= operator <= 8168, "Wrong Forth native timestamp/range")
            raw.append(operator)
            dac.append(converted)
            pcm.extend(struct.pack("<4i", converted, 0, 0, 0))
        BASE.require(all(raw[n] == raw[n-1] and dac[n] == dac[n-1] for n in range(1,len(raw)) if n % 18), "Forth hold changed between native updates")
        FM.compare_pcm(expected, bytes(pcm), case["id"])
        (build / (case["id"] + ".s32le")).write_bytes(pcm)
        # A single native PCM integer change and a one-frame temporal shift must fail.
        altered = bytearray(pcm)
        offset = next(n*16 for n, value in enumerate(dac) if value)
        struct.pack_into("<i", altered, offset, struct.unpack_from("<i", altered, offset)[0] + 1)
        for negative in (bytes(altered), bytes(pcm[16:] + pcm[:16])):
            try:
                FM.compare_pcm(expected, negative, "negative")
            except ValueError:
                pass
            else:
                raise ValueError("PCM mutation/one-frame shift accepted")
        reports.append({"case_id": case["id"], "frames": len(raw), "first_clock": 0, "sample_step_clocks": 4,
                        "native_step_clocks": 72, "raw_operator_sha256": digest(json.dumps(raw).encode("ascii")),
                        "forth_pcm_sha256": digest(bytes(pcm)), "reference_pcm_sha256": digest(expected),
                        "program_sha256": digest(program.read_bytes()), "text_sha256": digest(output),
                        "reference_metadata_sha256": entries[case["id"]]["metadata_sha256"],
                        "negative_pcm_mutations_rejected": 2, "negative_isolation_mutations_rejected": len(negative_isolation), "normalization": False, "clock_offset": 0})
    return {"suite_sha256": digest(suite_path.read_bytes()), "reference_manifest_sha256": digest(manifest_path.read_bytes()),
            "cases": reports}


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([ReEqQAOSPC])\s+(-?\d+)\s+(-?\d+)\s*", line)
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
    parser.add_argument("--reference-dir", type=Path, default=ROOT / ".work/audio-main-check", help="Existing isolated FM reference below .work")
    args = parser.parse_args()
    zig, sigma = shutil.which(args.zig), shutil.which(args.sigma)
    if zig is None or sigma is None:
        parser.error("Both --sigma and --zig executables must exist")
    build = ROOT / ".work/fm-operator"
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
    executable = build / ("operator.exe" if os.name == "nt" else "operator")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/operator.cpp"), str(ROOT / "vendor/ymfm/src/ymfm_ssg.cpp"),
               str(ROOT / "vendor/ymfm/src/ymfm_adpcm.cpp"), "-o", str(executable)]
    print("Building verification-only C++ oracle", flush=True)
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    program = build / "dump.fs"
    program.write_text(forth_program(), encoding="utf-8", newline="\n")
    oracle = subprocess.run([str(executable)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    actual = subprocess.run([sigma, str(program)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    (build / "oracle.txt").write_bytes(oracle)
    (build / "forth.txt").write_bytes(actual)
    expected, observed = rows(oracle), rows(actual)
    compare(expected, observed)
    # A mutation must fail at an interior table value, not just at an endpoint.
    for index in (123, 100000, len(observed) - 3):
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
    report = {"reference_revision": SHA, "rows_exact": len(observed), "raw_operator_rows": 195596,
              "negative_mutations_rejected": 3, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma, "sigma_sha256": digest(Path(sigma).read_bytes()),
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-operator.fs", ROOT / "src/audio/fm-state.fs", ROOT / "src/audio/fm-phase.fs", ROOT / "src/audio/fm-envelope.fs", ROOT / "src/audio/fm-tables.fs", ROOT / "tests/audio/reference/operator.cpp", program]}}
    report["native_isolated_comparison"] = native_cases(args.reference_dir, build, sigma, env)
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; raw operator/intermediate/tick values; 3 negative mutations rejected")
    print("PASS four isolated reference cases, 65536 frames each, native72/hold4 integer exact; 8 PCM and 12 isolation negative cases rejected")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM operator verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
