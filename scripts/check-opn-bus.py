#!/usr/bin/env python3
"""Compare represented OPN warm-reset state with fixed ymfm public save_restore."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def program():
    source = (ROOT / "src/audio/opn-io.fs").as_posix()
    return f'''INCLUDE {source}
ALSO PC88-FM ALSO PC88-OPN DEFINITIONS DECIMAL
CREATE FM-TEST /FM ALLOT CREATE OPN-TEST /OPN ALLOT VARIABLE SEQUENCE
CREATE COUNTERS 0 , 1 , 2 , 305419896 , 4294967295 ,
: ROW {{ tag index value -- }} tag EMIT SPACE index . value . CR ;
: W ( value reg -- ) 100 OPN-TEST OPN-ADDRESS! 100 OPN-TEST OPN-DATA! ;
: PREPARE {{ scale counter -- }}
 FM-TEST FM-RESET FM-TEST OPN-TEST OPN-INIT
 scale 2 = IF 47 ELSE 45 THEN 100 OPN-TEST OPN-ADDRESS!
 scale 3 = IF 46 100 OPN-TEST OPN-ADDRESS! THEN
 192 7 W 165 14 W 55 48 W 14 100 OPN-TEST OPN-ADDRESS!
 counter FM-TEST FM-EG-COUNTER + !
 FM-TEST 256 90 FILL
 3 0 DO I FM-TEST FM-CHANNEL /FM-CHANNEL 90 FILL LOOP
 3 0 DO 4 0 DO J I FM-TEST FM-OPERATOR /FM-OPERATOR 90 FILL LOOP LOOP
 OPN-TEST OPN-WARM-RESET ;
: SNAP ( -- )
 65 SEQUENCE @ OPN-TEST OPN-ADDRESS@ ROW
 80 SEQUENCE @ OPN-TEST OPN-PRESCALE@ ROW
 69 SEQUENCE @ FM-TEST FM-EG-COUNTER + @ ROW
 78 SEQUENCE @ OPN-TEST OPN>NOW + @ ROW
 66 SEQUENCE @ OPN-TEST OPN>BUSY-END + @ ROW
 83 SEQUENCE @ 100 OPN-TEST OPN-STATUS@ ROW
 82 SEQUENCE @ 100 OPN-TEST OPN-DATA@ ROW
 70 SEQUENCE @ 144 OPN-TEST OPN-FM-DIVIDER / ROW
 71 SEQUENCE @ OPN-TEST OPN-SSG-CLOCK-RATIO >R 144 * R> / ROW
 90 SEQUENCE @ OPN-TEST OPN>BUSY-END + @ OPN-TEST OPN-STATUS@ ROW
 16 0 DO 73 SEQUENCE @ 16 * I + I OPN-TEST OPN-SSG-REG@ ROW LOOP
 256 0 DO 68 SEQUENCE @ 256 * I + I FM-TEST FM-REG@ ROW LOOP
 3 0 DO 3 0 DO 72 SEQUENCE @ 9 * J 3 * + I + J FM-TEST FM-CHANNEL FM-CH-FB-OLDER + I CELLS + @ ROW LOOP LOOP
 3 0 DO 4 0 DO J I FM-TEST FM-OPERATOR {{ op -- }}
  79 SEQUENCE @ 72 * J 4 * I + 6 * + {{ tag index -- }}
  tag index op FM-OP-PHASE + @ ROW tag index 1+ op FM-OP-EG-ATTEN + @ ROW
  tag index 2 + op FM-OP-EG-STAGE + @ ROW tag index 3 + op FM-OP-EG-INVERT + @ ROW
  tag index 4 + op FM-OP-EG-KEY + @ ROW tag index 5 + op @ 1 AND ROW
 LOOP LOOP 1 SEQUENCE +! ;
: ALL ( -- ) 3 0 DO I CASE 0 OF 6 ENDOF 1 OF 3 ENDOF 2 OF 2 ENDOF ENDCASE
 5 0 DO DUP COUNTERS I CELLS + @ PREPARE SNAP LOOP DROP LOOP ;
ALL ." OPN warm complete" CR BYE
'''


def rows(data, ending):
    text = data.decode("utf-8", "replace")
    if ending not in text.splitlines():
        raise ValueError(f"Missing completion line: {ending}")
    result = []
    for line in text.splitlines():
        if line == ending:
            continue
        match = re.fullmatch(r"([A-Z])\s+(\d+)\s+(-?\d+)\s*", line)
        if not match:
            raise ValueError(f"Unexpected result line: {line!r}")
        result.append((match[1], int(match[2]), int(match[3])))
    return result


def compare(expected, actual):
    if len(expected) != len(actual):
        raise ValueError(f"Row count differs: {len(expected)} vs {len(actual)}")
    for index, pair in enumerate(zip(expected, actual)):
        if pair[0] != pair[1]:
            raise ValueError(f"Mismatch row {index}: {pair}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True)
    parser.add_argument("--zig", default="zig")
    args = parser.parse_args()
    sigma, zig = shutil.which(args.sigma), shutil.which(args.zig)
    if sigma is None or zig is None:
        parser.error("Both --sigma and --zig must name existing executables")
    build = ROOT / ".work/opn-bus"
    build.mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    for key, folder in {"ZIG_GLOBAL_CACHE_DIR": "global", "ZIG_LOCAL_CACHE_DIR": "local",
                        "TEMP": "tmp", "TMP": "tmp", "TMPDIR": "tmp"}.items():
        directory = build / folder
        directory.mkdir(exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
    executable = build / ("opn-bus.exe" if os.name == "nt" else "opn-bus")
    subprocess.run([zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
                    str(ROOT / "tests/audio/reference/opn-bus.cpp"), str(ROOT / "vendor/ymfm/src/ymfm_ssg.cpp"),
                    str(ROOT / "vendor/ymfm/src/ymfm_adpcm.cpp"), "-o", str(executable)],
                   check=True, cwd=ROOT, env=env, timeout=240)
    forth = build / "warm.fs"
    forth.write_text(program(), encoding="utf-8", newline="\n")
    expected = rows(subprocess.run([str(executable)], check=True, capture_output=True, cwd=ROOT,
                                   env=env, timeout=30).stdout, "OPN oracle complete")
    actual = rows(subprocess.run([sigma, str(forth)], check=True, capture_output=True, cwd=ROOT,
                                 env=env, timeout=30).stdout, "OPN warm complete")
    if len(expected) != 5445:
        raise ValueError(f"Unexpected fixed row count {len(expected)}")
    compare(expected, actual)
    for index in (0, 2, 6, 27, len(actual) - 1):
        changed = actual.copy()
        tag, number, value = changed[index]
        changed[index] = (tag, number, value + 1)
        try:
            compare(expected, changed)
        except ValueError:
            continue
        raise ValueError(f"Mutation at {index} was not rejected")
    print(f"{len(expected)} OPN warm rows exact, 5 mutations rejected")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
