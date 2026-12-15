#!/usr/bin/env python3
"""Render fixed ymfm JSON cases to four-channel int32 PCM and timestamped JSONL logs."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / ".work"
REVISION = "7c14828549bcfc0fde5347aa32518eb25386d68b"
REQUIRED_CASE_FIELDS = {"id", "duration_clocks", "sources", "events", "expect"}


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def checked_work(path):
    path = path.resolve()
    if not path.is_relative_to(WORK.resolve()) or not path.is_relative_to(ROOT) or path == WORK.resolve():
        raise ValueError(f"Output must be below repository .work: {path}")
    return path


def integer(value, low, high, name):
    if type(value) is not int or not low <= value <= high:
        raise ValueError(f"Invalid {name}: {value!r}")
    return value


def load_suite(path):
    data = path.read_bytes()
    suite = json.loads(data)
    fixed = {"format_version": 1, "device": "ym2203", "reference_revision": REVISION,
             "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
             "sample_step_clocks": 4, "initial_prescale": 6, "reset_each_case": True}
    if not isinstance(suite, dict) or any(type(suite.get(key)) is not type(value) or suite.get(key) != value
                                         for key, value in fixed.items()):
        raise ValueError(f"Unsupported reference/suite settings: {path}; BEEP is a separate device")
    if not isinstance(suite.get("cases"), list) or not suite["cases"]:
        raise ValueError(f"Suite has no cases: {path}")
    for case in suite["cases"]:
        if not isinstance(case, dict) or set(case) != REQUIRED_CASE_FIELDS:
            raise ValueError(f"Invalid case fields in {path}")
        if not isinstance(case["id"], str) or re.fullmatch(r"[A-Za-z0-9_-]+", case["id"]) is None:
            raise ValueError(f"Invalid case id: {case['id']!r}")
        if not isinstance(case["sources"], list) or not all(isinstance(item, str) for item in case["sources"]) or not isinstance(case["expect"], dict):
            raise ValueError(f"Invalid source/expect fields in {case['id']}")
        duration = integer(case["duration_clocks"], 4, 40000000, "duration_clocks")
        if duration % 4 or not isinstance(case["events"], list) or len(case["events"]) > 100000:
            raise ValueError(f"Invalid duration/events in {case['id']}")
        previous = 0
        for event in case["events"]:
            if not isinstance(event, dict):
                raise ValueError(f"Invalid event in {case['id']}")
            time = integer(event.get("t"), previous, duration - 1, "event time")
            if time % 4:
                raise ValueError("Only four-clock event boundaries are supported")
            previous = time
            operation = event.get("op")
            fields = {"t", "op", "register", "value"} if operation == "write_register" else {"t", "op", "mask", "expected"}
            if set(event) != fields or operation not in ("write_register", "read_status"):
                raise ValueError(f"Unsupported event: {event}")
            for field in fields - {"t", "op"}:
                integer(event[field], 0, 255, field)
            if operation == "read_status" and event["expected"] & ~event["mask"]:
                raise ValueError(f"Expected status exceeds mask: {event}")
    return suite, sha256(data)


def input_text(case):
    lines = [f"YMFM_RENDER_V1 3993600 {case['duration_clocks']} 4 {len(case['events'])}"]
    for event in case["events"]:
        if event["op"] == "write_register":
            lines.append(f"{event['t']} W {event['register']} {event['value']}")
        else:
            lines.append(f"{event['t']} R {event['mask']} {event['expected']}")
    return ("\n".join(lines) + "\n").encode("ascii")


def build_renderer(zig):
    build = checked_work(WORK / "ymfm-reference")
    build.mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    for key, name in {"ZIG_GLOBAL_CACHE_DIR": "cache-global", "ZIG_LOCAL_CACHE_DIR": "cache-local",
                      "TEMP": "tmp", "TMP": "tmp", "TMPDIR": "tmp"}.items():
        directory = checked_work(build / name)
        directory.mkdir(parents=True, exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable, str(ROOT / "scripts" / "snapshot-ymfm.py"), "--verify"],
                   check=True, cwd=ROOT, env=env)
    version = subprocess.run([zig, "version"], check=True, capture_output=True, text=True, env=env).stdout.strip()
    source = ROOT / "vendor" / "ymfm" / "src"
    executable = checked_work(build / ("render.exe" if os.name == "nt" else "render"))
    wrapper = ROOT / "tests" / "audio" / "reference" / "render.cpp"
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(source), str(wrapper),
               str(source / "ymfm_opn.cpp"), str(source / "ymfm_ssg.cpp"),
               str(source / "ymfm_adpcm.cpp"), "-o", str(executable)]
    print("Compiler:", zig, version, flush=True)
    print("Command:", json.dumps(command), flush=True)
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    provenance = {"reference_revision": REVISION, "compiler": zig, "compiler_version": version,
                  "compile_command": command, "platform": platform.platform(), "machine": platform.machine(),
                  "vendor_manifest_sha256": sha256((ROOT / "vendor" / "ymfm" / "manifest.json").read_bytes()),
                  "renderer_source_sha256": sha256(wrapper.read_bytes()),
                  "controller_source_sha256": sha256(Path(__file__).read_bytes()),
                  "executable_sha256": sha256(executable.read_bytes())}
    return executable, env, provenance


def render_case(executable, env, provenance, out, suite_path, suite_hash, case):
    case_dir = checked_work(out / case["id"])
    case_dir.mkdir(parents=True, exist_ok=True)
    names = {key: checked_work(case_dir / name) for key, name in {
        "pcm": "samples.s32le", "events": "events.jsonl", "input": "input.txt", "metadata": "metadata.json"}.items()}
    # A failed regeneration must not leave a previous success manifest in place.
    names["metadata"].unlink(missing_ok=True)
    payload = input_text(case)
    names["input"].write_bytes(payload)
    pcm_tmp = checked_work(case_dir / "samples.s32le.tmp")
    log_tmp = checked_work(case_dir / "events.jsonl.tmp")
    try:
        with pcm_tmp.open("wb") as pcm, log_tmp.open("wb") as log:
            subprocess.run([str(executable)], input=payload, stdout=pcm, stderr=log,
                           check=True, cwd=ROOT, env=env, timeout=60)
    except subprocess.SubprocessError as error:
        raise ValueError(f"Case {case['id']} failed; see {log_tmp}: {error}") from error
    frames = case["duration_clocks"] // 4
    if pcm_tmp.stat().st_size != frames * 4 * 4:
        raise ValueError(f"Wrong PCM length for {case['id']}")
    previous = 0
    count = 0
    for line in log_tmp.read_text(encoding="utf-8").splitlines():
        event = json.loads(line)
        time = integer(event.get("t"), previous, case["duration_clocks"] - 1, "logged time")
        previous = time
        if "type" not in event:
            raise ValueError(f"Invalid device log in {case['id']}")
        count += 1
    pcm_tmp.replace(names["pcm"])
    log_tmp.replace(names["events"])
    metadata = dict(provenance)
    metadata.update({"case_id": case["id"], "suite": str(suite_path), "suite_sha256": suite_hash,
                     "clock_hz": 3993600, "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX",
                     "initial_prescale": 6, "sample_step_clocks": 4, "first_sample_clock": 0,
                     "duration_clocks": case["duration_clocks"], "frames": frames,
                     "channels": ["fm", "ssg_a", "ssg_b", "ssg_c"], "sample_format": "s32le-interleaved",
                     "log_records": count, "status": "rendered; expectations not yet checked",
                     "artifacts": {key: {"path": str(names[key].relative_to(ROOT)),
                                          "bytes": names[key].stat().st_size,
                                          "sha256": sha256(names[key].read_bytes())}
                                   for key in ("pcm", "events", "input")}})
    names["metadata"].write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Rendered {case['id']}: {frames} frames, {count} log records", flush=True)
    return {"case_id": case["id"], "metadata": str(names["metadata"].relative_to(ROOT)),
            "metadata_sha256": sha256(names["metadata"].read_bytes())}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--suite", action="append", required=True, type=Path, help="YM2203 JSON suite; repeat for multiple files")
    parser.add_argument("--case", action="append", default=[], help="render only these case IDs; repeat to select several")
    parser.add_argument("--list", action="store_true", help="validate input and list cases without compiling or writing")
    parser.add_argument("--output-dir", type=Path, default=WORK / "audio-reference", help="output directory below repository .work")
    parser.add_argument("--zig", default="zig", help="Zig executable used as the C++14 compiler")
    args = parser.parse_args()
    try:
        selected = []
        all_ids = set()
        for path in args.suite:
            path = path.resolve()
            suite, suite_hash = load_suite(path)
            for case in suite["cases"]:
                if case["id"] in all_ids:
                    raise ValueError(f"Duplicate case id: {case['id']}")
                all_ids.add(case["id"])
                if not args.case or case["id"] in args.case:
                    selected.append((path, suite_hash, case))
        if set(args.case) - all_ids:
            raise ValueError(f"Unknown case ids: {sorted(set(args.case) - all_ids)}")
        if args.list:
            for _, _, case in selected:
                print(case["id"])
            return 0
        out = checked_work(args.output_dir)
        zig = shutil.which(args.zig)
        if zig is None:
            raise ValueError(f"Zig executable not found: {args.zig}")
        out.mkdir(parents=True, exist_ok=True)
        manifest_path = checked_work(out / "render-manifest.json")
        manifest_path.unlink(missing_ok=True)
        executable, env, provenance = build_renderer(zig)
        results = [render_case(executable, env, provenance, out, path, digest, case)
                   for path, digest, case in selected]
        manifest_path.write_text(json.dumps({"reference_revision": REVISION, "cases": results}, indent=2) + "\n",
                                 encoding="utf-8", newline="\n")
        print(f"Rendered {len(results)} cases; full expectation comparison remains a separate task.")
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print(f"ymfm renderer: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
