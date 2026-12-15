#!/usr/bin/env python3
"""Check SSG/timer reference artifacts and a separate derived fixed-BEEP model."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / ".work"
REVISION = "7c14828549bcfc0fde5347aa32518eb25386d68b"
OUTPUTS = ["fm", "ssg_a", "ssg_b", "ssg_c"]
# SSG amplitude values and the independently evaluated clock/envelope rules are
# derived from Aaron Giles's ymfm_ssg.cpp, pinned above. Copyright (c) 2021,
# Aaron Giles; BSD-3-Clause. Its full copyright, conditions and disclaimer are
# retained in vendor/ymfm/LICENSE and the unchanged vendor/ymfm/src/ymfm_ssg.cpp.
# Other code in this checker is MIT-licensed PC8801emu project code.
AMPLITUDES = (0, 32, 78, 141, 178, 222, 262, 306, 369, 441, 509, 585, 701, 836, 965, 1112,
              1334, 1595, 1853, 2146, 2576, 3081, 3576, 4135, 5000, 6006, 7023, 8155,
              9963, 11976, 14132, 16382)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def work_path(path):
    path = Path(path).resolve()
    require(path.is_relative_to(WORK.resolve()) and path.is_relative_to(ROOT) and path != WORK.resolve(),
            f"Path must be below repository .work: {path}")
    return path


def load_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def number(value, low, high, name):
    require(type(value) is int and low <= value <= high, f"Invalid {name}: {value!r}")
    return value


def verify_hash(path, expected):
    require(isinstance(expected, str) and re.fullmatch(r"[0-9a-f]{64}", expected) is not None,
            f"Missing/invalid SHA-256 for {path}")
    data = path.read_bytes()
    require(digest(data) == expected, f"SHA-256 mismatch: {path}")
    return data


def case_input(case):
    lines = [f"YMFM_RENDER_V1 3993600 {case['duration_clocks']} 4 {len(case['events'])}"]
    for event in case["events"]:
        if event["op"] == "write_register":
            lines.append(f"{event['t']} W {event['register']} {event['value']}")
        elif event["op"] == "read_status":
            lines.append(f"{event['t']} R {event['mask']} {event['expected']}")
        else:
            raise ValueError(f"Unsupported reference event: {event}")
    return ("\n".join(lines) + "\n").encode("ascii")


def validate_case_id(case_id):
    require(isinstance(case_id, str) and re.fullmatch(r"[A-Za-z0-9_-]+", case_id) is not None,
            f"Invalid case id: {case_id!r}")


def verify_case(reference_dir, entry, suite_path, suite, case):
    """Verify the stored header/hash chain before interpreting any PCM/log data."""
    case_id = case["id"]
    validate_case_id(case_id)
    require(entry.get("case_id") == case_id, "Manifest case id mismatch")
    metadata_path = work_path(ROOT / entry["metadata"])
    require(metadata_path == work_path(reference_dir / case_id / "metadata.json"), "Unexpected metadata path")
    metadata = json.loads(verify_hash(metadata_path, entry.get("metadata_sha256")))
    duration = number(case["duration_clocks"], 4, 40000000, "duration")
    require(duration % 4 == 0, "Invalid sample boundary")
    fixed = {
        "reference_revision": REVISION, "case_id": case_id, "clock_hz": 3993600,
        "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX", "initial_prescale": 6,
        "sample_step_clocks": 4, "first_sample_clock": 0, "duration_clocks": duration,
        "frames": duration // 4, "channels": OUTPUTS, "sample_format": "s32le-interleaved",
        "status": "rendered; expectations not yet checked",
    }
    require(isinstance(metadata, dict), "Invalid reference metadata")
    for key, expected in fixed.items():
        require(type(metadata.get(key)) is type(expected) and metadata.get(key) == expected,
                f"Missing/mismatched metadata header {key}: {case_id}")
    require(Path(metadata.get("suite", "")).resolve() == suite_path.resolve(), "Input suite path mismatch")
    verify_hash(suite_path, metadata.get("suite_sha256"))
    for key, path in {
        "vendor_manifest_sha256": ROOT / "vendor/ymfm/manifest.json",
        "renderer_source_sha256": ROOT / "tests/audio/reference/render.cpp",
        "controller_source_sha256": ROOT / "scripts/render-ymfm.py",
    }.items():
        verify_hash(path, metadata.get(key))
    for key in ("compiler", "compiler_version", "platform", "machine"):
        require(isinstance(metadata.get(key), str) and bool(metadata[key]), f"Missing provenance: {key}")
    command = metadata.get("compile_command")
    require(isinstance(command, list) and len(command) >= 3 and command[-2] == "-o", "Missing compiler command")
    verify_hash(work_path(command[-1]), metadata.get("executable_sha256"))
    files = metadata.get("artifacts")
    require(isinstance(files, dict) and set(files) == {"pcm", "events", "input"}, "Missing artifacts")
    data = {}
    for kind, name in (("pcm", "samples.s32le"), ("events", "events.jsonl"), ("input", "input.txt")):
        record = files[kind]
        path = work_path(ROOT / record["path"])
        require(path == work_path(reference_dir / case_id / name), f"Unexpected {kind} artifact path")
        data[kind] = verify_hash(path, record.get("sha256"))
        require(type(record.get("bytes")) is int and len(data[kind]) == record["bytes"], f"Size mismatch: {path}")
    require(data["input"] == case_input(case), "Renderer input does not match JSON events")
    require(len(data["pcm"]) == duration // 4 * 16, "PCM size/header mismatch")
    samples = list(struct.iter_unpack("<4i", data["pcm"]))
    logs = [json.loads(line) for line in data["events"].splitlines()]
    require(type(metadata.get("log_records")) is int and len(logs) == metadata["log_records"], "Log record count mismatch")
    previous = 0
    for event in logs:
        require(isinstance(event, dict) and isinstance(event.get("type"), str), "Invalid device log")
        previous = number(event.get("t"), previous, duration - 1, "log time")
    return samples, logs


def window(values, item, duration):
    start = number(item.get("from", 0), 0, duration - 1, "window start")
    end = number(item.get("until", duration), start + 1, duration, "window end")
    require(start % 4 == end % 4 == 0, "Unaligned expectation window")
    return values[start // 4:end // 4]


def check_period(values, period_clocks, label):
    period = number(period_clocks, 8, 40000000, "period")
    require(period % 8 == 0, "Square-wave period must have aligned half-periods")
    count = period // 4
    require(len(values) >= 2 * count and len(set(values)) == 2, f"No complete square wave: {label}")
    require(values[count:] == values[:-count], f"Periodic samples mismatch: {label}")
    edges = [n for n in range(1, len(values)) if values[n] != values[n - 1]]
    require(len(edges) >= 3 and all(b - a == count // 2 for a, b in zip(edges, edges[1:])),
            f"Half-period mismatch: {label}")


def check_logs(case, logs):
    allowed = {"write_register", "read_status", "timer_set", "timer_cancel", "timer_expire",
               "busy_end", "irq", "external_read", "external_write"}
    require(all(event["type"] in allowed for event in logs), "Unknown log record type")
    observed = []
    for event in logs:
        if event["type"] == "write_register":
            observed.append({"t": event["t"], "op": "write_register", "register": event["register"], "value": event["value"]})
        elif event["type"] == "read_status":
            value = number(event.get("value"), 0, 255, "status byte")
            observed.append({"t": event["t"], "op": "read_status", "mask": event["mask"], "expected": event["expected"]})
            require(value & event["mask"] == event["expected"], f"Status mismatch at {event['t']}")
    require(observed == case["events"], "Explicit event log does not match input")
    writes = [event for event in case["events"] if event["op"] == "write_register"]
    busy = [(event["t"], event.get("deadline")) for event in logs if event["type"] == "busy_end"]
    require(busy == [(event["t"], event["t"] + 192) for event in writes], "BUSY scheduling mismatch")
    busy_until = 0
    for event in logs:
        if event["type"] == "busy_end":
            busy_until = event["deadline"]
        elif event["type"] == "read_status":
            require(bool(event["value"] & 128) == (event["t"] < busy_until), "BUSY state mismatch")
    expected = case["expect"]
    require(expected.get("irq_initial", False) is False, "Unsupported non-reset initial IRQ")
    irq = [{"t": event["t"], "asserted": event["asserted"]} for event in logs if event["type"] == "irq"]
    require(all(type(event["asserted"]) is bool for event in irq), "Invalid IRQ state")
    require(irq == expected.get("irq_edges", []), "IRQ edge sequence mismatch")
    pending = {0: None, 1: None}
    started = set()
    for event in logs:
        if not event["type"].startswith("timer_"):
            continue
        timer = number(event.get("timer"), 0, 1, "timer index")
        if event["type"] == "timer_cancel":
            pending[timer] = None
        elif event["type"] == "timer_set":
            deadline = number(event.get("deadline"), event["t"] + 1, 1 << 63, "timer deadline")
            key = "timer_a_period_clocks" if timer == 0 else "timer_b_period_clocks"
            require(key in expected, "Unexpected active timer")
            require(deadline - event["t"] == expected[key], "Timer period mismatch")
            if timer == 1 and timer not in started:
                require(event["t"] == expected["timer_b_first_start_clocks"], "Unexpected initial timer-B start")
            started.add(timer)
            pending[timer] = deadline
        else:
            require(pending[timer] == event["t"], "Expired an unscheduled/cancelled timer")
            pending[timer] = None
    require(all(due is None or due >= case["duration_clocks"] for due in pending.values()), "Missing timer expiry")


def ssg_model(case, mode):
    """Independent expectation arithmetic for the two fixed SSG noise/envelope cases."""
    registers = [0] * 16
    events = iter(case["events"])
    event = next(events, None)
    noise_state = case["expect"].get("noise", {}).get("initial_lfsr", 1)
    noise_count = envelope_count = envelope_state = held = 0
    output = []
    for time in range(0, case["duration_clocks"], 4):
        while event is not None and event["t"] == time:
            require(event["op"] == "write_register" and event["register"] < 16, "Unsupported SSG model event")
            registers[event["register"]] = event["value"]
            if event["register"] == 13:
                envelope_state = 0  # Shape writes do not reset the period counter.
            event = next(events, None)
        if time % 16 == 0:
            if mode == "noise":
                noise_count += 1
                if noise_count // 2 >= (registers[6] & 31) and noise_count != 1:
                    noise_state = (noise_state >> 1) | (((noise_state ^ (noise_state >> 3)) & 1) << 16)
                    noise_count = 0
                held = 16382 if noise_state & 1 else 0
            else:
                envelope_count += 1
                if envelope_count >= (registers[11] | (registers[12] << 8)):
                    envelope_state += 1
                    envelope_count = 0
                shape = registers[13]
                cont, attack, alternate, hold = [(shape >> bit) & 1 for bit in (3, 2, 1, 0)]
                if (hold or not cont) and envelope_state >= 32:
                    envelope_state = 32
                    level = 31 if (attack ^ alternate) & cont else 0
                else:
                    if alternate:
                        attack ^= (envelope_state >> 5) & 1
                    level = (envelope_state & 31) ^ (0 if attack else 31)
                held = AMPLITUDES[level]
        output.append(held)
    return output


def check_ssg(case, samples, logs):
    supported = {"silent_outputs", "periods", "constant_windows", "noise", "envelopes",
                 "timer_a_period_clocks", "timer_b_first_start_clocks", "timer_b_period_clocks", "irq_initial", "irq_edges"}
    expected = case["expect"]
    require(set(expected) <= supported, f"Unsupported expectations: {sorted(set(expected) - supported)}")
    channels = {name: [sample[n] for sample in samples] for n, name in enumerate(OUTPUTS)}
    for name in expected.get("silent_outputs", []):
        require(name in channels and all(value == 0 for value in channels[name]), f"Not silent: {name}")
    for item in expected.get("constant_windows", []):
        values = window(channels[item["output"]], item, case["duration_clocks"])
        require(all(value == item["value"] for value in values), f"Constant window mismatch: {item}")
    for item in expected.get("periods", []):
        values = window(channels[item["output"]], item, case["duration_clocks"])
        check_period(values, item["period_clocks"], item["output"])
        if "low" in item and "high" in item:
            require(set(values) == {item["low"], item["high"]}, "Tone amplitude mismatch")
    if "noise" in expected:
        noise = expected["noise"]
        require(noise["bits"] == 17 and noise["xor_taps"] == [0, 3] and noise["shift"] == "right"
                and noise["initial_lfsr"] == 1 and noise["low"] == 0 and noise["high"] == 16382,
                "Unsupported noise expectation")
        period = next(event["value"] for event in case["events"] if event.get("register") == 6)
        require(noise["update_clocks"] == 32 * max(1, period & 31), "Noise update interval mismatch")
        require(channels[noise["output"]] == ssg_model(case, "noise"), "Noise LFSR/held samples mismatch")
    if "envelopes" in expected:
        require(channels["ssg_a"] == ssg_model(case, "envelope"), "Envelope levels/held samples mismatch")
        period_low = next(event["value"] for event in case["events"] if event.get("register") == 11)
        period_high = next(event["value"] for event in case["events"] if event.get("register") == 12)
        step = 16 * max(1, period_low | (period_high << 8))
        for item in expected["envelopes"]:
            window(channels[item["output"]], item, case["duration_clocks"])
            require(item["shape"] in (12, 9), "Unsupported envelope shape case")
            require(item["step_clocks"] == step and item["steps"] == 32, "Envelope step mismatch")
            shape_events = [event for event in case["events"] if event.get("register") == 13 and event["t"] <= item["from"]]
            require(shape_events and shape_events[-1]["value"] == item["shape"], "Envelope shape mismatch")
            require(item["direction"] == ("rising" if item["shape"] & 4 else "falling"), "Envelope direction mismatch")
            if "repeat_clocks" in item:
                require(item["repeat_clocks"] == step * 32, "Envelope repeat interval mismatch")
            if "hold_value" in item:
                require(item["hold_value"] == 0 and channels[item["output"]][-1] == 0, "Envelope hold mismatch")
    check_logs(case, logs)


def check_reference(reference_dir, suite_path):
    reference_dir = work_path(reference_dir)
    suite_path = suite_path.resolve()
    suite = load_json(suite_path)
    fixed = {"format_version": 1, "device": "ym2203", "reference_revision": REVISION,
             "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
             "sample_step_clocks": 4, "initial_prescale": 6, "reset_each_case": True}
    require(isinstance(suite, dict) and all(type(suite.get(key)) is type(value) and suite.get(key) == value
                                          for key, value in fixed.items()), "Wrong reference suite header")
    require(isinstance(suite.get("cases"), list) and bool(suite["cases"]), "Missing suite cases")
    manifest = load_json(reference_dir / "render-manifest.json")
    require(isinstance(manifest, dict) and manifest.get("reference_revision") == REVISION
            and isinstance(manifest.get("cases"), list), "Missing render manifest header")
    entries = {}
    for entry in manifest["cases"]:
        require(isinstance(entry, dict), "Invalid render manifest entry")
        validate_case_id(entry.get("case_id"))
        require(entry["case_id"] not in entries, "Duplicate manifest case")
        entries[entry["case_id"]] = entry
    results = []
    seen = set()
    for case in suite["cases"]:
        require(isinstance(case, dict), "Invalid suite case")
        validate_case_id(case.get("id"))
        require(case["id"] not in seen, "Duplicate suite case")
        seen.add(case["id"])
        require(case["id"] in entries, f"Missing generated case: {case['id']}")
        samples, logs = verify_case(reference_dir, entries[case["id"]], suite_path, suite, case)
        check_ssg(case, samples, logs)
        results.append({"case_id": case["id"], "frames": len(samples), "result": "exact expectations passed"})
    return results


def check_beep(suite_path, output_dir):
    suite = load_json(suite_path)
    require(suite.get("device") == "pc88_beep" and suite.get("clock_hz") == 3993600
            and suite.get("sample_step_clocks") == 4 and suite.get("reset_each_case") is True
            and suite.get("time_unit") == "input_clock"
            and suite.get("reference_revision") == "922fe7634458e210f17941c021cf597fa391323e", "Wrong BEEP suite")
    results = []
    for case in suite["cases"]:
        validate_case_id(case["id"])
        duration = number(case["duration_clocks"], 4, 40000000, "BEEP duration")
        require(duration % 4 == 0, "Unaligned BEEP duration")
        events = case["events"]
        previous = 0
        for event in events:
            previous = number(event.get("t"), previous, duration - 1, "BEEP event time")
            require(previous % 4 == 0 and event.get("op") == "write_port" and event.get("port") == 64
                    and type(event.get("value")) is int and event["value"] in (0, 32), "Unsupported BEEP event")
        values, enabled = [], False
        index = 0
        # Independent fixed divider derived from the PC-88 reference, not expect.
        period = 16 * 13 * 8
        for time in range(0, duration, 4):
            while index < len(events) and events[index]["t"] == time:
                enabled = bool(events[index]["value"] & 32)
                index += 1
            values.append((1 if time % period < period // 2 else -1) if enabled else 0)
        expected = case["expect"]
        require(expected["period_clocks"] == period and expected["half_period_clocks"] == period // 2
                and expected["frequency_hz"] == suite["clock_hz"] // period, "BEEP divider expectation mismatch")
        require(expected["absolute_amplitude_checked"] is False and expected["absolute_phase_checked"] is False,
                "BEEP amplitude/absolute phase are not hardware-verified")
        covered = [False] * len(values)
        for item in expected["enabled_windows"]:
            segment = window(values, item, duration)
            require(all(value != 0 for value in segment), "BEEP enabled window mismatch")
            check_period(segment, period, "derived BEEP")
            for n in range(item["from"] // 4, item["until"] // 4):
                require(not covered[n], "Overlapping BEEP expectation windows")
                covered[n] = True
        for item in expected["silent_windows"]:
            require(all(value == 0 for value in window(values, item, duration)), "BEEP silent window mismatch")
            for n in range(item["from"] // 4, item["until"] // 4):
                require(not covered[n], "Overlapping BEEP expectation windows")
                covered[n] = True
        require(all(covered), "Uncovered BEEP interval")
        path = work_path(output_dir / (case["id"] + ".s32le"))
        path.parent.mkdir(parents=True, exist_ok=True)
        data = b"".join(struct.pack("<i", value) for value in values)
        path.write_bytes(data)
        metadata = {"case_id": case["id"], "kind": "derived fixed-BEEP arithmetic; not Forth or hardware output",
                    "source_revision": suite["reference_revision"], "suite_sha256": digest(suite_path.read_bytes()),
                    "checker_source_sha256": digest(Path(__file__).read_bytes()), "clock_hz": 3993600,
                    "sample_step_clocks": 4, "sample_format": "s32le-mono", "frames": len(values),
                    "pcm_sha256": digest(data), "period_clocks": period, "result": "derived gate/period checks passed"}
        path.with_suffix(".json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8", newline="\n")
        results.append(metadata)
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reference-dir", type=Path, default=WORK / "audio-reference", help="rendered YM2203 directory below .work")
    parser.add_argument("--suite", type=Path, default=ROOT / "tests/audio/ssg-timer-cases.json", help="SSG/timer expectation JSON")
    parser.add_argument("--beep-suite", type=Path, default=ROOT / "tests/audio/beep-cases.json", help="separate fixed-BEEP case JSON")
    parser.add_argument("--output-dir", type=Path, default=WORK / "audio-expectations", help="report and derived-BEEP output below .work")
    args = parser.parse_args()
    try:
        output_dir = work_path(args.output_dir)
        report_path = work_path(output_dir / "expectations.json")
        # Never leave an old PASS report when a new verification fails.
        report_path.unlink(missing_ok=True)
        subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
        reference_results = check_reference(args.reference_dir, args.suite)
        beep_results = check_beep(args.beep_suite, output_dir)
        output_dir.mkdir(parents=True, exist_ok=True)
        report = {"reference_revision": REVISION, "checker_source_sha256": digest(Path(__file__).read_bytes()),
                  "reference_directory": str(args.reference_dir.resolve()),
                  "reference_manifest_sha256": digest((args.reference_dir / "render-manifest.json").read_bytes()),
                  "ssg_timer": reference_results, "beep": beep_results,
                  "fm_waveform_checked": False, "forth_checked": False, "hardware_checked": False}
        report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
        print(f"PASS: {len(reference_results)} exact SSG/timer cases; {len(beep_results)} derived BEEP case(s).")
        print("Forth, hardware and complete FM waveform comparison remain separate.")
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print(f"audio expectation check: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
