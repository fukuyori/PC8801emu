#!/usr/bin/env python3
"""Generate artificial binary files and run Sigma's strict file reader tests."""

import argparse
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Sigma executable path or command")
    args = parser.parse_args()
    sigma = shutil.which(args.sigma) or str(Path(args.sigma).expanduser().resolve())
    work = ROOT / ".work"
    work.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="rom-read-", dir=work) as directory:
        fixtures = Path(directory)
        payload = bytes([0, 26, 13, 10, 255, 128, 65, 0])
        (fixtures / "exact.bin").write_bytes(payload)
        (fixtures / "short.bin").write_bytes(payload[:-1])
        (fixtures / "long.bin").write_bytes(payload + b"\x01")
        (fixtures / "empty.bin").write_bytes(b"")
        result = subprocess.run(
            [sigma, str(ROOT / "tests/roms/read-file.fs"), str(fixtures)], cwd=ROOT,
        )
    return result.returncode


if __name__ == "__main__":
    raise SystemExit(main())
