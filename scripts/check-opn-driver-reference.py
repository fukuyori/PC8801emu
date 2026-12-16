#!/usr/bin/env python3
"""Compare the OPN driver's held DAC at native clocks with fixed ymfm output."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / ".work" / "opn-driver-reference"
REVISION = "7c14828549bcfc0fde5347aa32518eb25386d68b"
CASE = "opn_driver_single_operator_long"
CASE_B = "opn_driver_single_operator_b"
CASE_CPU = "opn_driver_cpu_out_clock"


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, type=Path)
    parser.add_argument("--zig", default="zig")
    parser.add_argument("--reference-dir", type=Path, default=WORK)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--two-context", action="store_true", help="run the same-scheduler two-owner comparison")
    modes.add_argument("--cpu-clock", action="store_true", help="compare real CPU OUT timing with the YMFM event log")
    args = parser.parse_args()
    reference = args.reference_dir.resolve()
    if not reference.is_relative_to((ROOT / ".work").resolve()):
        raise SystemExit("reference output must stay below repository .work")
    suite = ROOT / "tests" / "audio" / "opn-driver-reference-cases.json"
    cases = [CASE, CASE_B] if args.two_context else [CASE_CPU] if args.cpu_clock else [CASE]
    render = [sys.executable, str(ROOT / "scripts" / "render-ymfm.py"), "--suite", str(suite)]
    for case_id in cases:
        render.extend(["--case", case_id])
    render.extend(["--output-dir", str(reference), "--zig", args.zig])
    subprocess.run(render, cwd=ROOT, check=True)
    manifest = json.loads((reference / "render-manifest.json").read_text(encoding="utf-8"))
    if manifest["reference_revision"] != REVISION or [row["case_id"] for row in manifest["cases"]] != cases:
        raise SystemExit("fixed ymfm revision mismatch")
    metadata_by_case = {}
    for case_id in cases:
        case_dir = reference / case_id
        metadata = json.loads((case_dir / "metadata.json").read_text(encoding="utf-8"))
        if metadata["reference_revision"] != REVISION or metadata["suite_sha256"] != sha(suite) or metadata["case_id"] != case_id:
            raise SystemExit(f"reference suite/case provenance mismatch: {case_id}")
        for name, item in metadata["artifacts"].items():
            path = (ROOT / item["path"]).resolve()
            if not path.is_relative_to(reference):
                raise SystemExit(f"reference artifact escaped output directory: {name}")
            if path.stat().st_size != item["bytes"] or sha(path) != item["sha256"]:
                raise SystemExit(f"reference artifact hash mismatch: {name}")
        metadata_by_case[case_id] = metadata
    trace_name = "cpu-clock-trace.txt" if args.cpu_clock else "two-context-trace.txt" if args.two_context else "forth-trace.txt"
    trace_path = reference / trace_name
    sigma = args.sigma.resolve()
    forth_test = ("opn-driver-cpu-clock-reference.fs" if args.cpu_clock else
                  "opn-driver-two-context-reference.fs" if args.two_context else "opn-driver-reference.fs")
    result = subprocess.run([str(sigma), forth_test], cwd=ROOT / "tests" / "audio",
                            text=True, capture_output=True, timeout=180, check=True)
    trace_path.write_text(result.stdout, encoding="utf-8", newline="\n")
    if args.cpu_clock:
        if "29 checks, 0 failures" not in result.stdout:
            raise SystemExit("CPU cycle/raw CLK checks did not report 29 checks, 0 failures")
        events = [json.loads(line) for line in (reference / CASE_CPU / "events.jsonl").read_text(encoding="utf-8").splitlines()]
        writes = [event for event in events if event.get("type") == "write_register"]
        if writes != [{"type": "write_register", "t": 40, "register": 48, "value": 48}]:
            raise SystemExit(f"YMFM write event does not match actual data OUT: {writes}")
        pcm = (reference / CASE_CPU / "samples.s32le").read_bytes()
        if any(pcm):
            raise SystemExit("CPU timing fixture expected the unkeyed output to remain silent")
        summary = {"case": CASE_CPU, "reference_revision": REVISION, "cpu_out_start_clocks": [7, 18, 29, 40],
                   "cpu_cycles_after_four_outs": 44, "ymfm_data_write_clock": 40,
                   "native_fm_output_frames_exact": metadata_by_case[CASE_CPU]["frames"],
                   "all_outputs_silent": True, "mismatches": 0, "forth_sha256": sha(trace_path),
                   "reference_log_sha256": sha(reference / CASE_CPU / "events.jsonl"),
                   "sigma": str(sigma), "sigma_sha256": sha(sigma)}
        (reference / "driver-comparison.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
        print("PASS real CPU OUT clocks 7/18/29/40; journal CLK/stamp=40; YMFM write log and silent output match")
        print(json.dumps(summary, sort_keys=True))
        return
    observed = []
    for line in result.stdout.splitlines():
        match = re.fullmatch(r"\s*(\d+)\s+(-?\d+)\s*", line)
        if match:
            observed.append((int(match.group(1)), int(match.group(2))))
    if len(observed) != 3641 * len(cases):
        raise SystemExit(f"expected {3641 * len(cases)} Forth DAC rows; got {len(observed)}")
    results = []
    for case_index, case_id in enumerate(cases):
        rows = observed[case_index::len(cases)] if args.two_context else observed
        if [index for index, _ in rows] != list(range(3641)):
            raise SystemExit(f"noncontiguous Forth DAC indexes: {case_id}")
        case_dir = reference / case_id
        metadata = metadata_by_case[case_id]
        pcm = (case_dir / "samples.s32le").read_bytes()
        if len(pcm) != metadata["frames"] * 16:
            raise SystemExit(f"reference PCM size mismatch: {case_id}")
        expected = [int.from_bytes(pcm[(index * 18) * 16:(index * 18) * 16 + 4], "little", signed=True)
                    for index in range(3641)]
        differences = [(index, want, got) for (index, got), want in zip(rows, expected) if got != want]
        if differences:
            first = differences[0]
            raise SystemExit(f"{case_id} mismatch at index {first[0]}, CLK {first[0] * 72}: expected {first[1]}, got {first[2]}")
        results.append({"case": case_id, "rows_exact": len(rows), "short_prefix_rows_exact": 64,
                        "reference_sha256": sha(case_dir / "samples.s32le")})
    summary = {"cases": results, "reference_revision": REVISION, "native_clock_step": 72,
               "total_rows_exact": len(observed), "mismatches": 0, "forth_sha256": sha(trace_path),
               "sigma": str(sigma), "sigma_sha256": sha(sigma)}
    (reference / "driver-comparison.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(f"PASS {len(observed)} native DAC rows exact across {len(cases)} context(s); 0 mismatches")
    print(json.dumps(summary, sort_keys=True))


if __name__ == "__main__":
    main()
