#!/usr/bin/env python3
"""Compare SSG-EG hold/cycle primitives and fourfold linear steps with native ymfm."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def program():
    return f'''INCLUDE {(ROOT/'src/audio/fm-envelope.fs').as_posix()}
ONLY FORTH ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE DEFINITIONS DECIMAL
CREATE SG /FM ALLOT CREATE SG-BOUNDS 0 , 1 , 511 , 512 , 513 , 1023 ,
CREATE LINEAR-BOUNDS 0 , 1 , 127 , 511 ,
: SETUP {{ mode -- }} SG FM-RESET 34 164 SG FM-WRITE 105 160 SG FM-WRITE 1 48 SG FM-WRITE mode 144 SG FM-WRITE ;
: C-ONE {{ mode stage attenuation inverted -- }}
 mode 1 AND 0= stage 2 = stage 3 = OR AND attenuation 512 >= AND IF EXIT THEN
 mode 8 OR SETUP
 stage 0 0 SG FM-OPERATOR FM-OP-EG-STAGE + ! attenuation 0 0 SG FM-OPERATOR FM-OP-EG-ATTEN + !
 inverted 0 0 SG FM-OPERATOR FM-OP-EG-INVERT + ! 305419896 0 0 SG FM-PHASE!
 0 0 SG FM-SSG-CYCLE DROP 0 0 SG FM-PHASE-CLOCK
 ." C " mode . stage . attenuation . inverted . 0 0 SG FM-EG-ATTEN@ .
 0 0 SG FM-OPERATOR FM-OP-EG-INVERT + @ . 0 0 SG FM-PHASE@ . CR ;
: C-VALUES {{ mode stage -- }} 6 0 DO mode stage I CELLS SG-BOUNDS + @ 0 C-ONE mode stage I CELLS SG-BOUNDS + @ 1 C-ONE LOOP ;
: L-ONE {{ enabled attenuation rate index | increment -- }}
 enabled IF 9 ELSE 0 THEN SETUP rate 112 SG FM-WRITE
 0 0 SG FM-EG-SUSTAIN-RATE@ index FM-EG-INCREMENT@ TO increment
 ." L " attenuation . increment . enabled . attenuation increment enabled FM-SSG-LINEAR . CR ;
: L-VALUES {{ enabled attenuation -- }} 32 0 DO 8 0 DO enabled attenuation J I L-ONE LOOP LOOP ;
: RUN ( -- ) 8 0 DO 4 0 DO J I 1+ C-VALUES LOOP LOOP
 2 0 DO 4 0 DO J I CELLS LINEAR-BOUNDS + @ L-VALUES LOOP LOOP ; RUN BYE
'''


def rows(data):
    result=[]
    for line in data.decode('ascii').splitlines():
        match=re.fullmatch(r'([CL])((?:\s+-?\d+)+)\s*',line)
        if not match:
            raise ValueError(f'Unexpected output: {line!r}')
        fields=tuple(map(int,match[2].split()))
        if len(fields)!=(7 if match[1]=='C' else 4):
            raise ValueError('Incorrect field count')
        result.append((match[1],*fields))
    if len(result)!=2384:
        raise ValueError(f'Wrong row count: {len(result)}')
    return result


def compare(expected,actual):
    if len(expected)!=len(actual):
        raise ValueError('Row length mismatch')
    for index,(left,right) in enumerate(zip(expected,actual)):
        if left!=right:
            raise ValueError(f'Row {index}: native {left}, Forth {right}')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--sigma',required=True)
    parser.add_argument('--zig',default='zig')
    args=parser.parse_args()
    build=(ROOT/'.work/fm-ssgeg-parts').resolve()
    if not build.is_relative_to((ROOT/'.work').resolve()):
        parser.error('Build directory leaves .work')
    build.mkdir(parents=True,exist_ok=True)
    report=build/'result.json';report.unlink(missing_ok=True)
    sigma,zig=shutil.which(args.sigma),shutil.which(args.zig)
    if sigma is None or zig is None:
        parser.error('Both --sigma and --zig must exist')
    env=os.environ.copy()
    for key,folder in {'ZIG_GLOBAL_CACHE_DIR':'cache-global','ZIG_LOCAL_CACHE_DIR':'cache-local','TEMP':'tmp','TMP':'tmp','TMPDIR':'tmp'}.items():
        directory=build/folder;directory.mkdir(exist_ok=True);env[key]=str(directory)
    subprocess.run([sys.executable,str(ROOT/'scripts/snapshot-ymfm.py'),'--verify'],cwd=ROOT,check=True)
    exe=build/('parts.exe' if os.name=='nt' else 'parts')
    command=[zig,'c++','-std=c++14','-O2','-I',str(ROOT/'vendor/ymfm/src'),str(ROOT/'tests/audio/reference/ssgeg-parts.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_ssg.cpp'),str(ROOT/'vendor/ymfm/src/ymfm_adpcm.cpp'),'-o',str(exe)]
    subprocess.run(command,cwd=ROOT,env=env,check=True,timeout=240)
    forth=build/'dump.fs';forth.write_text(program(),encoding='utf-8',newline='\n')
    native=subprocess.check_output([str(exe)],cwd=ROOT,env=env,timeout=30)
    actual=subprocess.check_output([sigma,str(forth)],cwd=ROOT,timeout=30)
    expected,observed=rows(native),rows(actual);compare(expected,observed)
    compare(observed,rows(subprocess.check_output([sigma,str(forth)],cwd=ROOT,timeout=30)))
    for index,column in ((0,5),(50,6),(100,7),(1500,4)):
        changed=list(observed);row=list(changed[index]);row[column]+=1;changed[index]=tuple(row)
        try:compare(expected,changed)
        except ValueError:pass
        else:raise ValueError('Mutation accepted')
    (build/'oracle.txt').write_bytes(native);(build/'forth.txt').write_bytes(actual)
    inputs=[ROOT/'src/audio/fm-envelope.fs',ROOT/'tests/audio/reference/ssgeg-parts.cpp',Path(__file__),ROOT/'vendor/ymfm/manifest.json',forth]
    data={'reference_revision':'7c14828549bcfc0fde5347aa32518eb25386d68b','rows_exact':len(observed),'cycle_rows':336,'linear_rows':2048,'repeat_exact':True,'negative_mutations_rejected':4,'canonical_sha256':hashlib.sha256(json.dumps(observed,separators=(',',':')).encode()).hexdigest(),'sigma_sha256':digest(Path(sigma)),'command':command,'compiler_version':subprocess.check_output([zig,'version'],text=True).strip(),'inputs_sha256':{str(p.relative_to(ROOT)):digest(p) for p in inputs},'full_forth_ssgeg_checked':False,'hardware_checked':False}
    report.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8',newline='\n')
    print('2384 primitive rows exact; repeat exact; 4 negatives rejected; component comparison only')


if __name__=='__main__':
    main()
