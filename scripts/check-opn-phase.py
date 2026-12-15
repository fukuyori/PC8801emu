#!/usr/bin/env python3
"""Compare MAX OPN phase against actual ym2203.generate; label injected/huge tests."""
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
W=1<<32
MAX=(1<<63)-1

def digest(data): return hashlib.sha256(data).hexdigest()
def load_suite():
    path=ROOT/'tests/audio/opn-phase-cases.json';suite=json.loads(path.read_text(encoding='utf-8'))
    if suite.get('schema')!=1 or suite.get('reference_revision')!=SHA or suite.get('clock_hz')!=3993600 or suite.get('fidelity')!='MAX' or suite.get('output_grid_clocks')!=4:
        raise ValueError('Invalid fixed phase suite header')
    n=suite['natural'];inj=suite['injected'];h=suite['huge_arithmetic']
    if n['scales']!=[2,3,6] or n['phase_samples']!=list(range(18)) or n['subclocks']!=list(range(4)) or n['case_spacing_clocks']!=720:
        raise ValueError('Natural coverage is incomplete')
    if inj['whole_index_laps']!=[0,500000000] or inj['scales']!=[2,3,6] or inj['after_scale_cycle']!=[2,3,6] or inj['index_positions']!=list(range(36))+list(range(W-36,W)):
        raise ValueError('Injected coverage is incomplete')
    if (h.get('target_clock'),h.get('chunks'),h.get('scales'))!=(MAX-3,997,[2,3,6]):
        raise ValueError('Huge arithmetic fixture changed')
    return path,suite

def commands(suite):
    out=[];marks={}
    def add(at,op,a=0,b=0,c=0):out.append((at,op,a,b,c));return len(out)-1
    # No injected state in this prefix: exact event-before-generate epoch0.
    add(0,'A');add(0,'B',255);add(1,'A');add(1,'B',255);add(4,'A')
    marks['before72']=add(72,'A');marks['b72']=add(72,'B',255);marks['sample72']=add(72,'D')
    add(73,'A');add(73,'B',255)
    add(80,'W',47);marks['2e_noop']=add(80,'W',46);add(80,'W',45);marks['2e_select3']=add(80,'W',46)
    seq=0;n=suite['natural']
    for before in n['scales']:
        for after in n['scales']:
            for phase in n['phase_samples']:
                for offset in n['subclocks']:
                    base=720+seq*n['case_spacing_clocks'];seq+=1;t=base+phase*4+offset
                    add(base,'S',before);add(t,'A');add(t,'B',255-phase%16);add(t,'S',after)
                    add(t,'R');add(t,'B',255);add(t+1,'A');add(base+200,'A');add(base+200,'B',255)
    natural_end=len(out);inj=suite['injected']
    for laps in inj['whole_index_laps']:
        for scale_index,scale in enumerate(inj['scales']):
            repeat=3*scale
            for index in inj['index_positions']:
                sample_number=laps*W+index;at=sample_number*4
                ticks=laps*((W+repeat-1)//repeat)+(index+repeat-1)//repeat
                add(at,'I',index,ticks,scale)
                add(at,'B',255);add(at,'D');add(at+1,'A')
                add(at+3,'S',inj['after_scale_cycle'][(scale_index+1)%3]);add(at+3,'W',46)
                add(at+5,'R');add(at+259,'A');add(at+259,'B',255)
    return out,marks,natural_end

def program(cmds):
    text=f"INCLUDE {(ROOT/'src/audio/opn-phase.fs').as_posix()}\nINCLUDE {(ROOT/'src/audio/opn-io.fs').as_posix()}\nINCLUDE {(ROOT/'src/audio/timer-time.fs').as_posix()}\n"
    text+='ALSO PC88-FM ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-PHASE ALSO PC88-OPN-TIMER-TIME DEFINITIONS DECIMAL\n'
    text+='CREATE PC-P /OPH ALLOT CREATE PC-SAVED /OPH ALLOT CREATE PC-FM /FM ALLOT CREATE PC-O /OPN ALLOT VARIABLE PC-SEQ VARIABLE PC-B-DURATION VARIABLE PC-DUE\nPC-P OPH-INIT PC-FM FM-RESET PC-FM PC-O OPN-INIT\n'
    text+=': PC-ROW ( -- ) PC-P PC-SAVED /OPH MOVE PC-SEQ @ . PC-P OPH-NOW@ . PC-P OPH-NEXT-SAMPLE@ . PC-P OPH-INDEX@ . PC-P OPH-TICKS@ . PC-P OPH-TICKS@ 255 AND . PC-P OPH-TICKS@ 15 AND . PC-P OPH-SCALE@ . PC-O OPN-ADDRESS@ . PC-B-DURATION @ . PC-P OPH-NEXT-NATIVE@ . PC-DUE @ . CR PC-P /OPH PC-SAVED /OPH COMPARE IF -9196 THROW THEN 1 PC-SEQ +! ;\n'
    text+=': PC-SELECT { scale at -- } at PC-P OPH-BEFORE 45 at PC-O OPN-ADDRESS! scale 3 = IF 46 at PC-O OPN-ADDRESS! THEN scale 2 = IF 47 at PC-O OPN-ADDRESS! THEN PC-O OPN-PRESCALE@ at PC-P OPH-SCALE! ;\n'
    text+=': PC-ADDRESS { value at -- } at PC-P OPH-BEFORE value at PC-O OPN-ADDRESS! PC-O OPN-PRESCALE@ at PC-P OPH-SCALE! ;\n'
    text+=': PC-RESET { at -- } at PC-P OPH-WARM-RESET PC-O OPN-WARM-RESET ;\n'
    text+=': PC-B-PROBE { value at -- } at PC-P OPH-BEFORE value PC-P OPH-SCALE@ PC-P OPH-TICKS@ TRUE OT-B-CLOCKS PC-B-DURATION ! 38 at PC-O OPN-ADDRESS! value at PC-O OPN-DATA! 39 at PC-O OPN-ADDRESS! 2 at PC-O OPN-DATA! 0 at PC-O OPN-DATA! ;\n'
    text+=': PC-INJECT { at index ticks scale -- } PC-P OPH-INIT PC-FM FM-RESET PC-FM PC-O OPN-INIT at PC-P OPH>NOW + ! at PC-P OPH>NEXT-GRID + ! index PC-P OPH>INDEX + ! ticks PC-P OPH>TICKS + ! scale PC-P OPH>SCALE + ! scale PC-O OPN>PRESCALE + ! at PC-O OPN>NOW + ! 0 PC-B-DURATION ! ;\n'
    for at,op,a,b,c in cmds:
        text+='-1 PC-DUE ! '
        if op=='A':text+=f'{at} PC-P OPH-BEFORE'
        elif op=='D':text+=f'{at} PC-P OPH-SAMPLE 1 AND PC-DUE !'
        elif op=='W':text+=f'{a} {at} PC-ADDRESS'
        elif op=='S':text+=f'{a} {at} PC-SELECT'
        elif op=='R':text+=f'{at} PC-RESET'
        elif op=='B':text+=f'{a} {at} PC-B-PROBE'
        elif op=='I':text+=f'{at} {a} {b} {c} PC-INJECT'
        else:raise ValueError('Invalid generated operation')
        text+=' PC-ROW\n'
    return text+'BYE\n'

def parse(data,cmds):
    rows=[tuple(map(int,line.split())) for line in data.decode('ascii').splitlines()]
    if len(rows)!=len(cmds) or any(len(r)!=12 or r[0]!=n or r[1]!=cmds[n][0] for n,r in enumerate(rows)):
        raise ValueError('Invalid native phase trace shape/order')
    return rows

def compare(expected,actual):
    if expected!=actual:
        n=next((i for i,(a,b) in enumerate(zip(expected,actual)) if a!=b),min(len(expected),len(actual)))
        raise ValueError(f'Phase trace row{n} differs: {expected[n:n+1]} vs {actual[n:n+1]}')

def huge_program(suite):
    h=suite['huge_arithmetic'];target,chunks=h['target_clock'],h['chunks']
    text=f"INCLUDE {(ROOT/'src/audio/opn-phase.fs').as_posix()}\nALSO PC88-TIME ALSO PC88-OPN-PHASE DEFINITIONS DECIMAL\nCREATE HA /OPH ALLOT CREATE HB /OPH ALLOT\n"
    text+=f': PC-HUGE {{ scale -- }} HA OPH-INIT HB OPH-INIT scale 0 HA OPH-SCALE! scale 0 HB OPH-SCALE! {target} HA OPH-BEFORE {chunks} 1 DO {target//chunks} I * HB OPH-BEFORE LOOP {target} HB OPH-BEFORE HA CELL+ 5 CELLS HB CELL+ 5 CELLS COMPARE IF -9197 THROW THEN scale . {target} . HA OPH-TICKS@ . HA OPH-NEXT-SAMPLE@ . HA OPH-INDEX@ . HB OPH-TICKS@ . HB OPH-NEXT-SAMPLE@ . HB OPH-INDEX@ . CR ;\n'
    return text+'2 PC-HUGE 3 PC-HUGE 6 PC-HUGE BYE\n'

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--sigma',required=True,help='Fixed Sigma executable');parser.add_argument('--zig',default='zig',help='Zig C++14 compiler')
    args=parser.parse_args();sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig:parser.error('Both executables must exist')
    suite_path,suite=load_suite();cmds,marks,natural_end=commands(suite)
    build=ROOT/'.work/opn-phase';build.mkdir(parents=True,exist_ok=True);env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        path=build/folder;path.mkdir(exist_ok=True);env[key]=str(path)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('phase-clock.exe' if os.name=='nt' else 'phase-clock')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/phase-clock.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    layout_check=subprocess.check_output([str(exe),'--self-test-layout'],cwd=ROOT,env=env,text=True).strip()
    if layout_check!='PASS 3 save-layout negatives':raise ValueError('Save layout negative self-test did not run')
    payload=(str(len(cmds))+'\n'+''.join(' '.join(map(str,row))+'\n' for row in cmds)).encode('ascii');(build/'input.txt').write_bytes(payload)
    forth=build/'dump.fs';forth.write_text(program(cmds),encoding='utf-8',newline='\n')
    oracle=subprocess.check_output([str(exe)],input=payload,cwd=ROOT,env=env,timeout=90)
    repeated_oracle=subprocess.check_output([str(exe)],input=payload,cwd=ROOT,env=env,timeout=90)
    actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=45)
    repeated=subprocess.check_output([sigma,str(forth)],cwd=ROOT,env=env,timeout=45)
    expected,observed=parse(oracle,cmds),parse(actual,cmds);compare(expected,observed);compare(expected,parse(repeated_oracle,cmds));compare(observed,parse(repeated,cmds))
    before=observed[marks['before72']];probe=observed[marks['b72']];after=observed[marks['sample72']]
    if before[4]!=1 or before[3]!=18 or probe[9]!=1080 or after[4]!=2 or after[11]!=1:
        raise ValueError('72 before-generate/TimerB phase independent condition differs')
    if observed[marks['2e_noop']][7]!=2 or observed[marks['2e_select3']][7]!=3:
        raise ValueError('Raw address2e conditional select differs')
    for row in observed:
        if row[4]&255!=row[5] or row[4]&15!=row[6]:raise ValueError('Natural64/native lowbit correspondence differs')
    mutants=[]
    for at,column in ((marks['before72'],4),(marks['b72'],9),(marks['sample72'],11),(natural_end+2,3),(natural_end+6,4),(natural_end+7,10)):
        changed=observed.copy();row=list(changed[at]);row[column]+=1;changed[at]=tuple(row);mutants.append(changed)
    # Common incorrect implementations must fail actual native evidence.
    wrong_floor=[]
    for n,row in enumerate(observed):
        r=list(row)
        if n<natural_end:
            r[4]=row[1]//(12*row[7]);r[5]=r[4]&255;r[6]=r[4]&15
        wrong_floor.append(tuple(r))
    mutants.append(wrong_floor)
    scale_at=next(n for n,(at,op,a,b,c) in enumerate(cmds[:natural_end]) if op=='S' and observed[n][3]%(observed[n][7]*3))
    reset_scale=observed.copy();r=list(reset_scale[scale_at]);r[3]=0;r[10]=r[2];reset_scale[scale_at]=tuple(r);mutants.append(reset_scale)
    warm_at=next(n for n,(at,op,a,b,c) in enumerate(cmds[:natural_end]) if op=='R')
    reset_warm=observed.copy();r=list(reset_warm[warm_at]);r[3:7]=[0,0,0,0];reset_warm[warm_at]=tuple(r);mutants.append(reset_warm)
    unbounded_index=[]
    for row in observed:
        r=list(row);repeat=row[7]*3;r[10]=row[2]+((-((row[2]//4)%repeat))%repeat)*4;unbounded_index.append(tuple(r))
    mutants.append(unbounded_index)
    for changed in mutants:
        try:compare(expected,changed)
        except ValueError:pass
        else:raise ValueError('Phase negative mutation accepted')
    huge=build/'huge.fs';huge.write_text(huge_program(suite),encoding='utf-8',newline='\n')
    huge_data=subprocess.check_output([sigma,str(huge)],cwd=ROOT,env=env,timeout=30)
    huge_repeat=subprocess.check_output([sigma,str(huge)],cwd=ROOT,env=env,timeout=30)
    huge_rows=[tuple(map(int,line.split())) for line in huge_data.decode('ascii').splitlines()]
    huge_expected=[(scale,MAX-3,count,MAX-3,W-1,count,MAX-3,W-1) for scale,count in ((2,384307168381239296),(3,256204779099783168),(6,128102389818327040))]
    compare(huge_expected,huge_rows)
    if huge_repeat!=huge_data:raise ValueError('Huge arithmetic repeat differs')
    changed=huge_rows.copy();row=list(changed[1]);row[5]+=1;changed[1]=tuple(row)
    try:compare(huge_expected,changed)
    except ValueError:pass
    else:raise ValueError('Huge partition mutation accepted')
    (build/'oracle.txt').write_bytes(oracle);(build/'forth.txt').write_bytes(actual);(build/'huge.txt').write_bytes(huge_data)
    inputs=[suite_path,ROOT/'vendor/ymfm/manifest.json',ROOT/'tests/audio/reference/phase-clock.cpp',Path(__file__)]+[ROOT/p for p in ('src/audio/opn-phase.fs','src/audio/opn-io.fs','src/audio/fm-state.fs','src/audio/timer-time.fs','src/time.fs')]
    report={'reference_revision':SHA,'clock_hz':3993600,'fidelity':'MAX','output_interval_clocks':4,'suite_sha256':digest(suite_path.read_bytes()),'natural_rows':natural_end,'natural_prescale_phase_cases':648,'injected_rows':len(observed)-natural_end,'injected_seed_cases':432,'rows_exact':len(observed),'integers_exact':len(observed)*12,'native_and_forth_each_repeated':True,'negative_mutations_rejected':10,'algorithm_mutants_rejected':['elapsed_floor_counter','reset_index_on_prescale','reset_index_count_on_warm','unbounded_sample_index_modulo'],'canonical_sha256':digest(json.dumps(observed,separators=(',',':')).encode()),'natural_canonical_sha256':digest(json.dumps(observed[:natural_end],separators=(',',':')).encode()),'injected_canonical_sha256':digest(json.dumps(observed[natural_end:],separators=(',',':')).encode()),'oracle_sha256':digest(oracle),'forth_sha256':digest(actual),'program_sha256':digest(forth.read_bytes()),'input_sha256':digest(payload),'layout':{'chip_size':482,'engine_size':405,'malformed_packets_rejected':3,'engine_offset':5,'counter_low8_offset':15,'prescale_offset':10,'sampleindex_offset':466,'guard':'public engine save equals whole-chip5..409; cold values; generated index and counter bounds; actual native search'},'huge_arithmetic':{'compared_with_native':False,'chunks':997,'rows_exact':3,'negative_mutations_rejected':1,'program_sha256':digest(huge.read_bytes()),'output_sha256':digest(huge_data)},'native_injected_history_generated':False,'max_native_generate_block':128,'sigma_version':subprocess.check_output([sigma,'--version'],text=True).strip(),'sigma_sha256':digest(Path(sigma).read_bytes()),'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'command':command,'inputs_sha256':{str(p.relative_to(ROOT)):digest(p.read_bytes()) for p in inputs},'hardware_checked':False}
    (build/'result.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'PASS {len(observed)} rows/{len(observed)*12} integers exact: natural{natural_end}, injected{len(observed)-natural_end}; both oracle/Forth repeated; 10 trace/model negatives, 3 layout negatives')
    print(report['canonical_sha256']);print('PASS huge arithmetic only: 3 scales/997partitions, repeat, 1 mutation; no billions native generate iterations');return 0
if __name__=='__main__':
    try:raise SystemExit(main())
    except (OSError,ValueError,subprocess.SubprocessError) as error:
        print(f'OPN phase comparison failed: {error}',file=sys.stderr);raise SystemExit(1)
