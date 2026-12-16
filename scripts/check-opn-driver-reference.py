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


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, type=Path)
    parser.add_argument("--zig", default="zig")
    parser.add_argument("--reference-dir", type=Path, default=WORK)
    args = parser.parse_args()
    reference = args.reference_dir.resolve()
    if not reference.is_relative_to((ROOT / ".work").resolve()):
        raise SystemExit("reference output must stay below repository .work")
    suite = ROOT / "tests" / "audio" / "opn-driver-reference-cases.json"
    render = [sys.executable, str(ROOT / "scripts" / "render-ymfm.py"), "--suite", str(suite),
              "--case", CASE, "--output-dir", str(reference), "--zig", args.zig]
    subprocess.run(render, cwd=ROOT, check=True)
    case_dir = reference / CASE
    metadata_path = case_dir / "metadata.json"
    metadata = json.loads(metadata_path.read_text(encoding="utf-8"))
    manifest = json.loads((reference / "render-manifest.json").read_text(encoding="utf-8"))
    if metadata["reference_revision"] != REVISION or manifest["reference_revision"] != REVISION:
        raise SystemExit("fixed ymfm revision mismatch")
    if metadata["suite_sha256"] != sha(suite) or metadata["case_id"] != CASE:
        raise SystemExit("reference suite/case provenance mismatch")
    for name, item in metadata["artifacts"].items():
        path = (ROOT / item["path"]).resolve()
        if not path.is_relative_to(reference):
            raise SystemExit(f"reference artifact escaped output directory: {name}")
        if path.stat().st_size != item["bytes"] or sha(path) != item["sha256"]:
            raise SystemExit(f"reference artifact hash mismatch: {name}")
    trace_path = reference / "forth-trace.txt"
    sigma = args.sigma.resolve()
    result = subprocess.run([str(sigma), "opn-driver-reference.fs"], cwd=ROOT / "tests" / "audio",
                            text=True, capture_output=True, timeout=180, check=True)
    trace_path.write_text(result.stdout, encoding="utf-8", newline="\n")
    observed = []
    for line in result.stdout.splitlines():
        match = re.fullmatch(r"\s*(\d+)\s+(-?\d+)\s*", line)
        if match:
            observed.append((int(match.group(1)), int(match.group(2))))
    if len(observed) != 3641 or [index for index, _ in observed] != list(range(3641)):
        raise SystemExit(f"expected contiguous 3641 Forth DAC rows; got {len(observed)}")
    pcm = (case_dir / "samples.s32le").read_bytes()
    if len(pcm) != metadata["frames"] * 16:
        raise SystemExit("reference PCM size mismatch")
    expected = [int.from_bytes(pcm[(index * 18) * 16:(index * 18) * 16 + 4], "little", signed=True)
                for index in range(3641)]
    differences = [(index, want, got) for (index, got), want in zip(observed, expected) if got != want]
    if differences:
        first = differences[0]
        raise SystemExit(f"native DAC mismatch at index {first[0]}, CLK {first[0] * 72}: expected {first[1]}, got {first[2]}")
    summary = {"case": CASE, "reference_revision": REVISION, "native_clock_step": 72,
               "short_prefix_rows_exact": 64, "long_rows_exact": len(observed), "mismatches": 0,
               "reference_sha256": sha(case_dir / "samples.s32le"), "forth_sha256": sha(trace_path),
               "sigma": str(sigma), "sigma_sha256": sha(sigma)}
    (reference / "driver-comparison.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(f"PASS {len(observed)} native DAC rows exact; short prefix 64; 0 mismatches")
    print(json.dumps(summary, sort_keys=True))


if __name__ == "__main__":
    main()
