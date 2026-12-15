#!/usr/bin/env python3
"""Verify engine prepare dirty/cadence and warm reset against fixed ymfm."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
ROOT=Path(__file__).resolve().parents[1]
SHA="7c14828549bcfc0fde5347aa32518eb25386d68b"
def digest(data):
    return hashlib.sha256(data).hexdigest()
def program():
    return f'''INCLUDE {(ROOT / "src/audio/fm-channel.fs").as_posix()}
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL
CREATE PCTX /FM ALLOT PCTX FM-RESET
: PW ( value reg -- ) PCTX FM-WRITE ;
: EVENTS {{ t -- }}
 t 256 < IF 0 t PW THEN
 t 300 = IF 1 48 PW 31 80 PW 34 164 PW 105 160 PW 16 40 PW THEN
 t 1000 = t 8500 = OR IF PCTX FM-WARM-RESET THEN
 t 1500 = IF -1 0 0 PCTX FM-OPERATOR ! THEN
 t 6000 = IF 0 0 0 PCTX FM-OPERATOR ! THEN
 t 7200 = IF 99 175 PW THEN ;
: RUN ( -- ) 12000 0 DO I EVENTS PCTX FM-CHANNEL-CLOCK
 I . PCTX FM-EG-COUNTER@ . PCTX FM-PREPARE-COUNT + @ . PCTX FM-MODIFIED + @ .
 3 0 DO 4 0 DO J I PCTX FM-EG-ATTEN@ . J I PCTX FM-EG-STAGE@ .
 J I PCTX FM-EG-KEY@ . J I PCTX FM-PHASE@ 10 RSHIFT . LOOP LOOP CR
 PCTX FM-CHANNEL-CAPTURE-ALL LOOP ;
RUN BYE
'''
def rows(data):
    result=[tuple(map(int,line.split())) for line in data.decode("ascii").splitlines()]
    if len(result)!=12000 or any(len(row)!=52 or row[0]!=i for i,row in enumerate(result)):
        raise ValueError("Invalid trace shape/order")
    return result
def compare(expected,actual):
    if expected!=actual:
        first=next((i for i,(a,b) in enumerate(zip(expected,actual)) if a!=b),min(len(expected),len(actual)))
        raise ValueError(f"Prepare trace mismatch at tick {first}")
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma",required=True,help="Fixed Sigma executable")
    parser.add_argument("--zig",default="zig",help="Zig C++14 compiler")
    args=parser.parse_args()
    sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig: parser.error("Both executables must exist")
    build=ROOT/".work/fm-prepare";build.mkdir(parents=True,exist_ok=True)
    env=os.environ.copy()
    for key,folder in {"ZIG_GLOBAL_CACHE_DIR":"cache-global","ZIG_LOCAL_CACHE_DIR":"cache-local","TEMP":"tmp","TMP":"tmp","TMPDIR":"tmp"}.items():
        directory=build/folder;directory.mkdir(exist_ok=True);env[key]=str(directory)
    subprocess.run([sys.executable,str(ROOT/"scripts/snapshot-ymfm.py"),"--verify"],cwd=ROOT,check=True)
    exe=build/("prepare.exe" if os.name=="nt" else "prepare")
    command=[zig,"c++","-std=c++14","-O2","-I",str(ROOT/"vendor/ymfm/src"),str(ROOT/"tests/audio/reference/prepare.cpp"),str(ROOT/"vendor/ymfm/src/ymfm_ssg.cpp"),str(ROOT/"vendor/ymfm/src/ymfm_adpcm.cpp"),"-o",str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    forth=build/"dump.fs";forth.write_text(program(),encoding="utf-8",newline="\n")
    oracle=subprocess.check_output([str(exe)],cwd=ROOT,env=env,timeout=30)
    actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=30)
    repeated=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=30)
    expected,observed=rows(oracle),rows(actual);compare(expected,observed);compare(observed,rows(repeated))
    # Distinguish a one-tick cadence error, a lost dirty bit, and a lost warm EG counter.
    for tick,column in ((5097,2),(7200,3),(1000,1)):
        mutated=list(observed);row=list(mutated[tick]);row[column]+=1;mutated[tick]=tuple(row)
        try: compare(expected,mutated)
        except ValueError: pass
        else: raise ValueError("Negative mutation accepted")
    (build/"oracle.txt").write_bytes(oracle);(build/"forth.txt").write_bytes(actual)
    inputs=[ROOT/"vendor/ymfm/manifest.json",ROOT/"tests/audio/reference/prepare.cpp",Path(__file__),ROOT/"src/audio/fm-state.fs",ROOT/"src/audio/fm-channel.fs",forth]
    report={"reference_revision":SHA,"ticks":len(observed),"integer_values_exact":len(observed)*52,"repeated_exact":True,"negative_mutations_rejected":3,"canonical_sha256":digest(json.dumps(observed,separators=(",",":")).encode()),"oracle_sha256":digest(oracle),"forth_sha256":digest(actual),"sigma_version":subprocess.check_output([sigma,"--version"],text=True).strip(),"sigma_sha256":digest(Path(sigma).read_bytes()),"compiler_version":subprocess.check_output([zig,"version"],text=True).strip(),"command":command,"inputs_sha256":{str(p.relative_to(ROOT)):digest(p.read_bytes()) for p in inputs},"csm_checked":False,"hardware_checked":False}
    (build/"result.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8",newline="\n")
    print(f"PASS {len(observed)} ticks / {len(observed)*52} exact integers; repeat exact; 3 negative mutations rejected")
    print(report["canonical_sha256"])
    return 0
if __name__=="__main__":
    try: raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as error:
        print(f"Prepare verification failed: {error}",file=sys.stderr);raise SystemExit(1)
