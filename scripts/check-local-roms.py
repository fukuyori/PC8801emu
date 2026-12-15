#!/usr/bin/env python3
"""Check local standard-ROM fingerprints and load them in Sigma; never copy ROMs."""

import argparse
import hashlib
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
# MAME 922fe7634458e210f17941c021cf597fa391323e:
# src/mame/nec/pc8801.cpp and src/devices/bus/nec_fdd/pc80s31k.cpp.
ROMS = (
    ("pc8801mk2sr/mk2sr_n80.rom", 32768, "5b922ed9de07d2a729bdf1da7b57c50ddf08809a"),
    ("pc8801mk2sr/mk2sr_n88.rom", 32768, "3b31fc68fa7f47b21c1a1cb027b86b9e87afbfff"),
    ("pc8801mk2sr/mk2sr_n88_0.rom", 8192, "d239c26ad7ac5efac6e947b0e9549b1534aa970d"),
    ("pc8801mk2sr/n88_1.rom", 8192, "8528eef7946edf6501a6ccb1f416b60c64efac7c"),
    ("pc8801mk2sr/n88_2.rom", 8192, "b7c8bcea219b77d9cc3ee0efafe343cc307425d1"),
    ("pc8801mk2sr/n88_3.rom", 8192, "efce0b51cab9f0da6cf68507757f1245a2867a72"),
    ("pc8801mk2sr/kanji1.rom", 131072, "82e11a177af6a5091dd67f50a2f4bafda84d6556"),
    ("pc80s31/disk.rom", 2048, "bb7103a0818850a039c67ff666a31ce49a8d516f"),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    parser.add_argument("--rom-root", type=Path, default=ROOT / "roms", help="parent of pc8801mk2sr and pc80s31")
    parser.add_argument("--require", action="store_true", help="treat missing ROMs as failure instead of skip (77)")
    args = parser.parse_args()
    missing = [name for name, _, _ in ROMS if not (args.rom_root / name).is_file()]
    if missing:
        print(("FAIL" if args.require else "SKIP") + ": missing local ROM files: " + ", ".join(missing))
        return 1 if args.require else 77
    for name, size, digest in ROMS:
        path = args.rom_root / name
        if path.stat().st_size != size or hashlib.sha1(path.read_bytes()).hexdigest() != digest:
            print("FAIL: size or fingerprint differs from the pinned MAME set: " + name)
            return 1
    print("Verified 8 local ROM fingerprints against the pinned MAME set.", flush=True)
    sigma = shutil.which(args.sigma) or str(Path(args.sigma).expanduser().resolve())
    result = subprocess.run([sigma, str(ROOT / "tests/roms/local.fs"), str(args.rom_root.resolve())], cwd=ROOT)
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
