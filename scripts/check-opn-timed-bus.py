#!/usr/bin/env python3
"""Compare front timedbus status/BUSY/deadlines against actual whole YM2203."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
ROOT=Path(__file__).resolve().parents[1]
SHA='7c14828549bcfc0fde5347aa32518eb25386d68b'
def digest(b):return hashlib.sha256(b).hexdigest()
def commands():
    events=[]
    def e(t,op,v=0):events.append((t,op,v))
    def w(t,r,v):e(t,'A',r);e(t,'D',v)
    for initial_scale in (2,3,6):
        for mode in range(256):
            e(0,'C');e(0,'A',45)
            if initial_scale==3:e(0,'A',46)
            if initial_scale==2:e(0,'A',47)
            w(0,36,255);w(0,37,3);w(0,38,255);w(1,39,mode)
            for t in (23,24,35,36,71,72,73):e(t,'S')
            e(74,'A',47);e(74,'A',46);e(75,'S')
            w(80,37,2);w(81,38,254);e(192,'S');w(216,39,mode^48);e(300,'S')
            e(301,'W');e(301,'S');e(400,'S')
    # GPIO input/output, FM readback and direction; callbacks on reference use fixedA5.
    e(0,'C')
    for raw in range(256):
        t=raw*8;w(t,7,raw);w(t+1,14,raw);w(t+2,15,255-raw)
        e(t+3,'A',14);e(t+3,'R');e(t+4,'A',15);e(t+4,'R')
    return events

def program(events):
    text=f"INCLUDE {(ROOT/'src/audio/opn-timed-bus.fs').as_posix()}\nALSO PC88-FM ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE ALSO PC88-OPN-TIMED-BUS DEFINITIONS DECIMAL\n"
    text+='CREATE RF /FM ALLOT CREATE RO /OPN ALLOT CREATE RT /OPT ALLOT CREATE RP /OPH ALLOT CREATE RB /OTB ALLOT VARIABLE RSEQ VARIABLE RESULT\n'
    text+=": RINPUT ( now opn -- value ) 2DROP 165 ;\n: RCOLD ( -- ) RF RT OPT-INIT RF RO OPN-INIT RP OPH-INIT RO RT RP RB OTB-INIT ['] RINPUT ['] RINPUT RB OTB-INPUTS! ;\n"
    text+=': RROW ( -- ) RSEQ @ . RO OPN>NOW + @ . RESULT @ . RO OPN>STATUS + @ RO OPN>NOW + @ RO OPN>BUSY-END + @ < IF 128 OR THEN . RO OPN-ADDRESS@ . RO OPN-PRESCALE@ . RO OPN>BUSY-END + @ . 0 RT OPT-DEADLINE@ . 1 RT OPT-DEADLINE@ . RT OPT-IRQ@ . RP OPH-INDEX@ . RP OPH-TICKS@ . 40 36 DO I RF FM-REG@ . LOOP 16 0 DO I RO OPN-SSG-REG@ . LOOP CR 1 RSEQ +! ;\n'
    for t,op,v in events:
        text+='-1 RESULT ! '
        if op=='C':text+='RCOLD'
        elif op=='A':text+=f'{v} {t} RB OTB-ADDRESS!'
        elif op=='D':text+=f'{v} {t} RB OTB-DATA!'
        elif op=='S':text+=f'{t} RB OTB-STATUS@ RESULT !'
        elif op=='R':text+=f'{t} RB OTB-DATA@ RESULT !'
        elif op=='W':text+=f'{t} RB OTB-WARM-RESET'
        text+=' RROW\n'
    return text+'BYE\n'

def rows(data,events):
    result=[tuple(map(int,line.split())) for line in data.decode('ascii').splitlines()]
    if len(result)!=len(events) or any(len(r)!=32 or r[0]!=n or r[1]!=events[n][0] for n,r in enumerate(result)):raise ValueError('Invalid timedbus trace shape')
    return result

def compare(a,b):
    if a!=b:
        n=next((i for i,(x,y) in enumerate(zip(a,b)) if x!=y),min(len(a),len(b)))
        raise ValueError(f'Timedbus row{n} differs: {a[n:n+1]} vs {b[n:n+1]}')

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--sigma',required=True);p.add_argument('--zig',default='zig');args=p.parse_args()
    sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig:p.error('Both executables must exist')
    build=ROOT/'.work/opn-timed-bus';build.mkdir(parents=True,exist_ok=True);env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        path=build/folder;path.mkdir(exist_ok=True);env[key]=str(path)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('timed-bus.exe' if os.name=='nt' else 'timed-bus')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/timed-bus.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    events=commands();payload=(str(len(events))+'\n'+''.join(f'{t} {op} {v}\n' for t,op,v in events)).encode('ascii');(build/'input.txt').write_bytes(payload)
    forth=build/'dump.fs';forth.write_text(program(events),encoding='utf-8',newline='\n')
    oracle=subprocess.check_output([str(exe)],input=payload,cwd=ROOT,env=env,timeout=90)
    again=subprocess.check_output([str(exe)],input=payload,cwd=ROOT,env=env,timeout=90)
    actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=60)
    repeat=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=60)
    expected,observed=rows(oracle,events),rows(actual,events);compare(expected,observed);compare(expected,rows(again,events));compare(observed,rows(repeat,events))
    for column in (2,3,5,6,7,8,9,10,11,12,31):
        changed=observed.copy();at=len(changed)//2;row=list(changed[at]);row[column]+=1;changed[at]=tuple(row)
        try:compare(expected,changed)
        except ValueError:pass
        else:raise ValueError('Negative timedbus mutation accepted')
    (build/'oracle.txt').write_bytes(oracle);(build/'forth.txt').write_bytes(actual)
    inputs=[ROOT/'tests/audio/reference/timed-bus.cpp',Path(__file__),ROOT/'vendor/ymfm/manifest.json',forth]+[ROOT/x for x in ('src/audio/opn-timed-bus.fs','src/audio/opn-io.fs','src/audio/opn-timer.fs','src/audio/opn-phase.fs','src/audio/fm-state.fs','src/audio/timer-time.fs','src/time.fs')]
    report={'reference_revision':SHA,'rows_exact':len(observed),'integers_exact':len(observed)*32,'both_repeated':True,'mode_scale_cases':768,'gpio_direction_cases':256,'negative_mutations_rejected':11,'canonical_sha256':digest(json.dumps(observed,separators=(',',':')).encode()),'input_sha256':digest(payload),'oracle_sha256':digest(oracle),'forth_sha256':digest(actual),'sigma_version':subprocess.check_output([sigma,'--version'],text=True).strip(),'sigma_sha256':digest(Path(sigma).read_bytes()),'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'command':command,'inputs_sha256':{str(f.relative_to(ROOT)):digest(f.read_bytes()) for f in inputs},'fm_front_is_raw_shadow':True,'csm_shadow_not_compared_to_native_operator_state':True,'gpio_callback_exception_policy_is_project_unit_test':True,'backend_pic_journal_checked':False,'hardware_checked':False}
    (build/'result.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'PASS {len(observed)} rows/{len(observed)*32} integers exact; both repeated; 11 negatives');print(report['canonical_sha256']);return 0
if __name__=='__main__':
    try:raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as e:print(f'Timedbus comparison failed: {e}',file=sys.stderr);raise SystemExit(1)
