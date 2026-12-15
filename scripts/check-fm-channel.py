#!/usr/bin/env python3
"""Compare Forth channel algorithms0..7 against the fixed ymfm oracle."""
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
    source = (ROOT / "src/audio/fm-channel.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL\n"
    text += 'CREATE CH-REF-CTX /FM ALLOT CREATE CH-REF-SNAPSHOT /FM ALLOT CH-REF-CTX FM-RESET VARIABLE CH-REF-INDEX VARIABLE CH-REF-SEQUENCE\n'
    text += ': CH-REF-W ( value reg -- ) CH-REF-CTX FM-WRITE ;\n'
    text += ': CH-REF-ROW { kind index value -- } kind EMIT SPACE index . value . CR ;\n'
    text += ': CH-REF-PURE ( -- ) CH-REF-CTX /FM CH-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    text += ': CH-REF-INJECT { phase eg slot -- } phase 0 slot CH-REF-CTX FM-PHASE! eg 0 slot CH-REF-CTX FM-OPERATOR FM-OP-EG-ATTEN + ! ;\n'
    text += ': CH-REF-ONE { shift clip -- } 82 CH-REF-INDEX @ shift clip 0 CH-REF-CTX FM-CHANNEL-OUTPUT CH-REF-ROW 1 CH-REF-INDEX +! ;\n'
    text += ': CH-REF-ALL ( -- ) CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE\n'
    for shift in (0,1,2,7,15,31):
        for clip in (0,1,32767):
            text += f' {shift} {clip} CH-REF-ONE\n'
    text += ' CH-REF-PURE ;\n'
    text += ': CH-REF-PHASES { phase a b c d -- } phase 10 LSHIFT a 0 CH-REF-INJECT phase 3 * 37 + 10 LSHIFT 257 OR b 1 CH-REF-INJECT phase 5 * 253 + 10 LSHIFT 514 OR c 2 CH-REF-INJECT phase 7 * 511 + 10 LSHIFT 771 OR d 3 CH-REF-INJECT ;\n'
    text += ': CH-REF-TEMP-SNAP ( -- ) CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE 84 CH-REF-SEQUENCE @ 0 CH-REF-CTX FM-CHANNEL-SAMPLE CH-REF-ROW 67 CH-REF-SEQUENCE @ CH-REF-CTX FM-EG-COUNTER@ CH-REF-ROW 4 0 DO 65 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-EG-ATTEN@ CH-REF-ROW 83 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-EG-STAGE@ CH-REF-ROW 80 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-PHASE@ 10 RSHIFT CH-REF-ROW LOOP CH-REF-PURE 1 CH-REF-SEQUENCE +! ;\n'
    text += ': CH-REF-TEMPORAL { algorithm -- } CH-REF-CTX FM-RESET 34 164 CH-REF-W 105 160 CH-REF-W algorithm 176 CH-REF-W 4 0 DO I 1+ 48 0 I FM-OP-OFFSET + CH-REF-W I 8 * 64 0 I FM-OP-OFFSET + CH-REF-W 31 80 0 I FM-OP-OFFSET + CH-REF-W I 7 * 96 0 I FM-OP-OFFSET + CH-REF-W I 3 * 112 0 I FM-OP-OFFSET + CH-REF-W 31 128 0 I FM-OP-OFFSET + CH-REF-W LOOP 240 40 CH-REF-W 4096 0 DO I 768 = IF 0 40 CH-REF-W THEN I 1024 = IF 240 40 CH-REF-W THEN I 2048 = IF algorithm 1+ 4 MOD 176 CH-REF-W THEN I 3072 = IF 35 164 CH-REF-W 41 160 CH-REF-W THEN CH-REF-CTX FM-CHANNEL-CLOCK CH-REF-TEMP-SNAP LOOP ;\n'
    text += ': CH-REF-ONE-CH { shift clip ch -- } 82 CH-REF-INDEX @ shift clip ch CH-REF-CTX FM-CHANNEL-OUTPUT CH-REF-ROW 1 CH-REF-INDEX +! ;\n'
    text += ': CH-REF-ALL-CH { ch -- } CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE\n'
    for shift in (0,1,2,7,15,31):
        for clip in (0,1,32767):
            text += f' {shift} {clip} ch CH-REF-ONE-CH\n'
    text += ' CH-REF-PURE ;\n'
    text += ': CH-REF-INJECT-CH { phase eg ch slot -- } phase ch slot CH-REF-CTX FM-PHASE! eg ch slot CH-REF-CTX FM-OPERATOR FM-OP-EG-ATTEN + ! ;\n'
    text += ': CH-REF-EXT-PHASES { p ch a b c d -- } p ch 17 * + 10 LSHIFT ch 4 * 73 * OR a ch 0 CH-REF-INJECT-CH p 3 * 37 + ch 47 * + 10 LSHIFT ch 4 * 1+ 73 * OR b ch 1 CH-REF-INJECT-CH p 5 * 253 + ch 73 * + 10 LSHIFT ch 4 * 2 + 73 * OR c ch 2 CH-REF-INJECT-CH p 7 * 511 + ch 97 * + 10 LSHIFT ch 4 * 3 + 73 * OR d ch 3 CH-REF-INJECT-CH ;\n'
    text += ': CH-REF-NEW-TEMPORAL { algorithm -- } CH-REF-CTX FM-RESET 34 164 CH-REF-W 105 160 CH-REF-W algorithm 176 CH-REF-W 4 0 DO I 1+ 48 0 I FM-OP-OFFSET + CH-REF-W I 8 * 64 0 I FM-OP-OFFSET + CH-REF-W 31 80 0 I FM-OP-OFFSET + CH-REF-W I 7 * 96 0 I FM-OP-OFFSET + CH-REF-W I 3 * 112 0 I FM-OP-OFFSET + CH-REF-W 31 128 0 I FM-OP-OFFSET + CH-REF-W LOOP 240 40 CH-REF-W 4096 0 DO I 768 = IF 0 40 CH-REF-W THEN I 1024 = IF 240 40 CH-REF-W THEN I 2048 = IF algorithm 1+ 8 MOD 176 CH-REF-W THEN I 3072 = IF 35 164 CH-REF-W 41 160 CH-REF-W THEN CH-REF-CTX FM-CHANNEL-CLOCK CH-REF-TEMP-SNAP LOOP ;\n'
    text += ': CH-REF-DUMP ( -- ) 0 CH-REF-INDEX !\n'
    egs = [(0,0,0,0),(0,7,127,511),(0,0,897,0)]
    tls = [(0,0,0,0),(32,24,16,0),(0,1,0,16)]
    for algorithm in range(4):
        for eg, tl in zip(egs,tls):
            text += f' {algorithm} 176 CH-REF-W\n'
            for slot, value in enumerate(tl):
                text += f' {value} {64 + (0,8,4,12)[slot]} CH-REF-W\n'
            text += ' 1024 0 DO I ' + ' '.join(map(str,eg)) + ' CH-REF-PHASES CH-REF-ALL LOOP\n'
    boundaries = [(0,0,767,0),(767,0,767,0),(1023,)*4,(0x3fffff,0,0x3fffff,0),(0,767,767,0),(256,512,768,0)]
    for algorithm in range(4):
        text += f' {algorithm} 176 CH-REF-W\n'
        for offset in (0,8,4,12):
            text += f' 0 {64+offset} CH-REF-W\n'
        for phases in boundaries:
            for slot, phase in enumerate(phases):
                text += f' {(phase<<10) | (slot*257)} 0 {slot} CH-REF-INJECT\n'
            text += ' CH-REF-ALL\n'
    text += ' 0 CH-REF-SEQUENCE ! 0 CH-REF-TEMPORAL 1 CH-REF-TEMPORAL 2 CH-REF-TEMPORAL 3 CH-REF-TEMPORAL\n'
    text += ' CH-REF-CTX FM-RESET\n'
    for ch in range(3):
        for algorithm in range(8):
            for eg, tl in zip(egs,tls):
                text += f' {algorithm} {176+ch} CH-REF-W\n'
                for slot,value in enumerate(tl):
                    text += f' {value} {64+(0,8,4,12)[slot]+ch} CH-REF-W\n'
                text += f' {1024 if ch==0 else 256} 0 DO I {1 if ch==0 else 4} * {ch} ' + ' '.join(map(str,eg)) + f' CH-REF-EXT-PHASES {ch} CH-REF-ALL-CH LOOP\n'
    for ch in range(3):
        for algorithm in range(8):
            text += f' {algorithm} {176+ch} CH-REF-W\n'
            for offset in (0,8,4,12):
                text += f' 0 {64+offset+ch} CH-REF-W\n'
            for phases in boundaries:
                for slot,phase in enumerate(phases):
                    text += f' {(phase<<10)|(slot*257)} 0 {ch} {slot} CH-REF-INJECT-CH\n'
                text += f' {ch} CH-REF-ALL-CH\n'
    text += ' 4 CH-REF-NEW-TEMPORAL 5 CH-REF-NEW-TEMPORAL 6 CH-REF-NEW-TEMPORAL 7 CH-REF-NEW-TEMPORAL\n'
    for number,(clip,value) in enumerate((clip,value) for clip in (0,1,32767) for value in (-40000,-32769,-32768,-32767,-3,-2,-1,0,1,2,3,32766,32767,32768,40000)):
        text += f' 66 {number} {value} {clip} FM-CHANNEL-CLIP CH-REF-ROW\n'
    return text + ';\nCH-REF-DUMP BYE\n'


def algorithm_case(case, algorithm):
    BASE.require(case["id"] == f"fm_algorithm_{algorithm}", "Wrong channel case")
    BASE.require(case["duration_clocks"] == 262144, "Unexpected channel duration")
    registers = {}
    previous = 0
    for event in case["events"]:
        BASE.require(set(event) == {"t", "op", "register", "value"} and event["op"] == "write_register", "Unsupported channel event")
        previous = BASE.number(event["t"], previous, case["duration_clocks"] - 1, "channel event time")
        BASE.require(previous % 4 == 0, "Unaligned channel event")
        BASE.number(event["register"], 0, 255, "register"); BASE.number(event["value"], 0, 255, "value")
        if event["t"] == 0: registers[event["register"]] = event["value"]
        else: BASE.require(event["register"] == 0x28 and (event["t"],event["value"]) in [(1024,240),(131072,0)], "Unsupported key history")
    BASE.require(registers.get(0xb0) == algorithm, "Wrong algorithm/feedback")
    allowed = {0xa0,0xa4,0xb0,0x28}
    for slot, offset in enumerate((0,8,4,12)):
        patch = {0x30:(1,2,3,1)[slot],0x40:(32,24,16,0)[slot],0x50:31,0x60:0,0x70:0,0x80:15,0x90:0}
        for base, value in patch.items():
            BASE.require(registers.get(base+offset)==value,"Unsupported channel patch");allowed.add(base+offset)
    BASE.require(set(registers)<=allowed and registers.get(0xa4)==34 and registers.get(0xa0)==105,"Unsupported channel frequency/setup")
    BASE.require([(e["t"],e["value"]) for e in case["events"] if e["register"]==0x28]==[(1024,240),(131072,0)],"Wrong channel key history")


def native_program(case, slot):
    source = (ROOT / "src/audio/fm-channel.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL\n"
    text += 'CREATE OP-REF-CTX /FM ALLOT CREATE OP-REF-SNAPSHOT /FM ALLOT OP-REF-CTX FM-RESET VARIABLE OP-REF-NEXT-EVENT VARIABLE OP-REF-HELD\n'
    text += 'CREATE OP-REF-EVENTS\n'
    for event in case["events"]:
        text += f" {event['t']} , {event['value']} , {event['register']} ,\n"
    text += f': OP-REF-APPLY {{ time | entry -- }} BEGIN OP-REF-NEXT-EVENT @ {len(case["events"])} < WHILE OP-REF-NEXT-EVENT @ 3 * CELLS OP-REF-EVENTS + TO entry entry @ time > IF EXIT THEN entry @ time < IF -8911 THROW THEN entry CELL+ @ entry 2 CELLS + @ OP-REF-CTX FM-WRITE 1 OP-REF-NEXT-EVENT +! REPEAT ;\n'
    text += ': OP-REF-PURE ( -- ) OP-REF-CTX /FM OP-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    text += f': OP-REF-RUN ( -- ) 0 OP-REF-NEXT-EVENT ! 0 OP-REF-HELD ! {case["duration_clocks"]} 0 DO I OP-REF-APPLY I 72 MOD 0= IF OP-REF-CTX FM-CHANNEL-CLOCK OP-REF-CTX OP-REF-SNAPSHOT /FM MOVE 0 OP-REF-CTX FM-CHANNEL-SAMPLE OP-REF-HELD ! OP-REF-PURE THEN I . OP-REF-HELD @ . OP-REF-HELD @ FM-DAC-ROUNDTRIP . CR 4 +LOOP ;\nOP-REF-RUN BYE\n'
    return text


def native_cases(directory, build, sigma, env):
    directory = BASE.work_path(directory)
    suite_path = ROOT / "tests/audio/fm-cases.json"
    suite = BASE.load_json(suite_path)
    required = {"format_version": 1, "device": "ym2203", "reference_revision": SHA, "clock_hz": 3993600,
                "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX", "sample_step_clocks": 4,
                "initial_prescale": 6, "reset_each_case": True}
    BASE.require(all(type(suite.get(key)) is type(value) and suite.get(key) == value for key, value in required.items()), "Wrong channel suite header")
    manifest_path = directory / "render-manifest.json"
    manifest = BASE.load_json(manifest_path)
    BASE.require(manifest.get("reference_revision") == SHA, "Wrong reference manifest")
    entries = {}
    for entry in manifest["cases"]:
        BASE.validate_case_id(entry.get("case_id"))
        BASE.require(entry["case_id"] not in entries, "Duplicate reference case")
        entries[entry["case_id"]] = entry
    reports = []
    for slot in range(8):
        case = next(c for c in suite["cases"] if c["id"] == f"fm_algorithm_{slot}")
        algorithm_case(case, slot)
        negative_patch = []
        for register, value in [(0xb0, (slot+1) % 8), (0x40, 0),
                                (0x28, 0x10 << ((slot+1) % 4))]:
            altered = json.loads(json.dumps(case))
            event = next(e for e in altered["events"] if e["register"] == register)
            event["value"] = value
            try:
                algorithm_case(altered, slot)
            except ValueError:
                negative_patch.append(register)
            else:
                raise ValueError("Unsupported channel patch mutation accepted")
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
            BASE.require(clock == number * 4 and -32768 <= operator <= 32767, "Wrong Forth native timestamp/range")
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
                        "native_step_clocks": 72, "raw_channel_sha256": digest(json.dumps(raw).encode("ascii")),
                        "forth_pcm_sha256": digest(bytes(pcm)), "reference_pcm_sha256": digest(expected),
                        "program_sha256": digest(program.read_bytes()), "text_sha256": digest(output),
                        "reference_metadata_sha256": entries[case["id"]]["metadata_sha256"],
                        "negative_pcm_mutations_rejected": 2, "negative_patch_mutations_rejected": len(negative_patch), "normalization": False, "clock_offset": 0})
    return {"suite_sha256": digest(suite_path.read_bytes()), "reference_manifest_sha256": digest(manifest_path.read_bytes()),
            "cases": reports}


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([RTCASPB])\s+(-?\d+)\s+(-?\d+)\s*", line)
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
    parser.add_argument("--reference-dir", type=Path, default=ROOT / ".work/audio-main-check", help="Existing algorithm0..7 FM reference below .work")
    args = parser.parse_args()
    zig, sigma = shutil.which(args.zig), shutil.which(args.sigma)
    if zig is None or sigma is None:
        parser.error("Both --sigma and --zig executables must exist")
    build = ROOT / ".work/fm-channel"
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
    executable = build / ("channel.exe" if os.name == "nt" else "channel")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/channel.cpp"), str(ROOT / "vendor/ymfm/src/ymfm_ssg.cpp"),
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
    if digest(json.dumps(expected[:450992], separators=(",", ":")).encode("ascii")) != "61044e5ac010f4713f6d2417bb8b4de49a5097d62c68f7096bfac90829a60e69":
        raise ValueError("Original algorithm0..3 scalar prefix changed")
    compare(expected, observed)
    # A mutation must fail at an interior table value, not just at an endpoint.
    for index in (123, 100000, 450989, 450992 + 250000):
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
    report = {"reference_revision": SHA, "rows_exact": len(observed), "static_routing_rows": 887760,
              "negative_mutations_rejected": 4, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma, "sigma_sha256": digest(Path(sigma).read_bytes()),
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-channel.fs", ROOT / "src/audio/fm-operator.fs", ROOT / "src/audio/fm-state.fs", ROOT / "src/audio/fm-phase.fs", ROOT / "src/audio/fm-envelope.fs", ROOT / "src/audio/fm-tables.fs", ROOT / "tests/audio/reference/channel.cpp", program]}}
    report["native_channel_comparison"] = native_cases(args.reference_dir, build, sigma, env)
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; channel routing/shift/clip/tick values; 4 negative mutations rejected")
    print("PASS eight algorithm0..7 reference cases, 65536 frames each, native72/hold4 integer exact; 16 PCM and 24 patch negative cases rejected")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM channel verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
