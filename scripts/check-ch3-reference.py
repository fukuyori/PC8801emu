#!/usr/bin/env python3
"""Check four isolated channel-3 frequency mappings against the fixed ymfm reference."""

import argparse
import json
from pathlib import Path
import runpy
import subprocess
import sys
import types

ROOT = Path(__file__).resolve().parents[1]
FM = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-fm-reference.py")))
BASE = FM.BASE
# Logical algorithm order, not ascending register-address order.
OFFSETS = (0, 8, 4, 12)
# op -> (frequency-low, frequency-high, FNUM), from fixed opn cache_operator_data.
MAPPING = {1: (0xa9, 0xad, 617), 2: (0xaa, 0xae, 809),
           3: (0xa8, 0xac, 1021), 4: (0xa2, 0xa6, 379)}


def case_id(operator):
    return f"fm_ch3_single_operator_{operator}"


def verify_configuration(suite):
    fixed = {"format_version": 1, "device": "ym2203", "reference_revision": BASE.REVISION,
             "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
             "sample_step_clocks": 4, "initial_prescale": 6, "reset_each_case": True}
    BASE.require(isinstance(suite, dict) and all(type(suite.get(k)) is type(v) and suite.get(k) == v for k, v in fixed.items()),
                 "Wrong isolated-CH3 suite header")
    cases = suite.get("cases")
    BASE.require(isinstance(cases, list) and len(cases) == 4
                 and {case["id"] for case in cases} == {case_id(n) for n in MAPPING}, "Wrong isolated-CH3 case set")
    for operator in MAPPING:
        case = next(case for case in cases if case["id"] == case_id(operator))
        BASE.require(case["duration_clocks"] == 262144, "Wrong CH3 case duration")
        events = case["events"]
        previous = 0
        for event in events:
            BASE.require(event.get("op") == "write_register", "Unexpected CH3 event type")
            previous = BASE.number(event.get("t"), previous, 262143, "CH3 event time")
            BASE.require(previous % 4 == 0, "Unaligned CH3 event")
            BASE.number(event.get("register"), 0, 255, "register")
            BASE.number(event.get("value"), 0, 255, "value")
        initial = {event["register"]: event["value"] for event in events if event["t"] == 0}
        expected_registers = {base + offset + 2 for base in range(0x30, 0xa0, 0x10) for offset in OFFSETS}
        expected_registers |= {register for low, high, _ in MAPPING.values() for register in (low, high)} | {0xb2, 0x27}
        BASE.require(set(initial) == expected_registers and len([event for event in events if event["t"] == 0]) == len(initial),
                     "Unexpected or repeated CH3 initial register")
        BASE.require(initial.get(0xb2) == 7 and initial.get(0x27) == 0x40, "CH3 mode/algorithm is not isolated additive mode")
        for index, offset in enumerate(OFFSETS, 1):
            for base, expected in ((0x30, 1), (0x40, 0 if index == operator else 127),
                                   (0x50, 31), (0x60, 0), (0x70, 0), (0x80, 15), (0x90, 0)):
                BASE.require(initial.get(base + offset + 2) == expected, "CH3 operator configuration/TL mismatch")
        for low, high, fnum in MAPPING.values():
            BASE.require(initial.get(low) == (fnum & 255) and initial.get(high) == ((4 << 3) | (fnum >> 8)),
                         "CH3 frequency input mismatch")
            positions = [n for n, event in enumerate(events) if event["register"] == high]
            BASE.require(len(positions) == 1 and positions[0] + 1 < len(events), "CH3 upper-frequency write missing")
            next_event = events[positions[0] + 1]
            BASE.require(next_event["t"] == 0 and next_event["register"] == low, "CH3 high-to-low latch order mismatch")
        late = [event for event in events if event["t"] != 0]
        BASE.require(late == [{"t": 1024, "op": "write_register", "register": 0x28, "value": (0x10 << (operator - 1)) | 2},
                              {"t": 131072, "op": "write_register", "register": 0x28, "value": 2}], "CH3 KEY ON/OFF bit mismatch")


def check_mapping(signals):
    metrics = {}
    for operator, (low, high, fnum) in MAPPING.items():
        # DT0/block4/multiple1: ((2*FNUM << 4) >> 2) = 8*FNUM.
        phase_step = 8 * fnum
        metrics[case_id(operator)] = {"operator": operator, "frequency_low": low, "frequency_high": high,
                                     "fnum": fnum, "block": 4, "multiple": 1,
                                     "carrier": FM.carrier_period(signals[case_id(operator)], 8192, 122880, phase_step)}
    return metrics


def reject_special_swaps(signals):
    rejected = []
    for left, right in ((1, 2), (1, 3), (2, 3)):
        wrong = dict(signals)
        wrong[case_id(left)], wrong[case_id(right)] = wrong[case_id(right)], wrong[case_id(left)]
        try:
            check_mapping(wrong)
        except ValueError:
            rejected.append([left, right])
        else:
            raise ValueError(f"Special-frequency swap was not detected: O{left}/O{right}")
    return rejected


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reference-dir", type=Path, default=ROOT / ".work/ch3-reference", help="four generated isolated-CH3 cases")
    parser.add_argument("--repeat-dir", type=Path, required=True, help="independent second generation of the four cases")
    parser.add_argument("--suite", type=Path, default=ROOT / "tests/audio/fm-ch3-cases.json", help="isolated-CH3 JSON inputs")
    parser.add_argument("--output-dir", type=Path, default=ROOT / ".work/ch3-expectations", help="report directory below .work")
    args = parser.parse_args()
    try:
        output_dir = BASE.work_path(args.output_dir)
        report_path = BASE.work_path(output_dir / "ch3-expectations.json")
        report_path.unlink(missing_ok=True)
        suite_path = args.suite.resolve()
        suite = BASE.load_json(suite_path)
        verify_configuration(suite)
        subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
        signals, artifacts = FM.load_reference(args.reference_dir, suite_path, suite)
        repeated_signals, repeated = FM.load_reference(args.repeat_dir, suite_path, suite)
        metrics = check_mapping(signals)
        check_mapping(repeated_signals)
        rejected = reject_special_swaps(signals)
        for operator in MAPPING:
            name = case_id(operator)
            FM.compare_pcm(artifacts[name], repeated[name], name)
        output_dir.mkdir(parents=True, exist_ok=True)
        report = {"reference_revision": BASE.REVISION, "suite_sha256": BASE.digest(suite_path.read_bytes()),
                  "checker_source_sha256": BASE.digest(Path(__file__).read_bytes()),
                  "primary_manifest_sha256": BASE.digest((args.reference_dir / "render-manifest.json").read_bytes()),
                  "repeat_manifest_sha256": BASE.digest((args.repeat_dir / "render-manifest.json").read_bytes()),
                  "existing_fm_suite_cases": 18, "additional_isolated_mapping_cases": 4,
                  "channel3_individual_special_mapping_checked": True,
                  "mapping_evidence_suite": str(suite_path),
                  "negative_special_swaps_rejected": rejected, "integer_tolerance": 0,
                  "cases": [{"case_id": name, "pcm_sha256": BASE.digest(artifacts[name]), "assessment": metric}
                            for name, metric in metrics.items()], "forth_checked": False, "hardware_checked": False}
        report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
        print("PASS: four isolated channel3 mappings; three actual-wave swap negatives; independent rerender exact.")
        print("Evidence is additional to the original 18 FM cases; Forth/hardware remain unverified.")
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print(f"CH3 expectation check: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
