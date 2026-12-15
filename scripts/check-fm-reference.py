#!/usr/bin/env python3
"""Validate the 18 FM reference cases and fix exact native-rate comparison conditions."""

import argparse
from fractions import Fraction
import json
from pathlib import Path
import runpy
import struct
import subprocess
import sys
import types

ROOT = Path(__file__).resolve().parents[1]
BASE = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-audio-reference.py")))


def compare_pcm(expected, actual, label):
    BASE.require(len(expected) == len(actual) and len(expected) % 16 == 0, f"PCM shape mismatch: {label}")
    if expected != actual:
        first = next(n for n, (a, b) in enumerate(zip(expected, actual)) if a != b)
        frame, output = first // 16, first % 16 // 4
        raise ValueError(f"PCM differs: {label}, sample {frame}, clock {frame * 4}, output {BASE.OUTPUTS[output]}")


def dac_representable(value):
    """Check the fixed ymfm 10.3 DAC result set, including saturation endpoints."""
    if not -32768 <= value <= 32767:
        return False
    if value in (-32768, 32767):
        return True
    scan = value if value >= 0 else ~value
    shift = max(scan.bit_length() - 9, 0)
    return value & ((1 << shift) - 1) == 0


def check_hold(values):
    BASE.require(all(values[n] == values[n - 1] for n in range(1, len(values)) if n % 18),
                 "FM output changed between its 72-clock native updates")


def part(values, start, end):
    BASE.require(start % 4 == end % 4 == 0 and 0 <= start < end <= len(values) * 4, "Invalid FM metric window")
    return values[start // 4:end // 4]


def crossings(values, start, end):
    sign = 0
    edges = []
    for index, value in enumerate(part(values, start, end)):
        next_sign = (value > 0) - (value < 0)
        if next_sign:
            if sign < 0 < next_sign:
                edges.append(start + index * 4)
            sign = next_sign
    return edges


def carrier_period(values, start, end, phase_step):
    edges = crossings(values, start, end)
    BASE.require(len(edges) >= 3 and phase_step > 0, "Insufficient carrier cycles")
    intervals = len(edges) - 1
    observed = Fraction(edges[-1] - edges[0], intervals)
    ideal = Fraction(72 * (1 << 20), phase_step)
    # Each sign crossing is observed on the next 72-clock FM update. Endpoint
    # delays differ by less than one update, so the average bound is 72/N.
    bound = Fraction(72, intervals)
    BASE.require(abs(observed - ideal) <= bound, "Carrier period differs beyond native update quantization")
    return {"from": start, "until": end, "phase_step": phase_step, "crossings": edges,
            "observed_period_clocks": str(observed), "ideal_period_clocks": str(ideal),
            "endpoint_sampling_bound_clocks": str(bound)}


def configured_phase(case, time):
    registers = {event["register"]: event["value"] for event in case["events"]
                 if event["op"] == "write_register" and event["t"] <= time}
    fnum = registers[0xa0] | ((registers[0xa4] & 7) << 8)
    block = (registers[0xa4] >> 3) & 7
    multiple = registers[0x30] & 15
    detune = (registers[0x30] >> 4) & 7
    adjustment = 0
    if detune:
        packed = (block << 11) | fnum
        keycode = (((packed >> 10) & 15) << 1) | ((0xfe80 >> ((packed >> 7) & 15)) & 1)
        BASE.require(keycode == 16 and detune in (2, 6), "DT metric supports only the specified fixed case")
        adjustment = 5 if detune == 2 else -5
    value = ((((fnum * 2) << block) >> 2) + adjustment) & 0x1ffff
    return (value * (multiple * 2 if multiple else 1)) >> 1


def energy(values):
    return sum(value * value for value in values)


def roughness(values):
    signal_energy = energy(values)
    BASE.require(len(values) > 18 and signal_energy > 0, "Insufficient nonzero feedback window")
    return Fraction(sum((values[n] - values[n - 18]) ** 2 for n in range(18, len(values))), signal_energy)


def verify_fm_case(case, samples, logs):
    expected = case["expect"]
    supported = {"silent_outputs", "comparison_goals", "constant_windows", "nonzero_windows",
                 "irq_initial", "irq_edges", "timer_a_period_clocks"}
    BASE.require(set(expected) <= supported, "Unsupported FM expectations")
    BASE.require(expected.get("silent_outputs") == ["ssg_a", "ssg_b", "ssg_c"], "Unexpected FM output isolation")
    BASE.require(all(sample[1:] == (0, 0, 0) for sample in samples), "SSG leaked into an FM-only case")
    values = [sample[0] for sample in samples]
    BASE.require(all(dac_representable(value) for value in set(values)), "Not a YM2203 DAC-quantized integer")
    check_hold(values)
    for item in expected.get("constant_windows", []):
        BASE.require(item["output"] == "fm" and all(value == item["value"] for value in BASE.window(values, item, case["duration_clocks"])),
                     "FM initial constant window mismatch")
    for item in expected.get("nonzero_windows", []):
        BASE.require(item["output"] == "fm" and any(BASE.window(values, item, case["duration_clocks"])), "FM did not sound")
    BASE.require(any(values), "FM case remained silent")
    BASE.require(not any(part(values, case["duration_clocks"] - 8192, case["duration_clocks"])), "FM release tail did not become silent")
    BASE.check_logs(case, logs)
    return values


def assess_goals(cases, signals):
    checks = {}
    base = signals["fm_single_operator_1"]
    for number in range(1, 5):
        BASE.require(signals[f"fm_single_operator_{number}"] == base, "Independent operator/key-bit cases differ")
        checks[f"fm_single_operator_{number}"] = {"operator_wave_equivalence": "exact", "carrier": carrier_period(base, 8192, 57344, 4936)}
    algorithm_hashes = {}
    for number in range(8):
        case_id = f"fm_algorithm_{number}"
        data = b"".join(struct.pack("<i", value) for value in signals[case_id])
        algorithm_hashes[case_id] = BASE.digest(data)
        checks[case_id] = {"full_fm_sha256": algorithm_hashes[case_id], "selected_patch_distinct_algorithm_waveform": True}
    BASE.require(len(set(algorithm_hashes.values())) == 8, "Selected 8-algorithm patch lost waveform diversity")

    name = "fm_envelope_attack_decay_sustain_release"
    values = signals[name]
    early = part(values, 1024, 16384)
    attack = part(values, 16384, 65536)
    sustain1 = part(values, 262144, 1048576)
    sustain2 = part(values, 1048576, 1572864)
    release = part(values, 1572864, 1835008)
    BASE.require(Fraction(energy(attack), len(attack)) > Fraction(energy(early), len(early)), "Missing gradual attack")
    BASE.require(Fraction(energy(sustain1), len(sustain1)) < Fraction(energy(attack), len(attack)), "Missing decay toward sustain")
    BASE.require((min(sustain1), max(sustain1)) == (min(sustain2), max(sustain2)) and min(sustain1) < 0 < max(sustain1),
                 "Sustain-rate-zero peak range was not stable")
    BASE.require(any(release) and Fraction(energy(release), len(release)) < Fraction(energy(sustain2), len(sustain2)),
                 "Release was absent or instantaneous mute")
    checks[name] = {"attack_decay_sustain_release": "bounded signal behavior passed; internal EG states not instrumented",
                   "sustain_peak_range": [min(sustain1), max(sustain1)]}

    name = "fm_feedback_0_3_7"
    values = signals[name]
    BASE.require(values[:65536 // 4] == base[:65536 // 4], "Feedback-0 prefix differs from its control")
    BASE.require(part(values, 73728, 122880) != part(base, 73728, 122880), "Feedback 3 had no effect")
    metrics = [roughness(part(values, a, b)) for a, b in ((8192, 57344), (73728, 122880), (139264, 188416))]
    BASE.require(metrics[0] < metrics[1] < metrics[2], "Selected feedback patch roughness ordering changed")
    checks[name] = {"prefix_control": "exact", "selected_patch_roughness": [str(value) for value in metrics]}

    for name, windows in {
        "fm_frequency_block_multiple": [(8192, 57344), (73728, 122880), (139264, 188416), (204800, 253952), (270336, 319488)],
        "fm_detune_zero_positive_negative": [(8192, 57344), (73728, 122880), (139264, 188416)],
    }.items():
        values = signals[name]
        checks[name] = {"carrier_periods": [carrier_period(values, a, b, configured_phase(cases[name], a)) for a, b in windows]}
    dt = signals["fm_detune_zero_positive_negative"]
    BASE.require(dt[:65536 // 4] == base[:65536 // 4] and part(dt, 73728, 122880) != part(base, 73728, 122880),
                 "Detune prefix/control comparison failed")

    name = "fm_channel3_multi_frequency"
    values = signals[name]
    BASE.require(any(part(values, 8192, 122880)), "Channel3 multi-frequency output is silent")
    edges = crossings(values, 139264, 188416)
    ideal_cycles = Fraction((188416 - 139264) * 4936, 72 * (1 << 20))
    BASE.require(abs(Fraction(len(edges)) - ideal_cycles) <= 1, "Channel3 normal-mode return has wrong base period")
    checks[name] = {"mode_return_crossings": edges, "special_operator_mapping": "not proved by equal-level algorithm-7 sum; isolated cases required"}
    name = "fm_channel3_csm_timer_a"
    BASE.require(not any(event.get("register") == 0x28 for event in cases[name]["events"]), "CSM case unexpectedly uses software KEY ON")
    BASE.require(any(part(signals[name], 3200, 16384)), "CSM did not produce sound during timer operation")
    checks[name] = {"software_key_on": False, "timer_triggered_signal_and_irq": "passed"}
    return checks


def load_reference(directory, suite_path, suite):
    directory = BASE.work_path(directory)
    manifest = BASE.load_json(directory / "render-manifest.json")
    BASE.require(isinstance(manifest, dict) and manifest.get("reference_revision") == BASE.REVISION
                 and isinstance(manifest.get("cases"), list), "Invalid FM render manifest")
    entries = {}
    for entry in manifest["cases"]:
        BASE.require(isinstance(entry, dict), "Invalid FM manifest entry")
        BASE.validate_case_id(entry.get("case_id"))
        BASE.require(entry["case_id"] not in entries, "Duplicate render case")
        entries[entry["case_id"]] = entry
    signals, artifacts = {}, {}
    for case in suite["cases"]:
        BASE.require(case["id"] in entries, f"Missing FM reference: {case['id']}")
        samples, logs = BASE.verify_case(directory, entries[case["id"]], suite_path, suite, case)
        signals[case["id"]] = verify_fm_case(case, samples, logs)
        artifacts[case["id"]] = (directory / case["id"] / "samples.s32le").read_bytes()
    return signals, artifacts


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reference-dir", type=Path, default=ROOT / ".work/audio-reference", help="rendered FM reference below .work")
    parser.add_argument("--repeat-dir", type=Path, help="optional independent rerender; require exact four-output equality")
    parser.add_argument("--suite", type=Path, default=ROOT / "tests/audio/fm-cases.json", help="fixed FM input suite")
    parser.add_argument("--output-dir", type=Path, default=ROOT / ".work/fm-expectations", help="report directory below .work")
    args = parser.parse_args()
    try:
        output_dir = BASE.work_path(args.output_dir)
        report_path = BASE.work_path(output_dir / "fm-expectations.json")
        report_path.unlink(missing_ok=True)
        suite_path = args.suite.resolve()
        suite = BASE.load_json(suite_path)
        expected_ids = {f"fm_single_operator_{n}" for n in range(1, 5)} | {f"fm_algorithm_{n}" for n in range(8)} | {
            "fm_envelope_attack_decay_sustain_release", "fm_feedback_0_3_7", "fm_frequency_block_multiple",
            "fm_detune_zero_positive_negative", "fm_channel3_multi_frequency", "fm_channel3_csm_timer_a"}
        fixed = {"format_version": 1, "device": "ym2203", "reference_revision": BASE.REVISION,
                 "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
                 "sample_step_clocks": 4, "initial_prescale": 6, "reset_each_case": True}
        BASE.require(isinstance(suite, dict) and all(type(suite.get(k)) is type(v) and suite.get(k) == v for k, v in fixed.items()), "Wrong FM suite header")
        BASE.require(len(suite["cases"]) == 18 and {case["id"] for case in suite["cases"]} == expected_ids, "Unexpected FM case set")
        subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
        cases = {case["id"]: case for case in suite["cases"]}
        signals, artifacts = load_reference(args.reference_dir, suite_path, suite)
        assessment = assess_goals(cases, signals)
        repeat_hash = None
        if args.repeat_dir:
            _, repeated = load_reference(args.repeat_dir, suite_path, suite)
            for case_id in expected_ids:
                compare_pcm(artifacts[case_id], repeated[case_id], case_id)
            repeat_hash = BASE.digest((args.repeat_dir / "render-manifest.json").read_bytes())
        output_dir.mkdir(parents=True, exist_ok=True)
        report = {"reference_revision": BASE.REVISION, "suite_sha256": BASE.digest(suite_path.read_bytes()),
                  "checker_source_sha256": BASE.digest(Path(__file__).read_bytes()),
                  "primary_manifest_sha256": BASE.digest((args.reference_dir / "render-manifest.json").read_bytes()),
                  "repeat_manifest_sha256": repeat_hash,
                  "comparison_policy": {"sample_step_clocks": 4, "clock_offset": 0, "lag_search": False,
                                        "integer_tolerance": 0, "allowed_mismatched_samples": 0,
                                        "format": "s32le, FM plus three separate SSG outputs, after ymfm DAC roundtrip"},
                  "cases": [{"case_id": case_id, "pcm_sha256": BASE.digest(artifacts[case_id]),
                             "assessment": assessment[case_id], "manual_goals": cases[case_id]["expect"]["comparison_goals"]}
                            for case_id in sorted(expected_ids)],
                  "forth_checked": False, "hardware_checked": False,
                  "channel3_individual_special_mapping_checked": False,
                  "host_resampling_checked": False}
        report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
        print(f"PASS: 18 FM reference cases; native hold/quantization and bounded signal checks; repeat exact={bool(args.repeat_dir)}")
        print("Channel3 individual special mapping, Forth, hardware and host resampling remain unverified.")
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print(f"FM expectation check: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
