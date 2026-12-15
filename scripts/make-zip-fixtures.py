#!/usr/bin/env python3
"""Generate synthetic ZIP fixtures in .work and run Sigma ZIP tests."""

import argparse
import re
import shutil
import struct
import subprocess
import tempfile
import warnings
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def disk(label):
    data = bytearray(688)
    data[:len(label)] = label
    struct.pack_into("<I", data, 28, len(data))
    return data


def make_fixtures(directory):
    with zipfile.ZipFile(directory / "one.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("README.txt", b"Self-authored artificial fixture.")
        archive.writestr("folder/Single.D88", disk(b"ZIP disk A"))
    with zipfile.ZipFile(directory / "many.zip", "w") as archive:
        archive.writestr("a.d88", disk(b"ZIP disk A"))
        archive.writestr("dir/B.D88", disk(b"ZIP disk B"), compress_type=zipfile.ZIP_DEFLATED)
        archive.writestr("folder.d88/", b"")
        archive.writestr("notdisk.d88.txt", b"not a disk")
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", UserWarning)
        with zipfile.ZipFile(directory / "duplicate.zip", "w") as archive:
            archive.writestr("same.d88", disk(b"ZIP disk A"))
            archive.writestr("same.d88", disk(b"ZIP disk B"))
    with zipfile.ZipFile(directory / "none.zip", "w") as archive:
        archive.writestr("readme.txt", b"not a disk")
    with zipfile.ZipFile(directory / "empty.zip", "w"):
        pass
    with zipfile.ZipFile(directory / "directory.zip", "w") as archive:
        archive.writestr("directory.d88/", b"")
    with zipfile.ZipFile(directory / "raw.zip", "w") as archive:
        archive.writestr("first.d88", disk(b"ZIP disk A"))
        archive.writestr("ok.d88", disk(b"ZIP disk B"))
    with zipfile.ZipFile(directory / "larger.zip", "w") as archive:
        archive.writestr("larger.d88", disk(b"ZIP disk A") + b"x")
    with zipfile.ZipFile(directory / "zero-entry.zip", "w") as archive:
        archive.writestr("empty.d88", b"")
    original = bytearray((directory / "raw.zip").read_bytes())
    central = original.index(b"PK\x01\x02")
    variants = {
        "bad-crc.zip": ((central + 16, "<I", 0),),
        "bad-length.zip": ((central + 24, "<I", 689),),
        "unsupported.zip": ((8, "<H", 99), (central + 10, "<H", 99)),
        "encrypted.zip": ((6, "<H", 1), (central + 8, "<H", 1)),
        "huge-entry.zip": ((central + 24, "<I", 0xFFFFFFFE),),
    }
    for name, patches in variants.items():
        changed = bytearray(original)
        for offset, kind, value in patches:
            struct.pack_into(kind, changed, offset, value)
        (directory / name).write_bytes(changed)
    (directory / "malformed.zip").write_bytes(b"Not a ZIP directory" * 3)
    (directory / "truncated.zip").write_bytes((directory / "one.zip").read_bytes()[:-10])
    with (directory / "oversized.zip").open("wb") as output:
        output.seek(8 * 1024 * 1024)
        output.write(b"\0")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    args = parser.parse_args()
    sigma = shutil.which(args.sigma) or str(Path(args.sigma).expanduser().resolve())
    work = ROOT / ".work"
    work.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="zip 日本語 ", dir=work) as directory:
        fixtures = Path(directory)
        make_fixtures(fixtures)
        result = subprocess.run([sigma, str(ROOT / "tests/disk/zip.fs"), str(fixtures)], cwd=ROOT,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                text=True, encoding="utf-8", errors="replace")
        print(result.stdout, end="")
    if result.returncode:
        return result.returncode
    # Sigma may print a Forth load error and still return native exit code zero.
    if not re.search(r"^\d+ ZIP checks, 0 failures\s*$", result.stdout, re.MULTILINE):
        print("ZIP tests did not report successful completion.")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
