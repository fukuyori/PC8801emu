#!/usr/bin/env python3
"""Generate artificial standard ROM sets and run the whole-set/mode tests."""

import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
IMAGES = (
    ("pc8801mk2sr/mk2sr_n80.rom", 32768),
    ("pc8801mk2sr/mk2sr_n88.rom", 32768),
    ("pc8801mk2sr/mk2sr_n88_0.rom", 8192),
    ("pc8801mk2sr/n88_1.rom", 8192),
    ("pc8801mk2sr/n88_2.rom", 8192),
    ("pc8801mk2sr/n88_3.rom", 8192),
    ("pc8801mk2sr/kanji1.rom", 131072),
    ("pc80s31/disk.rom", 2048),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    args = parser.parse_args()
    sigma = shutil.which(args.sigma) or str(Path(args.sigma).expanduser().resolve())
    work = ROOT / ".work"
    work.mkdir(exist_ok=True)
    variants = ("good", "missing-kanji", "missing-sub", "short-kanji", "long-sub", "fr-only", "kanji2-only")
    with tempfile.TemporaryDirectory(prefix="rom set 日本語 ", dir=work) as directory:
        fixtures = Path(directory)
        for variant in variants:
            for index, (relative, size) in enumerate(IMAGES):
                if variant == "missing-kanji" and index == 6:
                    continue
                if variant == "missing-sub" and index == 7:
                    continue
                if variant == "short-kanji" and index == 6:
                    size -= 1
                if variant == "long-sub" and index == 7:
                    size += 1
                if variant == "fr-only" and index == 7:
                    relative = "pc80s31/mk2fr_disk.rom"
                if variant == "kanji2-only" and index == 6:
                    relative = "pc8801mk2sr/kanji2.rom"
                target = fixtures / variant / relative
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(bytes([17 + index]) * size)
        result = subprocess.run(
            [sigma, str(ROOT / "tests/roms/load-set.fs"), str(fixtures)], cwd=ROOT,
        )
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
