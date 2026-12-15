#!/usr/bin/env python3
"""Exhaust selected CH3 mode/KEY/timer/IRQ/order factors using the fixed CSM oracle."""
import argparse
import importlib.util
import itertools
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
ROOT=Path(__file__).resolve().parents[1]
sys.dont_write_bytecode=True
spec=importlib.util.spec_from_file_location('csm_check',ROOT/'scripts/check-fm-csm.py')
CSM=importlib.util.module_from_spec(spec);spec.loader.exec_module(CSM)
MODES=(0,64,128,192)
STEPS=(4936,6472,8168,3032)

def setup(mode,mask,irq,algorithm=7):
    ev=[(0,2,0,0)]
    for slot,off in enumerate((0,8,4,12)):
        for reg,value in ((48,1),(64,0),(80,31),(96,0),(112,0),(128,15)):
            ev.append((0,0,reg+off+2,value))
    for low,packed in ((169,8809),(170,9001),(168,9213),(162,8571)):
        ev.extend(((0,0,low|4,packed>>8),(0,0,low,packed&255)))
    ev.extend(((0,0,178,algorithm),(0,0,40,(mask<<4)|2),(0,0,39,mode|irq)))
    return ev

def matrix_cases():
    return list(itertools.product(MODES,MODES,range(16),(0,4,8,12),range(2),range(2)))

def short_chunk(cases):
    ev=[]
    for n,(before,after,mask,irq,timer,order) in enumerate(cases):
        base=n*288
        part=setup(before,mask^15,irq,mask&7)
        transition=[(72,1,timer,0),(72,0,40,(mask<<4)|2),(72,0,39,after|irq)]
        if order: transition.reverse()
        part.extend(transition)
        part.extend(((144,0,184,99),(216,2,0,0)))
        ev.extend((t+base,kind,a,b) for t,kind,a,b in part)
    return len(cases)*288,ev

def short_assertions(rows,cases):
    for n,(before,after,mask,irq,timer,order) in enumerate(cases):
        base=n*4
        trigger=timer==0 and (after if order else before)==128
        oldmask=mask^15
        for slot in range(4):
            oldkey=(oldmask>>slot)&1;newkey=(mask>>slot)&1
            key=int(trigger) or newkey
            op=67+slot*6
            r0,r1,r2,r3=rows[base:base+4]
            if (r0[op+2],r1[op+2],r2[op+2],r3[op+2])!=(oldkey,key,newkey,0):
                raise ValueError(f'Matrix KEY boundary differs: {cases[n]} slot{slot}')
            if r1[11+slot]!=int(trigger) or r1[op+4]!=0:
                raise ValueError('Matrix pending/consumed CSM source differs')
            step0=STEPS[slot] if before else STEPS[3]
            step1=STEPS[slot] if after else STEPS[3]
            phase1=step1 if key and not oldkey else step0+step1
            if (r0[op+5],r1[op+5],r2[op+5],r3[op+5])!=(step0,phase1,phase1+step1,0):
                raise ValueError(f'Matrix independent phase/key-reset formula differs: {cases[n]} slot{slot}')
            if r1[op+3]!=newkey or r2[op+3]!=newkey:
                raise ValueError('CSM overwrote normal KEY source')
        if rows[base+1][2]!=7 or rows[base+2][2]!=7:
            raise ValueError('Mode/KEY/ignored write must dirty all channels')

def long_case(kind):
    ev=setup(128,0,0,7)
    ev.append((2*72,1,0,0))
    if kind=='timer-a-at-cadence': ev.append((4099*72,1,0,0))
    elif kind=='timer-b-at-cadence': ev.append((4099*72,1,1,0))
    elif kind=='dirty-before-cadence':
        ev.extend(((4098*72,0,184,99),(4099*72,1,0,0),(8196*72,1,1,0)))
    else: raise ValueError('Unknown long case')
    return 8500*72,ev

def long_assertions(rows,kind):
    keys=lambda t:[rows[t][69+6*s] for s in range(4)]
    if keys(4097)!=[1]*4: raise ValueError('CSM unexpectedly released early')
    if kind=='timer-a-at-cadence':
        if rows[4099][1]!=4096 or rows[4099][2]!=4 or keys(4099)!=[1]*4 or keys(8196)!=[0]*4:
            raise ValueError('TimerA must short circuit periodic release and restart cadence')
    elif kind=='timer-b-at-cadence':
        if rows[4099][1]!=4096 or rows[4099][2]!=0 or keys(4099)!=[0]*4:
            raise ValueError('TimerB must allow periodic CSM release')
    else:
        if rows[4098][1]!=4095 or rows[4098][2]!=7 or keys(4098)!=[0]*4 or keys(4099)!=[1]*4 or keys(8196)!=[0]*4:
            raise ValueError('Dirty write before cadence/rekey/boundary TimerB differs')

def latch_case():
    ev=setup(0,15,0,7)
    for n,(before,after) in enumerate(itertools.product(MODES,MODES)):
        t=n*32+1
        # All 16 mode edges, all four IRQ enables and all four timer-status reset bit combinations.
        flags=(n%4)*4|((n//4)%4)*16
        ev.extend(((t*72,0,39,before|flags),((t+1)*72,1,n%2,0),((t+1)*72,0,39,after|flags)))
        # Normal high latch shared across channels; special high latch shared across slots.
        ev.extend((((t+2)*72,0,164,17+n),((t+3)*72,0,162,65+n),((t+4)*72,0,173,32+n),((t+5)*72,0,170,34+n)))
        # Invalid high channel may dirty but must not alter either group latch.
        ev.extend((((t+6)*72,0,167,63),((t+7)*72,0,169,35+n),((t+8)*72,0,160,66+n)))
        ev.extend((((t+9)*72,0,40,((n&15)<<4)|2),((t+10)*72,1,0,0)))
    return 512*72,ev

def run_case(name,duration,events,assertion,build,exe,sigma,env):
    if duration%72 or any(events[n][0]>events[n+1][0] for n in range(len(events)-1)):
        raise ValueError('Invalid generated event times')
    data=(f'{duration} {len(events)}\n'+''.join(' '.join(map(str,r))+'\n' for r in events)).encode('ascii')
    (build/f'{name}-input.txt').write_bytes(data)
    result={'name':name,'ticks':duration//72,'input_sha256':CSM.digest(data)}
    CSM.DURATION=duration
    for native in (False,True):
        kind='native' if native else 'state'
        path=build/f'{name}-{kind}.fs';path.write_text(CSM.program(events,native),encoding='utf-8',newline='\n')
        oracle=subprocess.check_output([str(exe)]+(['--native'] if native else []),input=data,cwd=ROOT,env=env,timeout=30)
        actual=subprocess.check_output([sigma,str(path)],cwd=ROOT,env=env,timeout=30)
        repeated=subprocess.check_output([sigma,str(path)],cwd=ROOT,env=env,timeout=30)
        count,width,step=(duration//4,2,4) if native else (duration//72,100,72)
        expected,observed=CSM.rows(oracle,count,width,step),CSM.rows(actual,count,width,step)
        CSM.compare(expected,observed);CSM.compare(observed,CSM.rows(repeated,count,width,step))
        model_negatives=0
        if native and name in ('timer-a-at-cadence','timer-b-at-cadence','dirty-before-cadence'):
            if any(r[1] for r in observed[:36]) or not any(r[1] for r in observed[36:4098*18]):
                raise ValueError('Long CSM case initial silence/active nonzero requirement differs')
        if native and name=='shared-high-latches' and not any(r[1] for r in observed):
            raise ValueError('Shared-latch native comparison is entirely silent')
        if not native and assertion:
            assertion(observed)
            if name.startswith('matrix-'):
                for tick,column in ((1,69),(2,72)):
                    changed=list(observed);row=list(changed[tick]);row[column]+=1;changed[tick]=tuple(row)
                    try: assertion(changed)
                    except ValueError: model_negatives+=1
                    else: raise ValueError('Independent KEY/phase predicate accepted mutation')
        # Exercise equality enforcement at an interior key/phase value or a DAC sample.
        mutated=list(observed);at=count//2;row=list(mutated[at]);row[1 if native else 69]+=1;mutated[at]=tuple(row)
        try: CSM.compare(expected,mutated)
        except ValueError: pass
        else: raise ValueError('Mutation was not rejected')
        (build/f'{name}-{kind}-oracle.txt').write_bytes(oracle);(build/f'{name}-{kind}-forth.txt').write_bytes(actual)
        result[kind]={'rows':count,'integer_values_exact':count*width,'canonical_sha256':CSM.digest(json.dumps(observed,separators=(',',':')).encode()),'oracle_sha256':CSM.digest(oracle),'forth_sha256':CSM.digest(actual),'program_sha256':CSM.digest(path.read_bytes()),'repeated_exact':True,'negative_mutations_rejected':1+model_negatives}
    return result

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma',required=True,help='Fixed Sigma executable')
    parser.add_argument('--zig',default='zig',help='Zig C++14 compiler')
    parser.add_argument('--matrix-chunks',type=int,default=256,help='First 1..256 chunks for timing; only 256 is complete')
    args=parser.parse_args()
    if not 1<=args.matrix_chunks<=256: parser.error('--matrix-chunks must be1..256')
    sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig: parser.error('Both executables must exist')
    build=ROOT/'.work/fm-ch3-modes';build.mkdir(parents=True,exist_ok=True);env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        path=build/folder;path.mkdir(exist_ok=True);env[key]=str(path)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('csm.exe' if os.name=='nt' else 'csm')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/csm.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    combinations=matrix_cases();results=[];start=time.monotonic()
    for chunk in range(args.matrix_chunks):
        cases=combinations[chunk*16:(chunk+1)*16];duration,events=short_chunk(cases)
        results.append(run_case(f'matrix-{chunk:03}',duration,events,lambda r:short_assertions(r,cases),build,exe,sigma,env))
        if chunk%16==0 or chunk==args.matrix_chunks-1:
            print(f'PASS {chunk+1}/{args.matrix_chunks} chunks, {(chunk+1)*16} matrix scenarios, elapsed {time.monotonic()-start:.1f}s',flush=True)
    if args.matrix_chunks==256:
        for name in ('timer-a-at-cadence','timer-b-at-cadence','dirty-before-cadence'):
            duration,events=long_case(name)
            results.append(run_case(name,duration,events,lambda r:long_assertions(r,name),build,exe,sigma,env))
        duration,events=latch_case();results.append(run_case('shared-high-latches',duration,events,None,build,exe,sigma,env))
    # Record old canonical reference prefixes; regenerate them separately with their own checkers.
    prefixes={}
    for filename,key in (('fm-csm','profiles'),('fm-channel','canonical_results_sha256'),('fm-prepare','canonical_sha256'),('fm-envelope','canonical_results_sha256')):
        path=ROOT/'.work'/filename/'result.json'
        if not path.exists(): raise ValueError(f'Missing previous baseline {path}')
        old=json.loads(path.read_text(encoding='utf-8'))
        if old.get('reference_revision')!=CSM.SHA: raise ValueError('Old baseline has wrong reference revision')
        if filename=='fm-csm':
            canonical=CSM.digest(json.dumps([[p['state']['canonical_sha256'],p['native']['canonical_sha256']] for p in old['profiles']],separators=(',',':')).encode())
            wanted='354aa6df8b365306899f685f1b7b2aa65955c62ea6c9d8a3471597345541158a'
        else:
            canonical=old.get(key)
            wanted={'fm-channel':'0809612f05df28cc8480778a59d87938885c905c2ea825b212d1be31f2ba1c58','fm-prepare':'9c978510d3b56628a7a4f2eb26d36723eec324748a5eac459347a4df1f8c935c','fm-envelope':'213438a8012eda53e8ae38b9f457c5746300c974f2971372f2685e7b97413cab'}[filename]
        if canonical!=wanted: raise ValueError(f'Previous canonical reference changed: {filename}')
        for relative,expected_hash in old.get('inputs_sha256',{}).items():
            source=ROOT/relative
            if CSM.digest(source.read_bytes())!=expected_hash: raise ValueError(f'Previous baseline is stale: {source}')
        prefixes[filename]={'metadata_sha256':CSM.digest(path.read_bytes()),'canonical_value':canonical,'source_hashes_current':True}
    inputs=[ROOT/'vendor/ymfm/manifest.json',ROOT/'tests/audio/reference/csm.cpp',ROOT/'scripts/check-fm-csm.py',Path(__file__)]+[ROOT/'src/audio'/p for p in ('fm-state.fs','fm-envelope.fs','fm-channel.fs','fm-operator.fs','fm-phase.fs','fm-tables.fs')]
    report={'reference_revision':CSM.SHA,'complete':args.matrix_chunks==256,'matrix_scenarios':args.matrix_chunks*16,'factor_coverage':{'before_modes':MODES,'after_modes':MODES,'new_normal_masks':list(range(16)),'irq_enable_bits':[0,4,8,12],'timers':[0,1],'orders':['expiry-key-mode','mode-key-expiry']},'results':results,'state_integer_values_exact':sum(r['state']['integer_values_exact'] for r in results),'native_frames_exact':sum(r['native']['rows'] for r in results),'negative_mutations_rejected':sum(r['state']['negative_mutations_rejected']+r['native']['negative_mutations_rejected'] for r in results),'canonical_profiles_sha256':CSM.digest(json.dumps([[r['state']['canonical_sha256'],r['native']['canonical_sha256']] for r in results],separators=(',',':')).encode()),'old_reference_metadata':prefixes,'sigma_version':subprocess.check_output([sigma,'--version'],text=True).strip(),'sigma_sha256':CSM.digest(Path(sigma).read_bytes()),'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'command':command,'inputs_sha256':{str(p.relative_to(ROOT)):CSM.digest(p.read_bytes()) for p in inputs},'elapsed_seconds':time.monotonic()-start,'actual_timer_deadline_checked':False,'hardware_checked':False}
    (build/'result.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f"PASS complete={report['complete']} state={report['state_integer_values_exact']} native={report['native_frames_exact']} negative={report['negative_mutations_rejected']}")
    print(report['canonical_profiles_sha256'])
    return 0
if __name__=='__main__':
    try: raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as error:
        print(f'CH3 modes comparison failed: {error}',file=sys.stderr);raise SystemExit(1)
