#!/usr/bin/env python3
"""Compare standalone OPN timer state and IRQ edges with unchanged fixed ymfm."""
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
def digest(data): return hashlib.sha256(data).hexdigest()
def cases():
    commands=[];expected=[];now=0;sequence=0
    def cmd(time,op,a=0,b=0,ticks=0):
        commands.append((time,op,a,b,ticks));return len(commands)-1
    def want(row,column,value,why): expected.append((row,column,value,why))
    for scale in (2,3,6):
        for value in range(1024):
            ticks=sequence*16;sequence+=1
            cmd(now,'R');cmd(now,'S',scale)
            cmd(now,'W',36,value>>2,ticks);cmd(now,'W',37,(value&3)|((value>>2)&252),ticks)
            period=(1024-value)*12*scale
            n=cmd(now,'W',39,5,ticks);want(n,4,now+period,'A full value/scale first deadline')
            n=cmd(now+period-1,'A');want(n,1,0,'A before expiry')
            now+=period;n=cmd(now,'A');want(n,1,1,'A sticky status');want(n,2,1,'A IRQ');want(n,4,now+period,'A reload from due')
            n=cmd(now,'W',39,21,ticks);want(n,1,0,'A reset status');want(n,4,now+period,'A held load retains deadline')
            n=cmd(now,'W',39,0,ticks);want(n,4,-1,'A stop')
    for scale in (2,3,6):
        for value in range(256):
            for phase in range(16):
                ticks=sequence*16+phase;sequence+=1
                cmd(now,'R');cmd(now,'S',scale);cmd(now,'W',38,value,ticks)
                period=(16*(256-value)-phase)*12*scale;reload=16*(256-value)*12*scale
                n=cmd(now,'W',39,10,ticks);want(n,5,now+period,'B value/scale/phase first deadline')
                n=cmd(now+period-1,'A');want(n,1,0,'B before expiry')
                now+=period;n=cmd(now,'A');want(n,1,2,'B sticky status');want(n,2,1,'B IRQ');want(n,5,now+reload,'B reload omits initial phase')
                n=cmd(now,'W',39,42,ticks);want(n,1,0,'B reset status');want(n,5,now+reload,'B held load retains deadline')
                n=cmd(now,'W',39,0,ticks);want(n,5,-1,'B stop')
    for mode in range(256):
        ticks=sequence*16+15;sequence+=1
        cmd(now,'R');cmd(now,'S',6);cmd(now,'W',36,255,ticks);cmd(now,'W',37,3,ticks);cmd(now,'W',38,255,ticks)
        cmd(now,'W',39,mode,ticks);now+=72;n=cmd(now,'A')
        status=int(bool(mode&1 and mode&4))|int(bool(mode&2 and mode&8))*2
        want(n,1,status,'all mode byte enable/status combinations');want(n,2,int(bool(status)),'IRQ depends on sticky status')
        csm=int(bool(mode&1 and mode&192==128))
        for slot in range(4): want(n,22+slot,csm,'mode80 TimerA CSM independent of IRQ enable')
        n=cmd(now,'W',39,0,ticks);want(n,1,status,'disabling timer does not clear sticky flags');want(n,2,int(bool(status)),'disabling enable does not mask sticky IRQ')
    # Value and prescale writes exactly at/before deadlines, followed by warm reset.
    ticks=sequence*16;cmd(now,'R');cmd(now,'S',6)
    cmd(now,'W',36,255,ticks);cmd(now,'W',37,2,ticks);cmd(now,'W',39,133,ticks)
    start=now;cmd(start+20,'W',37,3,ticks);n=cmd(start+50,'S',2);want(n,4,start+144,'value and scale do not move live deadline')
    n=cmd(start+144,'A');want(n,4,start+168,'reload uses changed period')
    n=cmd(start+168,'S',3);want(n,4,start+192,'due-before-scale write uses old scale')
    n=cmd(start+192,'A');want(n,4,start+228,'next reload uses new scale')
    n=cmd(start+228,'W',39,16,ticks);want(n,1,0,'due-before-mode-reset clears just-set flag');want(n,4,-1,'same-clock mode cancels reload')
    n=cmd(start+230,'R');want(n,3,3,'warm preserves prescale');want(n,8,ticks,'warm preserves external FM ticks');want(n,1,0,'warm clears flags');want(n,4,-1,'warm cancels A');want(n,5,-1,'warm cancels B')
    # Many reloads during a single advance must stay anchored to each expiry.
    now=start+230;cmd(now,'W',36,255,ticks);cmd(now,'W',37,3,ticks);cmd(now,'W',39,133,ticks)
    n=cmd(now+1000,'A');want(n,4,now+1008,'multiple reloads are anchored to deadlines')
    return commands,expected

def program(commands,observer=False):
    text=f"INCLUDE {(ROOT/'src/audio/opn-timer.fs').as_posix()}\nALSO PC88-FM ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME ALSO PC88-OPN-TIMER DEFINITIONS DECIMAL\n"
    text+='CREATE TFM /FM ALLOT CREATE TCTX /OPT ALLOT TFM TCTX OPT-INIT\n'
    text+=': OPT-REF-DUMP ( -- ) TCTX OPT-NOW@ . TCTX OPT-STATUS@ . TCTX OPT-IRQ@ . TCTX OPT-SCALE@ . 0 TCTX OPT-DEADLINE@ . 1 TCTX OPT-DEADLINE@ . 0 TCTX OPT-DEADLINE@ 0>= 1 AND . 1 TCTX OPT-DEADLINE@ 0>= 1 AND . TCTX OPT-LAST-FM-TICKS@ . 40 36 DO I TFM FM-REG@ . LOOP TFM FM-MODIFIED + @ . 3 0 DO 4 0 DO J I TFM FM-CSM-LIVE@ . LOOP LOOP 3 0 DO 4 0 DO J I TFM FM-KEY@ 1 AND . LOOP LOOP TFM FM-EG-COUNTER + @ . TFM FM-PREPARE-COUNT + @ . TCTX OPT-LAST-FM-TICKS@ 255 AND . CR ;\n'
    if observer:
        text+=': OPT-REF-IRQ { line now timer -- } timer TCTX <> IF -9199 THROW THEN 69 EMIT SPACE now . line . CR ;\n'
        text+="' OPT-REF-IRQ TCTX OPT-IRQ-OBSERVER!\n"
    suffix='' if observer else ' OPT-REF-DUMP'
    for now,op,a,b,ticks in commands:
        if op=='W': text+=f'{b} {a} {now} {ticks} TCTX OPT-WRITE{suffix}\n'
        elif op=='A': text+=f'{now} TCTX OPT-ADVANCE{suffix}\n'
        elif op=='S': text+=f'{a} {now} TCTX OPT-SCALE!{suffix}\n'
        elif op=='R': text+=f'{now} TCTX OPT-WARM-RESET{suffix}\n'
    return text+'BYE\n'
def rows(data,count):
    result=[tuple(map(int,line.split())) for line in data.decode('ascii').splitlines()]
    if len(result)!=count or any(len(row)!=41 for row in result): raise ValueError('Invalid timer trace shape')
    return result
def compare(a,b):
    if a!=b:
        at=next((n for n,(x,y) in enumerate(zip(a,b)) if x!=y),min(len(a),len(b)))
        raise ValueError(f'Timer trace row{at} differs: {a[at:at+1]} vs {b[at:at+1]}')
def edge_rows(data):
    result=[]
    for line in data.decode('ascii').splitlines():
        fields=line.split()
        if len(fields)!=3 or fields[0]!='E': raise ValueError('Invalid IRQ trace line')
        now,value=map(int,fields[1:])
        if now<0 or value not in (0,1) or (result and now<result[-1][0]): raise ValueError('Invalid IRQ event')
        result.append((now,value))
    return result

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--sigma',required=True,help='Fixed Sigma executable');parser.add_argument('--zig',default='zig',help='Zig C++14 compiler')
    args=parser.parse_args();sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig: parser.error('Both executables must exist')
    build=ROOT/'.work/opn-timer';build.mkdir(parents=True,exist_ok=True);env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        path=build/folder;path.mkdir(exist_ok=True);env[key]=str(path)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('timer.exe' if os.name=='nt' else 'timer')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/timer.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    commands,checks=cases();payload=(str(len(commands))+'\n'+''.join(' '.join(map(str,row))+'\n' for row in commands)).encode('ascii')
    (build/'input.txt').write_bytes(payload);forth=build/'dump.fs';forth.write_text(program(commands),encoding='utf-8',newline='\n')
    oracle=subprocess.check_output([str(exe)],input=payload,cwd=ROOT,env=env,timeout=60)
    actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=90)
    repeated=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=90)
    expected,observed=rows(oracle,len(commands)),rows(actual,len(commands));compare(expected,observed);compare(observed,rows(repeated,len(commands)))
    for row,column,wanted,why in checks:
        if observed[row][column]!=wanted: raise ValueError(f'Independent condition {why}: row{row} got{observed[row][column]} wanted{wanted}')
    for column in (1,2,3,4,5,8,22):
        mutated=observed.copy();at=len(observed)//2;row=list(mutated[at]);row[column]+=1;mutated[at]=tuple(row)
        try: compare(expected,mutated)
        except ValueError: pass
        else: raise ValueError('Negative mutation accepted')
    if digest(json.dumps(observed,separators=(',',':')).encode())!='d95752eda8571c52de7636a8683294ff32c2bee05e1c55c0a3d6fdcc432dd4f0':
        raise ValueError('Original timer state prefix changed')
    irq_program=build/'irq.fs';irq_program.write_text(program(commands,True),encoding='utf-8',newline='\n')
    irq_oracle=subprocess.check_output([str(exe),'--edges'],input=payload,cwd=ROOT,env=env,timeout=60)
    irq_actual=subprocess.check_output([sigma,str(irq_program)],cwd=ROOT,env=env,timeout=90)
    irq_repeat=subprocess.check_output([sigma,str(irq_program)],cwd=ROOT,env=env,timeout=90)
    edge_expected,edges=edge_rows(irq_oracle),edge_rows(irq_actual)
    compare(edge_expected,edges);compare(edges,edge_rows(irq_repeat))
    if len(edges)!=30947 or any(value!=(1 if n%2==0 else 0) for n,(_,value) in enumerate(edges)):
        raise ValueError('IRQ edge-only/complete trace expectation differs')
    variants=[];at=len(edges)//2
    changed=edges.copy();when,value=changed[at];changed[at]=(when,1-value);variants.append(changed)
    changed=edges.copy();when,value=changed[at];changed[at]=(when+1,value);variants.append(changed)
    variants.append(edges[:at]+edges[at+1:]);variants.append(edges[:at]+[edges[at]]+edges[at:])
    for changed in variants:
        try: compare(edge_expected,changed)
        except ValueError: pass
        else: raise ValueError('IRQ negative mutation accepted')
    (build/'irq-oracle.txt').write_bytes(irq_oracle);(build/'irq-forth.txt').write_bytes(irq_actual)
    (build/'oracle.txt').write_bytes(oracle);(build/'forth.txt').write_bytes(actual)
    boundary=[(0,'R',0,0,0),(0,'S',6,0,0),(0,'W',36,255,15),(0,'W',37,3,15),(0,'W',38,255,15),(0,'W',39,143,15),
              (72,'W',39,48,15),(72,'S',3,0,0),(72,'W',39,143,31),(108,'R',0,0,0),(108,'S',2,0,0),
              (108,'W',36,255,47),(108,'W',37,3,47),(108,'W',39,133,47),(200,'S',6,0,0),(204,'W',39,16,47)]
    boundary_payload=(str(len(boundary))+'\n'+''.join(' '.join(map(str,row))+'\n' for row in boundary)).encode('ascii')
    (build/'boundary-input.txt').write_bytes(boundary_payload)
    boundary_results={}
    for with_observer in (False,True):
        kind='irq' if with_observer else 'state';file=build/f'boundary-{kind}.fs'
        file.write_text(program(boundary,with_observer),encoding='utf-8',newline='\n')
        reference=subprocess.check_output([str(exe)]+(['--edges'] if with_observer else []),input=boundary_payload,cwd=ROOT,env=env,timeout=30)
        actual_boundary=subprocess.check_output([sigma,str(file)],cwd=ROOT,env=env,timeout=30)
        repeated_boundary=subprocess.check_output([sigma,str(file)],cwd=ROOT,env=env,timeout=30)
        parse=edge_rows if with_observer else lambda data:rows(data,len(boundary))
        wanted,got=parse(reference),parse(actual_boundary);compare(wanted,got);compare(got,parse(repeated_boundary))
        if with_observer and got!=[(72,1),(72,0),(108,1),(108,0),(132,1),(204,0)]:
            raise ValueError('Single-call due/write/warm/scale IRQ boundary sequence differs')
        changed=got.copy();when,value=changed[0][:2];row=list(changed[0]);row[1]+=1;changed[0]=tuple(row)
        try: compare(wanted,changed)
        except ValueError: pass
        else: raise ValueError('Boundary negative mutation accepted')
        (build/f'boundary-{kind}-oracle.txt').write_bytes(reference);(build/f'boundary-{kind}-forth.txt').write_bytes(actual_boundary)
        boundary_results[kind]={'rows':len(got),'canonical_sha256':digest(json.dumps(got,separators=(',',':')).encode()),'oracle_sha256':digest(reference),'forth_sha256':digest(actual_boundary),'program_sha256':digest(file.read_bytes()),'repeated_exact':True,'negative_mutations_rejected':1}
    inputs=[ROOT/'vendor/ymfm/manifest.json',ROOT/'tests/audio/reference/timer.cpp',Path(__file__),ROOT/'src/audio/opn-timer.fs',ROOT/'src/audio/timer-time.fs',ROOT/'src/audio/fm-state.fs',ROOT/'src/time.fs',forth]
    report={'reference_revision':SHA,'rows_exact':len(observed),'integer_values_exact':len(observed)*41,'independent_conditions':len(checks),'repeated_exact':True,'negative_mutations_rejected':7,'canonical_sha256':digest(json.dumps(observed,separators=(',',':')).encode()),'input_sha256':digest(payload),'oracle_sha256':digest(oracle),'forth_sha256':digest(actual),'sigma_version':subprocess.check_output([sigma,'--version'],text=True).strip(),'sigma_sha256':digest(Path(sigma).read_bytes()),'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'command':command,'inputs_sha256':{str(p.relative_to(ROOT)):digest(p.read_bytes()) for p in inputs},'all_a_values_scales':3072,'all_b_values_scales_initial_phases':12288,'all_mode_bytes':256,'fm_ticks_explicitly_supplied':True,'native_fm_counter_is_injected_not_inferred_from_elapsed':True,'single_call_boundaries':{'input_sha256':digest(boundary_payload),**boundary_results},'irq_trace':{'events_exact':len(edges),'canonical_sha256':digest(json.dumps(edges,separators=(',',':')).encode()),'oracle_sha256':digest(irq_oracle),'forth_sha256':digest(irq_actual),'program_sha256':digest(irq_program.read_bytes()),'repeated_exact':True,'negative_mutations_rejected':4,'attach_emits':False,'commit_policy':'after event commit; native edge time/value exact, intermediate snapshot intentionally differs'},'external_irq_observer_checked':True,'cpu_scheduler_bus_checked':False,'hardware_checked':False}
    (build/'result.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'PASS {len(observed)} rows / {len(observed)*41} exact integers; {len(checks)} independent conditions; repeat; 7 negatives')
    print(report['canonical_sha256']);print(f'PASS {len(edges)} IRQ edges exact; repeat; 4 IRQ negatives');print(report['irq_trace']['canonical_sha256']);print('PASS single-call due/write/reset/scale boundaries: 16 state rows / 6 IRQ edges exact, 2 negatives');return 0
if __name__=='__main__':
    try: raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as error:
        print(f'OPN timer comparison failed: {error}',file=sys.stderr);raise SystemExit(1)
