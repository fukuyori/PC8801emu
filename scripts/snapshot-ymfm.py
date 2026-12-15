#!/usr/bin/env python3
"""Fetch or verify the fixed ymfm sources used only by offline audio tests."""

import argparse
import hashlib
import json
from pathlib import Path
import sys
import urllib.request

REVISION = "7c14828549bcfc0fde5347aa32518eb25386d68b"
UPSTREAM = "https://github.com/aaronsgiles/ymfm"
FILES = (
    "LICENSE", "src/ymfm.h", "src/ymfm_fm.h", "src/ymfm_fm.ipp",
    "src/ymfm_opn.h", "src/ymfm_opn.cpp", "src/ymfm_ssg.h",
    "src/ymfm_ssg.cpp", "src/ymfm_adpcm.h", "src/ymfm_adpcm.cpp",
)
ROOT = Path(__file__).resolve().parents[1]
DESTINATION = ROOT / "vendor" / "ymfm"


def source_url(name):
    return f"https://raw.githubusercontent.com/aaronsgiles/ymfm/{REVISION}/{name}"


def record(name, data):
    return {
        "path": name,
        "source": source_url(name),
        "git_blob": hashlib.sha1(b"blob " + str(len(data)).encode("ascii") + b"\0" + data).hexdigest(),
        "sha256": hashlib.sha256(data).hexdigest(),
    }


def check_license(name, data):
    header = data[:2048].decode("utf-8")
    if "BSD 3-Clause License" not in header or "Copyright (c) 2021, Aaron Giles" not in header:
        raise ValueError(f"Unexpected license in {name}")


def checked_destination(name):
    target = DESTINATION / name
    if not target.resolve().is_relative_to(ROOT):
        raise ValueError(f"Snapshot target leaves the repository: {target}")
    return target


def verify():
    manifest = json.loads(checked_destination("manifest.json").read_text(encoding="utf-8"))
    if manifest.get("upstream") != UPSTREAM or manifest.get("revision") != REVISION:
        raise ValueError("Unexpected ymfm reference identity")
    records = manifest.get("files", [])
    if len(records) != len(FILES) or [item.get("path") for item in records] != list(FILES):
        raise ValueError("Unexpected ymfm file manifest")
    for expected in records:
        name = expected["path"]
        data = checked_destination(name).read_bytes()
        check_license(name, data)
        if expected != record(name, data):
            raise ValueError(f"ymfm snapshot mismatch: {name}")
    return manifest


def snapshot():
    # Download and validate all ten files before publishing any of them.
    blobs = {}
    for name in FILES:
        request = urllib.request.Request(source_url(name), headers={"User-Agent": "PC8801emu-audio-reference"})
        with urllib.request.urlopen(request, timeout=30) as response:
            data = response.read()
        check_license(name, data)
        target = checked_destination(name)
        if target.exists() and target.read_bytes() != data:
            raise ValueError(f"Refusing to overwrite a changed snapshot: {target}")
        blobs[name] = data
    manifest = {
        "upstream": UPSTREAM,
        "revision": REVISION,
        "purpose": "offline verification only; never linked into the Forth emulator",
        "license": "BSD-3-Clause",
        "copyright": "Copyright (c) 2021, Aaron Giles",
        "files": [record(name, data) for name, data in blobs.items()],
    }
    for name, data in blobs.items():
        target = checked_destination(name)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    checked_destination("manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n",
    )
    verify()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--verify", action="store_true", help="verify the existing snapshot without network access or writes")
    args = parser.parse_args()
    try:
        if args.verify:
            verify()
        else:
            snapshot()
    except (OSError, ValueError, KeyError) as error:
        print(f"ymfm snapshot: {error}", file=sys.stderr)
        return 1
    print(f"Verified {len(FILES)} fixed ymfm files at {REVISION}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
