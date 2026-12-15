#!/usr/bin/env python3
"""Compare the connected Forth FM SSG-EG path with all fixed reference state cases."""
import argparse
import hashlib
import json
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import types

ROOT=Path(__file__).resolve().parents[1]
REF=types.SimpleNamespace(**runpy.run_path(str(ROOT/'scripts/render-fm-ssgeg.py')))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def program(case):
    text=f'''INCLUDE {(ROOT/'src/audio/fm-channel.fs').as_posix()}
ONLY FORTH ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL
CREATE SSC /FM ALLOT CREATE SSC-SAVED /FM ALLOT SSC FM-RESET
: EVENTS {{ tick -- }}
'''
    for event in case['events']:
        text+=f' tick {event["tick"]} = IF {event["value"]} {event["register"]} SSC FM-WRITE THEN\n'
    text+=''';
: ROW { tick -- }
 SSC SSC-SAVED /FM MOVE
 tick . SSC FM-EG-COUNTER@ . 0 0 SSC FM-EG-ATTEN@ .
 0 0 SSC FM-EG-STAGE@ . 0 0 SSC FM-PHASE@ . 0 0 SSC FM-EG-KEY@ .
 0 0 SSC FM-KEY@ 0<> 1 AND . 0 0 SSC FM-OPERATOR FM-OP-EG-INVERT + @ .
 0 0 SSC FM-OPERATOR-OUTPUT .
 0 0 SSC FM-EG-ATTACK-RATE@ . 0 0 SSC FM-EG-DECAY-RATE@ .
 0 0 SSC FM-EG-SUSTAIN-RATE@ . 0 0 SSC FM-EG-RELEASE-RATE@ .
 0 0 SSC FM-EG-SUSTAIN-LEVEL@ . 0 0 SSC FM-TL@ 3 LSHIFT . CR
 SSC /FM SSC-SAVED /FM COMPARE IF -8899 THROW THEN ;
: RUN ( -- ) 2048 0 DO I EVENTS SSC FM-CHANNEL-CLOCK I ROW SSC FM-CHANNEL-CAPTURE-ALL LOOP ;
RUN BYE
'''
    return text


def compare(expected,actual):
    if len(expected)!=len(actual):
        raise ValueError('Reference length differs')
    for i,(left,right) in enumerate(zip(expected,actual)):
        if left!=right:
            raise ValueError(f'Row {i} differs: native {left}, Forth {right}')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma',required=True)
    parser.add_argument('--zig',default='zig')
    args=parser.parse_args()
    build=(ROOT/'.work/fm-ssgeg').resolve()
    if not build.is_relative_to((ROOT/'.work').resolve()):
        parser.error('Output leaves .work')
    build.mkdir(parents=True,exist_ok=True)
    result=build/'result.json';result.unlink(missing_ok=True)
    sigma=shutil.which(args.sigma)
    if sigma is None:
        parser.error('--sigma executable missing')
    suite_path=ROOT/'tests/audio/fm-ssgeg-cases.json'
    suite=REF.load_suite(suite_path)
    subprocess.run([sys.executable,str(ROOT/'scripts/render-fm-ssgeg.py'),'--zig',args.zig],cwd=ROOT,check=True)
    reference=ROOT/'.work/fm-ssgeg-reference'
    metadata=json.loads((reference/'result.json').read_bytes())
    if (metadata['reference_revision']!=REF.SHA or metadata['columns']!=REF.COLUMNS
            or metadata['suite_sha256']!=digest(suite_path)
            or metadata['wrapper_sha256']!=digest(ROOT/'tests/audio/reference/ssgeg.cpp')
            or metadata['checker_sha256']!=digest(ROOT/'scripts/render-fm-ssgeg.py')):
        raise ValueError('Reference provenance mismatch')
    entries={entry['case_id']:entry for entry in metadata['cases']}
    results=[]
    for case in suite['cases']:
        native_path=reference/(case['id']+'.states.txt')
        if entries[case['id']]['states_sha256']!=digest(native_path):
            raise ValueError('Native state artifact hash mismatch')
        expected=REF.parse(native_path.read_bytes())
        source=build/(case['id']+'.fs');source.write_text(program(case),encoding='utf-8',newline='\n')
        actual=subprocess.check_output([sigma,str(source)],cwd=ROOT,timeout=60)
        observed=REF.parse(actual);compare(expected,observed);REF.verify(case,observed)
        repeated=subprocess.check_output([sigma,str(source)],cwd=ROOT,timeout=60)
        compare(observed,REF.parse(repeated))
        for index,column in ((512,4),(768,2)):
            changed=list(observed);row=list(changed[index]);row[column]+=1;changed[index]=tuple(row)
            try:compare(expected,changed)
            except ValueError:pass
            else:raise ValueError('Phase/attenuation mutation accepted')
        changed=list(observed);row=list(changed[768]);row[5]=1;changed[768]=tuple(row)
        try:REF.verify(case,changed)
        except ValueError:pass
        else:raise ValueError('Independent KEY mutation accepted')
        output=build/(case['id']+'.states.txt');output.write_bytes(actual)
        results.append({'case_id':case['id'],'rows_exact':len(observed),'repeat_exact':True,
                        'reference_sha256':digest(native_path),'forth_sha256':digest(output),
                        'program_sha256':digest(source)})
    inputs=[ROOT/'src/audio'/name for name in ('fm-state.fs','fm-phase.fs','fm-envelope.fs','fm-operator.fs','fm-channel.fs','fm-tables.fs')]
    data={'reference_revision':REF.SHA,'cases':results,'rows_exact':sum(row['rows_exact'] for row in results),
          'integer_values_exact':15*sum(row['rows_exact'] for row in results),'negative_mutations_rejected':3*len(results),
          'sigma_sha256':digest(Path(sigma)),'checker_sha256':digest(Path(__file__)),
          'reference_report_sha256':digest(reference/'result.json'),
          'inputs_sha256':{str(p.relative_to(ROOT)):digest(p) for p in inputs},
          'full_forth_ssgeg_checked':True,'native_pcm_checked':False,'hardware_checked':False}
    result.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(f'{len(results)} cases / {data["integer_values_exact"]} integers exact; all repeated; {data["negative_mutations_rejected"]} negatives rejected')


if __name__=='__main__':
    main()
