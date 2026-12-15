#!/usr/bin/env python3
"""Verify SSG-EG DAC PCM and twelve-operator/CSM combinations against native ymfm."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import types

ROOT=Path(__file__).resolve().parents[1]
CSM=types.SimpleNamespace(**runpy.run_path(str(ROOT/'scripts/check-fm-csm.py')))
REF=types.SimpleNamespace(**runpy.run_path(str(ROOT/'scripts/render-fm-ssgeg.py')))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def cases():
    suite=REF.load_suite(ROOT/'tests/audio/fm-ssgeg-cases.json')
    result=[]
    for case in suite['cases']:
        events=[(0,0,0xb0,7)]+[(event['tick']*72,0,event['register'],event['value']) for event in case['events']]
        result.append((case['id'],events,False))
    for profile in range(3):
        events=CSM.case_events(profile)
        # All twelve operators use SSG-EG, spread over all eight modes.
        for ch in range(3):
            if ch<2:
                packed=(8809,9001)[ch]
                events += [(0,0,0xa4+ch,packed>>8),(0,0,0xa0+ch,packed&255),
                           (0,0,0xb0+ch,((profile+ch)%8)|(((profile*2+ch)%8)<<3)),
                           (0,0,0x28,240|ch)]
            for slot,offset in enumerate((0,8,4,12)):
                for base,value in ((0x30,slot+1),(0x40,slot*8+ch*2),(0x50,31),
                                   (0x60,28),(0x70,28),(0x80,15),
                                   (0x90,8|((ch*4+slot+profile)%8))):
                    events.append((0,0,base+offset+ch,value))
            if ch<2:
                events += [(768*72,0,0x28,ch),(896*72,0,0x28,240|ch),
                           (1792*72,0,0x28,ch)]
        events += [(1280*72,0,0x92,0),(1540*72,0,0x92,8|profile)]
        events.sort(key=lambda event:event[0])
        result.append((f'twelve_operators_csm_{profile}',events,True))
    return result


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma',required=True)
    parser.add_argument('--zig',default='zig')
    parser.add_argument('--chip-api',action='store_true',help='Use the public three-channel FM aggregation API')
    args=parser.parse_args()
    build=(ROOT/'.work/fm-ssgeg-pcm').resolve()
    if not build.is_relative_to((ROOT/'.work').resolve()):
        parser.error('Output leaves .work')
    build.mkdir(parents=True,exist_ok=True)
    report=build/'result.json';report.unlink(missing_ok=True)
    sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if not sigma or not zig:
        parser.error('Both --sigma and --zig must exist')
    env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        directory=build/folder;directory.mkdir(exist_ok=True);env[key]=str(directory)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    executable=build/('ssgeg.exe' if os.name=='nt' else 'ssgeg')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),
             str(ROOT/'tests/audio/reference/csm.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),
             str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(executable)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    results=[]
    for name,events,mixed in cases():
        data=(f'{CSM.DURATION} {len(events)}\n'+'\n'.join(' '.join(map(str,row)) for row in events)+'\n').encode('ascii')
        input_path=build/(name+'.input.txt');input_path.write_bytes(data)
        item={'case_id':name,'input_sha256':digest(input_path)}
        for native in ((False,True) if mixed else (True,)):
            label='native' if native else 'state'
            count,width,step=(CSM.DURATION//4,2,4) if native else (CSM.DURATION//72,100,72)
            expected_data=subprocess.check_output([str(executable)]+(['--native'] if native else []),input=data,cwd=ROOT,env=env,timeout=45)
            text=CSM.program(events,native=native)
            if args.chip_api:
                text=text.replace('/src/audio/fm-channel.fs','/src/audio/fm-chip.fs')
                text=text.replace('ALSO PC88-FM-CHANNEL DEFINITIONS','ALSO PC88-FM-CHANNEL ALSO PC88-FM-CHIP DEFINITIONS')
                text=text.replace('3 0 DO I CCTX FM-CHANNEL-SAMPLE CHELD +! LOOP','CCTX FM-CHIP-SAMPLE CHELD !')
            source=build/(name+'-'+label+'.fs');source.write_text(text,encoding='utf-8',newline='\n')
            actual_data=subprocess.check_output([sigma,str(source)],cwd=ROOT,timeout=60)
            expected,actual=CSM.rows(expected_data,count,width,step),CSM.rows(actual_data,count,width,step)
            CSM.compare(expected,actual)
            CSM.compare(actual,CSM.rows(subprocess.check_output([sigma,str(source)],cwd=ROOT,timeout=60),count,width,step))
            if native:
                if not any(row[1] for row in actual):
                    raise ValueError('Whole SSG-EG PCM case is silent')
                if any(row[1] for row in actual if row[0]>=4900*72):
                    raise ValueError('KEY-OFF/warm-reset tail is not silent')
            indices=(next(i for i,row in enumerate(actual) if row[1]),count//2) if native else (10,4200)
            for index in indices:
                changed=list(actual);row=list(changed[index]);row[-1]+=1;changed[index]=tuple(row)
                try:CSM.compare(expected,changed)
                except ValueError:pass
                else:raise ValueError('Changed PCM/state accepted')
            if native:
                shifted=[(row[0],actual[(i+1)%len(actual)][1]) for i,row in enumerate(actual)]
                try:CSM.compare(expected,shifted)
                except ValueError:pass
                else:raise ValueError('Four-clock PCM shift accepted')
            (build/(name+'-'+label+'-oracle.txt')).write_bytes(expected_data)
            output=build/(name+'-'+label+'-forth.txt');output.write_bytes(actual_data)
            item[label]={'rows_exact':count,'integers_exact':count*width,'program_sha256':digest(source),
                         'oracle_sha256':hashlib.sha256(expected_data).hexdigest(),'forth_sha256':digest(output),
                         'repeat_exact':True,'negative_mutations_rejected':3 if native else 2}
        results.append(item)
        print(f'PASS {name}: native90000 frames exact'+(' / state500000 integers exact' if mixed else ''),flush=True)
    inputs=[ROOT/'src/audio'/name for name in ('fm-state.fs','fm-phase.fs','fm-envelope.fs','fm-operator.fs','fm-channel.fs','fm-tables.fs')]
    inputs += [Path(__file__),ROOT/'scripts/check-fm-csm.py',ROOT/'tests/audio/reference/csm.cpp',
               ROOT/'tests/audio/fm-ssgeg-cases.json',ROOT/'vendor/ymfm/manifest.json']
    if args.chip_api:
        inputs.append(ROOT/'src/audio/fm-chip.fs')
    data={'reference_revision':CSM.SHA,'cases':results,'native_frames_exact':sum(row['native']['rows_exact'] for row in results),
          'mixed_state_integers_exact':sum(row.get('state',{}).get('integers_exact',0) for row in results),
          'negative_mutations_rejected':sum(row['native']['negative_mutations_rejected']+row.get('state',{}).get('negative_mutations_rejected',0) for row in results),
          'integer_tolerance':0,'alignment_shift':0,'sigma_sha256':digest(Path(sigma)),'command':command,
          'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),
          'inputs_sha256':{str(p.relative_to(ROOT)):digest(p) for p in inputs},
          'chip_api_checked':args.chip_api,'timer_expiry_explicitly_injected':True,'runtime_timer_deadline_checked':False,'hardware_checked':False}
    report.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'PASS {data["native_frames_exact"]} native frames / {data["mixed_state_integers_exact"]} mixed state integers exact; {data["negative_mutations_rejected"]} negatives')


if __name__=='__main__':
    main()
