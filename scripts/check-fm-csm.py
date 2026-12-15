#!/usr/bin/env python3
"""Compare CSM notification, prepare state and real ym2203 waves with fixed ymfm."""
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
DURATION=5000*72

def digest(data): return hashlib.sha256(data).hexdigest()
def case_events(profile):
    events=[]
    def w(t,reg,value): events.append((t*72,0,reg,value))
    def expire(t,timer=0): events.append((t*72,1,timer,0))
    for slot,off in enumerate((0,8,4,12)):
        for base,value in ((0x30,slot+1),(0x40,slot*8),(0x50,31),(0x60,0),(0x70,0),(0x80,15)):
            w(0,base+off+2,value)
    for low,packed in ((0xa9,8809),(0xaa,9001),(0xa8,9213),(0xa2,8571)):
        w(0,low|4,packed>>8);w(0,low,packed&255)
    mask=(0,2,15)[profile%3]
    w(0,0xb2,profile|(profile<<3));w(0,0x28,(mask<<4)|2)
    w(0,0x27,128|(4 if profile%2 else 0))
    expire(10)
    expire(4200);expire(4201)
    w(4250,0x28,((mask^10)<<4)|2)
    expire(4300,1)
    expire(4400);w(4400,0x27,0);w(4401,0x27,0)
    w(4500,0x27,192);expire(4500)
    w(4600,0x27,128|(0 if profile%2 else 4));expire(4601)
    w(4700,0xb8,99)
    events.append((4800*72,2,0,0))
    return events

def program(events,native=False):
    text=f"INCLUDE {(ROOT/'src/audio/fm-channel.fs').as_posix()}\n"
    text+='ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL\n'
    text+='CREATE CCTX /FM ALLOT CREATE CSAVED /FM ALLOT CCTX FM-RESET VARIABLE CNEXT VARIABLE CHELD CREATE CEVENTS\n'
    for row in events: text+=' '.join(f'{n} ,' for n in row)+'\n'
    text+=f''': APPLY {{ time | entry -- }} BEGIN CNEXT @ {len(events)} < WHILE CNEXT @ 4 * CELLS CEVENTS + TO entry
 entry @ time > IF EXIT THEN entry @ time < IF -8911 THROW THEN
 entry CELL+ @ CASE
 0 OF entry 3 CELLS + @ entry 2 CELLS + @ CCTX FM-WRITE ENDOF
 1 OF entry 2 CELLS + @ CCTX FM-CSM-TIMER-EXPIRED ENDOF
 2 OF CCTX FM-WARM-RESET ENDOF ENDCASE 1 CNEXT +! REPEAT ;
: TAKE ( -- ) CCTX CSAVED /FM MOVE 0 CHELD !
 3 0 DO I CCTX FM-CHANNEL-SAMPLE CHELD +! LOOP
 CCTX /FM CSAVED /FM COMPARE IF -8910 THROW THEN
 CCTX FM-CHANNEL-CAPTURE-ALL ;
'''
    if native:
        text+=f''': RUN ( -- ) {DURATION} 0 DO I APPLY I 72 MOD 0= IF CCTX FM-CHANNEL-CLOCK TAKE THEN
 I . CHELD @ FM-DAC-ROUNDTRIP . CR 4 +LOOP ;
'''
    else:
        text+=f''': RUN ( -- ) {DURATION} 0 DO I APPLY I . CCTX FM-PREPARE-COUNT + @ . CCTX FM-MODIFIED + @ .
 3 0 DO 4 0 DO J I CCTX FM-CSM-LIVE@ . LOOP LOOP
 CCTX FM-CHANNEL-CLOCK TAKE
 CCTX FM-EG-COUNTER@ . CCTX FM-PREPARE-COUNT + @ . CCTX FM-MODIFIED + @ . CHELD @ .
 3 0 DO 4 0 DO J I CCTX FM-EG-ATTEN@ . J I CCTX FM-EG-STAGE@ .
 J I CCTX FM-EG-KEY@ . J I CCTX FM-KEY@ 1 AND . J I CCTX FM-CSM-LIVE@ . J I CCTX FM-PHASE@ . LOOP LOOP
 3 0 DO I CCTX FM-CHANNEL-FB-OLDER@ . I CCTX FM-CHANNEL-FB-NEWER@ . I CCTX FM-CHANNEL-FB-IN@ . LOOP CR
 72 +LOOP ;
'''
    return text+'RUN BYE\n'

def rows(data,count,width,step):
    result=[tuple(map(int,line.split())) for line in data.decode('ascii').splitlines()]
    if len(result)!=count or any(len(r)!=width or r[0]!=n*step for n,r in enumerate(result)):
        raise ValueError('Invalid trace shape/order')
    return result

def compare(expected,actual):
    if expected!=actual:
        n=next((i for i,(a,b) in enumerate(zip(expected,actual)) if a!=b),min(len(expected),len(actual)))
        raise ValueError(f'CSM trace differs at row {n}: {expected[n:n+1]} vs {actual[n:n+1]}')

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma',required=True,help='Fixed Sigma executable')
    parser.add_argument('--zig',default='zig',help='Zig C++14 compiler')
    args=parser.parse_args();sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig: parser.error('Both executables must exist')
    build=ROOT/'.work/fm-csm';build.mkdir(parents=True,exist_ok=True);env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        directory=build/folder;directory.mkdir(exist_ok=True);env[key]=str(directory)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('csm.exe' if os.name=='nt' else 'csm')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/csm.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    reports=[]
    for profile in range(8):
        events=case_events(profile)
        data=(f'{DURATION} {len(events)}\n'+''.join(' '.join(map(str,row))+'\n' for row in events)).encode('ascii')
        (build/f'profile-{profile}-input.txt').write_bytes(data)
        results={}
        for native in (False,True):
            kind='native' if native else 'state';forth=build/f'profile-{profile}-{kind}.fs'
            forth.write_text(program(events,native),encoding='utf-8',newline='\n')
            oracle=subprocess.check_output([str(exe)]+(['--native'] if native else []),input=data,cwd=ROOT,env=env,timeout=30)
            actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=30)
            repeated=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=30)
            count,width,step=(DURATION//4,2,4) if native else (DURATION//72,100,72)
            expected,observed=rows(oracle,count,width,step),rows(actual,count,width,step)
            compare(expected,observed);compare(observed,rows(repeated,count,width,step))
            if native:
                if not any(row[1] for row in observed[180:73800]): raise ValueError('CSM interval is silent')
                if profile%3==0 and any(row[1] for row in observed[:180]): raise ValueError('Unkeyed initial interval must be silent')
                if any(row[1] for row in observed[4800*18:]): raise ValueError('Warm reset tail must be silent')
                mutations=[]
                changed=observed.copy();row=list(changed[181]);row[1]+=1;changed[181]=tuple(row);mutations.append(changed)
                mutations.append([(r[0],observed[(n+1)%len(observed)][1]) for n,r in enumerate(observed)])
            else:
                mask=(0,2,15)[profile%3]
                keys=lambda tick: [observed[tick][69+6*slot] for slot in range(4)]
                live=lambda tick: list(observed[tick][11:15])
                if live(10)!=[1]*4 or keys(10)!=[1]*4: raise ValueError('Timer A did not set all four CSM keys')
                if any(observed[10][71+6*slot] for slot in range(4)): raise ValueError('prepare must consume CSM live')
                if keys(4106)!=[1]*4 or keys(4107)!=[(mask>>slot)&1 for slot in range(4)]: raise ValueError('CSM key-off cadence is not 4097 clean ticks')
                if live(4400)!=[1]*4 or keys(4400)!=[1]*4: raise ValueError('Mode exit discarded pending CSM notification')
                if keys(4401)!=[((mask^10)>>slot)&1 for slot in range(4)]: raise ValueError('Normal/CSM union release is incorrect')
                if live(4500)!=[0]*4: raise ValueError('C0 must not trigger CSM')
                if live(4601)!=[1]*4: raise ValueError('CSM depends on IRQ enable')
                if observed[4300][2]!=0 or live(4300)!=[0]*4: raise ValueError('Timer B unexpectedly dirtied or keyed FM')
                mutations=[]
                # CSM consumed at prepare, delayed key-off and mode-exit pending-live evidence.
                for tick,column in ((10,13),(4107,69),(4400,11),(4300,2)):
                    changed=observed.copy();row=list(changed[tick]);row[column]+=1;changed[tick]=tuple(row);mutations.append(changed)
            for changed in mutations:
                try: compare(expected,changed)
                except ValueError: pass
                else: raise ValueError('Negative mutation accepted')
            (build/f'profile-{profile}-{kind}-oracle.txt').write_bytes(oracle)
            (build/f'profile-{profile}-{kind}-forth.txt').write_bytes(actual)
            results[kind]={'rows':count,'integer_values_exact':count*width,'canonical_sha256':digest(json.dumps(observed,separators=(',',':')).encode()),'oracle_sha256':digest(oracle),'forth_sha256':digest(actual),'program_sha256':digest(forth.read_bytes()),'repeated_exact':True,'negative_mutations_rejected':len(mutations)}
        reports.append({'algorithm':profile,'feedback':profile,'initial_normal_mask':(0,2,15)[profile%3],'initial_timer_a_irq_enable':bool(profile%2),'input_sha256':digest(data),**results})
        print(f'PASS profile{profile}: state5000tick/500000 integers, native90000frames exact; repeat; 6 negatives',flush=True)
    inputs=[ROOT/'vendor/ymfm/manifest.json',ROOT/'tests/audio/reference/csm.cpp',Path(__file__)]+[ROOT/'src/audio'/p for p in ('fm-state.fs','fm-envelope.fs','fm-channel.fs','fm-operator.fs','fm-phase.fs','fm-tables.fs')]
    report={'reference_revision':SHA,'profiles':reports,'state_integer_values_exact':4000000,'native_frames_exact':720000,'negative_mutations_rejected':48,'sigma_version':subprocess.check_output([sigma,'--version'],text=True).strip(),'sigma_sha256':digest(Path(sigma).read_bytes()),'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'command':command,'inputs_sha256':{str(p.relative_to(ROOT)):digest(p.read_bytes()) for p in inputs},'timer_expiry_is_explicit_injection':True,'timer_deadline_generation_checked':False,'hardware_checked':False}
    (build/'result.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8',newline='\n')
    print('PASS 4000000 state integers / 720000 native frames exact; 48 negatives; all repeated')
    return 0
if __name__=='__main__':
    try: raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as error:
        print(f'CSM verification failed: {error}',file=sys.stderr);raise SystemExit(1)
