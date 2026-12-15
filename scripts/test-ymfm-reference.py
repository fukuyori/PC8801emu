#!/usr/bin/env python3
"""Build and run the offline ymfm smoke test with Zig C++; outputs stay in .work."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--zig", default="zig", help="Zig executable used as the C++14 compiler (default: zig on PATH)")
    args = parser.parse_args()
    zig = shutil.which(args.zig)
    if zig is None:
        parser.error(f"Zig executable was not found: {args.zig}")
    build = ROOT / ".work" / "ymfm-reference"
    if not build.resolve().is_relative_to(ROOT):
        parser.error("Build output leaves the repository")
    build.mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    for key, directory in {
        "ZIG_GLOBAL_CACHE_DIR": build / "cache-global",
        "ZIG_LOCAL_CACHE_DIR": build / "cache-local",
        "TEMP": build / "tmp", "TMP": build / "tmp", "TMPDIR": build / "tmp",
    }.items():
        if not directory.resolve().is_relative_to(ROOT):
            parser.error(f"Compiler directory leaves the repository: {directory}")
        directory.mkdir(parents=True, exist_ok=True)
        env[key] = str(directory)
    try:
        subprocess.run([sys.executable, str(ROOT / "scripts" / "snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT, env=env)
        version = subprocess.run([zig, "version"], check=True, capture_output=True, text=True, env=env).stdout.strip()
        source = ROOT / "vendor" / "ymfm" / "src"
        executable = build / ("smoke.exe" if os.name == "nt" else "smoke")
        command = [zig, "c++", "-std=c++14", "-O2", "-I", str(source),
                   str(ROOT / "tests" / "audio" / "reference" / "smoke.cpp"),
                   str(source / "ymfm_opn.cpp"), str(source / "ymfm_ssg.cpp"),
                   str(source / "ymfm_adpcm.cpp"), "-o", str(executable)]
        print("Compiler:", zig, version, flush=True)
        print("Command:", json.dumps(command), flush=True)
        subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
        result = subprocess.run([str(executable)], check=True, cwd=ROOT, env=env,
                                capture_output=True, text=True, timeout=30)
        output = json.loads(result.stdout)
        expected = {"reset_silent": True, "ssg_tone": True, "fm_tone": True, "sample_rate": 998400}
        if output != expected:
            raise ValueError(f"Unexpected smoke result: {output}")
        manifest_bytes = (ROOT / "vendor" / "ymfm" / "manifest.json").read_bytes()
        report = {"compiler": zig, "compiler_version": version, "command": command,
                  "platform": platform.platform(), "machine": platform.machine(),
                  "reference_revision": "7c14828549bcfc0fde5347aa32518eb25386d68b",
                  "manifest_sha256": hashlib.sha256(manifest_bytes).hexdigest(),
                  "result": output}
        (build / "smoke-result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
        print(json.dumps(output, sort_keys=True))
        print("PASS: verification-only smoke; complete event/case rendering is not implemented here.")
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"ymfm reference test: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
