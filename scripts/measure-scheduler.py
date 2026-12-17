#!/usr/bin/env python3
"""Measure synthetic CPU switching and verify identical architectural results."""
import argparse
import hashlib
import json
from pathlib import Path
import platform
import re
import shutil
import statistics
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ["scripts/measure-scheduler.py", "tests/time/benchmark.fs", "src/scheduler.fs", "src/events.fs", "src/time.fs",
           "src/z80/context.fs", "src/z80/cpu.fs", "src/z80/bus.fs", "src/z80/z80.fs", "src/headless-run.fs"]
LINE = re.compile(r"BENCH quantum=(\d+) qns=(\d+) us=(\d+) calls=(\d+) main_t=(\d+) sub_t=(\d+) "
                  r"seg_max_permille=(\d+) equal=1")
PRODUCT_QUANTUM = re.compile(r"^(\d+) CONSTANT HEADLESS-QUANTUM-NS$", re.MULTILINE)
MODES = {"all": [(1, 0), (16, 0), (256, 0), (4096, 0), (0, 0), (0, None)], "judge": [(4096, 0), (0, None)]}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    parser.add_argument("--duration-ms", type=int, default=100, help="virtual milliseconds per run (1..60000)")
    parser.add_argument("--mode", choices=sorted(MODES), default="all",
                        help="all: every mode; judge: one 4096T reference then the product scheduler setting")
    parser.add_argument("--repeat", type=int, default=5, help="repetitions per quantum (1..20)")
    parser.add_argument("--machine", default=platform.processor(), help="CPU/model label recorded with results")
    parser.add_argument("--output", type=Path, default=ROOT / ".work/scheduler-benchmark.json")
    args = parser.parse_args()
    try:
        if not 1 <= args.duration_ms <= 60000 or not 1 <= args.repeat <= 20:
            raise ValueError("Duration/repeat outside documented limits")
        output = args.output.resolve()
        work = (ROOT / ".work").resolve()
        if not output.is_relative_to(work) or output == work or not output.is_relative_to(ROOT):
            raise ValueError("Output must be below repository .work")
        output.parent.mkdir(parents=True, exist_ok=True)
        output.unlink(missing_ok=True)
        sigma = Path(shutil.which(args.sigma) or args.sigma).resolve()
        hashes = {name: digest(ROOT / name) for name in SOURCES}
        executable_hash = digest(sigma)
        version = subprocess.run([str(sigma), "--version"], capture_output=True, text=True,
                                 encoding="utf-8", errors="replace", check=True).stdout.strip()
        found = PRODUCT_QUANTUM.findall((ROOT / "src/headless-run.fs").read_text(encoding="utf-8"))
        if len(found) != 1:
            raise ValueError("HEADLESS-QUANTUM-NS not found exactly once in src/headless-run.fs")
        product_ns = int(found[0])
        modes = [(q, product_ns if ns is None else ns) for q, ns in MODES[args.mode]]
        word = "BENCH-ALL" if args.mode == "all" else "BENCH-JUDGE"
        code = f"ALSO PC88-BENCH {args.duration_ms * 1000000} {args.repeat} {product_ns} {word} BYE"
        runs = modes * args.repeat if args.mode == "all" else [modes[0]] + [modes[1]] * args.repeat
        timeout = 300 + len(runs) * args.duration_ms * 10 // 1000
        result = subprocess.run([str(sigma), str(ROOT / "tests/time/benchmark.fs"), "-e", code], cwd=ROOT,
                                capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
        if result.returncode or result.stderr.strip():
            raise ValueError(f"Sigma failed: {result.returncode}: {result.stderr.strip()} {result.stdout.strip()}")
        lines = [LINE.fullmatch(line.strip()) for line in result.stdout.splitlines() if line.strip()]
        if len(lines) != len(runs) or any(line is None for line in lines):
            raise ValueError("Missing, malformed or unexpected benchmark completion output")
        rows = [dict(zip(("quantum_tstates", "scheduler_quantum_ns", "microseconds", "cpu_runs", "main_tstates",
                          "sub_tstates", "segment_max_permille"), map(int, line.groups()))) for line in lines]
        if [(row["quantum_tstates"], row["scheduler_quantum_ns"]) for row in rows] != runs:
            raise ValueError("Unexpected benchmark order")
        if len({(row["main_tstates"], row["sub_tstates"]) for row in rows}) != 1:
            raise ValueError("CPU results differ across repetitions")
        if hashes != {name: digest(ROOT / name) for name in SOURCES} or executable_hash != digest(sigma):
            raise ValueError("Benchmark source/executable changed during measurement")
        summary = []
        for quantum, quantum_ns in modes:
            selected = [row for row in rows
                        if (row["quantum_tstates"], row["scheduler_quantum_ns"]) == (quantum, quantum_ns)]
            values = [row["microseconds"] for row in selected]
            item = {"quantum_tstates": quantum, "scheduler_quantum_ns": quantum_ns, "runs": len(values),
                    "median_microseconds": statistics.median(values),
                    "min_microseconds": min(values), "max_microseconds": max(values),
                    "wall_to_virtual_ratio": statistics.median(values) / (args.duration_ms * 1000)}
            if quantum == 0:
                item["max_segment_wall_to_virtual_ratio"] = max(row["segment_max_permille"] for row in selected) / 1000
            summary.append(item)
        report = {"sigma": str(sigma), "sigma_version": version, "sigma_sha256": executable_hash,
                  "platform": platform.platform(), "machine": args.machine,
                  "virtual_duration_ms": args.duration_ms, "repeat": args.repeat, "mode": args.mode,
                  "product_scheduler_quantum_ns": product_ns, "segment_virtual_ms": min(args.duration_ms, 1000),
                  "timer": "UTIME_wall_clock", "timer_is_monotonic": False,
                  "source_sha256": hashes, "architectural_bytes_equal": True,
                  "rows": rows, "summary": summary,
                  "real_machine_emulation_checked": False, "graphics_disk_audio_included": False}
        output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        print(f"Sigma {version}; mode {args.mode}; {args.repeat} repetitions; "
              f"exact registers/RAM/cycles match across {len(runs)} runs")
        for item in summary:
            segment = item.get("max_segment_wall_to_virtual_ratio")
            print(f"quantum={item['quantum_tstates']}T sched_q={item['scheduler_quantum_ns']}ns: "
                  f"median {item['median_microseconds']} us; wall/virtual {item['wall_to_virtual_ratio']:.3f}"
                  + ("" if segment is None else f"; worst segment {segment:.3f}"))
        return 0
    except (OSError, ValueError, subprocess.SubprocessError) as exc:
        print(f"Scheduler measurement failed: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
