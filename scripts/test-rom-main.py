#!/usr/bin/env python3
"""Build artificial main ROM sets and run the transactional loader tests."""

import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
IMAGES = (
    ("mk2sr_n80.rom", 32768),
    ("mk2sr_n88.rom", 32768),
    ("mk2sr_n88_0.rom", 8192),
    ("n88_1.rom", 8192),
    ("n88_2.rom", 8192),
    ("n88_3.rom", 8192),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    args = parser.parse_args()
    sigma = shutil.which(args.sigma) or str(Path(args.sigma).expanduser().resolve())
    work = ROOT / ".work"
    work.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="rom main 日本語 ", dir=work) as directory:
        fixtures = Path(directory)
        for variant in ("good", "missing", "short", "long"):
            target = fixtures / variant / "pc8801mk2sr"
            target.mkdir(parents=True)
            for index, (name, size) in enumerate(IMAGES):
                if variant == "missing" and index == 3:
                    continue
                if variant == "short" and index == 1:
                    size -= 1
                if variant == "long" and index == 4:
                    size += 1
                (target / name).write_bytes(bytes([17 + index]) * size)
        result = subprocess.run(
            [sigma, str(ROOT / "tests/roms/load-main.fs"), str(fixtures)], cwd=ROOT,
        )
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
