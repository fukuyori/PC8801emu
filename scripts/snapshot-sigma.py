#!/usr/bin/env python3
"""Save the pinned Sigma source blobs, without using modified working-tree files."""

import argparse
import hashlib
import json
import subprocess
from pathlib import Path

REVISION = "1ebef4af1f6ae4713af9ce15a7d7a2860543969a"
UPSTREAM = "https://github.com/fukuyori/ForthSigma"
FILES = (
    "LICENSE", "VERSION", "emu/6502/bus.fs", "emu/z80/cpu.fs", "emu/z80/z80.fs",
    "emu/z80/tests/run.fs",
    "emu/z80/tests/steps.fs", "emu/z80/tests/public.py", "emu/z80/bench/mix.fs",
)
ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", required=True, type=Path, help="local Sigma Git checkout")
    args = parser.parse_args()
    destination = ROOT / "vendor" / "sigma"
    # Read and validate everything before publishing any snapshot file.
    blobs = {}
    for name in FILES:
        blobs[name] = subprocess.run(
            ["git", "-C", str(args.source), "cat-file", "blob", f"{REVISION}:{name}"],
            check=True, capture_output=True,
        ).stdout
    manifest = {
        "upstream": UPSTREAM,
        "revision": REVISION,
        "version": blobs["VERSION"].decode("utf-8").strip(),
        "files": [],
    }
    for name, data in blobs.items():
        target = destination / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
        manifest["files"].append({
            "path": name,
            "git_blob": hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest(),
            "sha256": hashlib.sha256(data).hexdigest(),
        })
    (destination / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n",
    )
    print(f"Saved {len(blobs)} pinned source blobs at {destination}")


if __name__ == "__main__":
    main()
