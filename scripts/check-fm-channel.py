#!/usr/bin/env python3
"""Compare Forth FM algorithms/feedback and native waveforms against fixed ymfm."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import struct
import types
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
SHA = "7c14828549bcfc0fde5347aa32518eb25386d68b"
FM = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-fm-reference.py")))
BASE = FM.BASE
CH3 = types.SimpleNamespace(**runpy.run_path(str(ROOT / "scripts/check-ch3-reference.py")))


def digest(data):
    return hashlib.sha256(data).hexdigest()


def forth_program():
    source = (ROOT / "src/audio/fm-channel.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL\n"
    text += 'CREATE CH-REF-CTX /FM ALLOT CREATE CH-REF-SNAPSHOT /FM ALLOT CH-REF-CTX FM-RESET VARIABLE CH-REF-INDEX VARIABLE CH-REF-SEQUENCE\n'
    text += ': CH-REF-W ( value reg -- ) CH-REF-CTX FM-WRITE ;\n'
    text += ': CH-REF-ROW { kind index value -- } kind EMIT SPACE index . value . CR ;\n'
    text += ': CH-REF-PURE ( -- ) CH-REF-CTX /FM CH-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    text += ': CH-REF-INJECT { phase eg slot -- } phase 0 slot CH-REF-CTX FM-PHASE! eg 0 slot CH-REF-CTX FM-OPERATOR FM-OP-EG-ATTEN + ! ;\n'
    text += ': CH-REF-ONE { shift clip -- } 82 CH-REF-INDEX @ shift clip 0 CH-REF-CTX FM-CHANNEL-OUTPUT CH-REF-ROW 1 CH-REF-INDEX +! ;\n'
    text += ': CH-REF-ALL ( -- ) CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE\n'
    for shift in (0,1,2,7,15,31):
        for clip in (0,1,32767):
            text += f' {shift} {clip} CH-REF-ONE\n'
    text += ' CH-REF-PURE ;\n'
    text += ': CH-REF-PHASES { phase a b c d -- } phase 10 LSHIFT a 0 CH-REF-INJECT phase 3 * 37 + 10 LSHIFT 257 OR b 1 CH-REF-INJECT phase 5 * 253 + 10 LSHIFT 514 OR c 2 CH-REF-INJECT phase 7 * 511 + 10 LSHIFT 771 OR d 3 CH-REF-INJECT ;\n'
    text += ': CH-REF-TEMP-SNAP ( -- ) CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE 84 CH-REF-SEQUENCE @ 0 CH-REF-CTX FM-CHANNEL-SAMPLE CH-REF-ROW 67 CH-REF-SEQUENCE @ CH-REF-CTX FM-EG-COUNTER@ CH-REF-ROW 4 0 DO 65 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-EG-ATTEN@ CH-REF-ROW 83 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-EG-STAGE@ CH-REF-ROW 80 CH-REF-SEQUENCE @ 4 * I + 0 I CH-REF-CTX FM-PHASE@ 10 RSHIFT CH-REF-ROW LOOP CH-REF-PURE CH-REF-CTX FM-CHANNEL-CAPTURE-ALL 1 CH-REF-SEQUENCE +! ;\n'
    text += ': CH-REF-TEMPORAL { algorithm -- } CH-REF-CTX FM-RESET 34 164 CH-REF-W 105 160 CH-REF-W algorithm 176 CH-REF-W 4 0 DO I 1+ 48 0 I FM-OP-OFFSET + CH-REF-W I 8 * 64 0 I FM-OP-OFFSET + CH-REF-W 31 80 0 I FM-OP-OFFSET + CH-REF-W I 7 * 96 0 I FM-OP-OFFSET + CH-REF-W I 3 * 112 0 I FM-OP-OFFSET + CH-REF-W 31 128 0 I FM-OP-OFFSET + CH-REF-W LOOP 240 40 CH-REF-W 4096 0 DO I 768 = IF 0 40 CH-REF-W THEN I 1024 = IF 240 40 CH-REF-W THEN I 2048 = IF algorithm 1+ 4 MOD 176 CH-REF-W THEN I 3072 = IF 35 164 CH-REF-W 41 160 CH-REF-W THEN CH-REF-CTX FM-CHANNEL-CLOCK CH-REF-TEMP-SNAP LOOP ;\n'
    text += ': CH-REF-ONE-CH { shift clip ch -- } 82 CH-REF-INDEX @ shift clip ch CH-REF-CTX FM-CHANNEL-OUTPUT CH-REF-ROW 1 CH-REF-INDEX +! ;\n'
    text += ': CH-REF-ALL-CH { ch -- } CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE\n'
    for shift in (0,1,2,7,15,31):
        for clip in (0,1,32767):
            text += f' {shift} {clip} ch CH-REF-ONE-CH\n'
    text += ' CH-REF-PURE ;\n'
    text += ': CH-REF-INJECT-CH { phase eg ch slot -- } phase ch slot CH-REF-CTX FM-PHASE! eg ch slot CH-REF-CTX FM-OPERATOR FM-OP-EG-ATTEN + ! ;\n'
    text += ': CH-REF-EXT-PHASES { p ch a b c d -- } p ch 17 * + 10 LSHIFT ch 4 * 73 * OR a ch 0 CH-REF-INJECT-CH p 3 * 37 + ch 47 * + 10 LSHIFT ch 4 * 1+ 73 * OR b ch 1 CH-REF-INJECT-CH p 5 * 253 + ch 73 * + 10 LSHIFT ch 4 * 2 + 73 * OR c ch 2 CH-REF-INJECT-CH p 7 * 511 + ch 97 * + 10 LSHIFT ch 4 * 3 + 73 * OR d ch 3 CH-REF-INJECT-CH ;\n'
    text += ': CH-REF-NEW-TEMPORAL { algorithm -- } CH-REF-CTX FM-RESET 34 164 CH-REF-W 105 160 CH-REF-W algorithm 176 CH-REF-W 4 0 DO I 1+ 48 0 I FM-OP-OFFSET + CH-REF-W I 8 * 64 0 I FM-OP-OFFSET + CH-REF-W 31 80 0 I FM-OP-OFFSET + CH-REF-W I 7 * 96 0 I FM-OP-OFFSET + CH-REF-W I 3 * 112 0 I FM-OP-OFFSET + CH-REF-W 31 128 0 I FM-OP-OFFSET + CH-REF-W LOOP 240 40 CH-REF-W 4096 0 DO I 768 = IF 0 40 CH-REF-W THEN I 1024 = IF 240 40 CH-REF-W THEN I 2048 = IF algorithm 1+ 8 MOD 176 CH-REF-W THEN I 3072 = IF 35 164 CH-REF-W 41 160 CH-REF-W THEN CH-REF-CTX FM-CHANNEL-CLOCK CH-REF-TEMP-SNAP LOOP ;\n'
    text += ': CH-REF-FB-OUT { shift clip ch -- } 70 CH-REF-INDEX @ shift clip ch CH-REF-CTX FM-CHANNEL-OUTPUT CH-REF-ROW 1 CH-REF-INDEX +! ;\n'
    text += ': CH-REF-FB-ALL { ch -- } CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE\n'
    for shift in (0,1,7):
        for clip in (0,1,32767):
            text += f' {shift} {clip} ch CH-REF-FB-OUT\n'
    text += ' CH-REF-PURE ;\n'
    text += ': CH-REF-SET-HISTORY { old newer in ch -- } old ch CH-REF-CTX FM-CHANNEL FM-CH-FB-OLDER + ! newer ch CH-REF-CTX FM-CHANNEL FM-CH-FB-NEWER + ! in ch CH-REF-CTX FM-CHANNEL FM-CH-FB-IN + ! ;\n'
    text += ': CH-REF-FB-PHASES { n ch -- } n 32 * { p -- } p ch 17 * + 10 LSHIFT 0 ch 0 CH-REF-INJECT-CH p 3 * 37 + ch 47 * + 10 LSHIFT 257 OR 7 ch 1 CH-REF-INJECT-CH p 5 * 253 + ch 73 * + 10 LSHIFT 514 OR 14 ch 2 CH-REF-INJECT-CH p 7 * 511 + ch 97 * + 10 LSHIFT 771 OR 21 ch 3 CH-REF-INJECT-CH ;\n'
    text += ': CH-REF-HISTORY-SNAP { ch -- } CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE 72 CH-REF-SEQUENCE @ ch CH-REF-CTX FM-CHANNEL-FB-OLDER@ CH-REF-ROW 74 CH-REF-SEQUENCE @ ch CH-REF-CTX FM-CHANNEL-FB-NEWER@ CH-REF-ROW 73 CH-REF-SEQUENCE @ ch CH-REF-CTX FM-CHANNEL-FB-IN@ CH-REF-ROW 86 CH-REF-SEQUENCE @ ch CH-REF-CTX FM-CHANNEL-SAMPLE CH-REF-ROW CH-REF-PURE ch CH-REF-CTX FM-CHANNEL-CAPTURE 75 CH-REF-SEQUENCE @ ch CH-REF-CTX FM-CHANNEL-FB-IN@ CH-REF-ROW 67 CH-REF-SEQUENCE @ CH-REF-CTX FM-EG-COUNTER@ CH-REF-ROW 4 0 DO 65 CH-REF-SEQUENCE @ 4 * I + ch I CH-REF-CTX FM-EG-ATTEN@ CH-REF-ROW 83 CH-REF-SEQUENCE @ 4 * I + ch I CH-REF-CTX FM-EG-STAGE@ CH-REF-ROW 80 CH-REF-SEQUENCE @ 4 * I + ch I CH-REF-CTX FM-PHASE@ 10 RSHIFT CH-REF-ROW LOOP 1 CH-REF-SEQUENCE +! ;\n'
    text += ': CH-REF-FB-SETUP ( -- ) CH-REF-CTX FM-RESET 34 164 CH-REF-W 105 160 CH-REF-W 35 165 CH-REF-W 41 161 CH-REF-W 35 166 CH-REF-W 253 162 CH-REF-W 3 0 DO I 3 * 176 I + CH-REF-W 4 0 DO I 1+ 48 J I FM-OP-OFFSET + CH-REF-W I 8 * 64 J I FM-OP-OFFSET + CH-REF-W 31 80 J I FM-OP-OFFSET + CH-REF-W 0 96 J I FM-OP-OFFSET + CH-REF-W 0 112 J I FM-OP-OFFSET + CH-REF-W 15 128 J I FM-OP-OFFSET + CH-REF-W LOOP 240 I OR 40 CH-REF-W LOOP ;\n'
    text += ': CH-REF-FB-EVENTS { tick -- } tick 512 MOD 0= IF 3 0 DO tick 512 / I + 8 MOD 3 LSHIFT tick 512 / I 2 * + 8 MOD OR 176 I + CH-REF-W LOOP THEN tick 1024 = IF 35 164 CH-REF-W 41 160 CH-REF-W 33 49 CH-REF-W 99 58 CH-REF-W THEN tick 2048 = tick 6144 = OR IF 3 0 DO I 40 CH-REF-W LOOP THEN tick 4096 = IF 3 0 DO 240 I OR 40 CH-REF-W LOOP THEN tick 5120 = IF 0 48 CH-REF-W 2 56 CH-REF-W THEN tick 6176 = IF 3 0 DO 20 80 I + CH-REF-W 240 I OR 40 CH-REF-W LOOP THEN ;\n'
    text += 'VARIABLE C3-REF-SEQUENCE CREATE C3-REF-PARAMETERS 1 , 50 , 99 , 116 ,\n'
    text += ': C3-REF-PAIR { packed low -- } packed 8 RSHIFT low 4 OR CH-REF-W packed 255 AND low CH-REF-W ;\n'
    text += ': C3-REF-SETUP { algorithm -- } CH-REF-CTX FM-RESET 6761 169 C3-REF-PAIR 11049 170 C3-REF-PAIR 15357 168 C3-REF-PAIR 2427 162 C3-REF-PAIR 4 0 DO I CELLS C3-REF-PARAMETERS + @ 48 2 I FM-OP-OFFSET + CH-REF-W I 8 * 64 2 I FM-OP-OFFSET + CH-REF-W 223 80 2 I FM-OP-OFFSET + CH-REF-W 0 96 2 I FM-OP-OFFSET + CH-REF-W 0 112 2 I FM-OP-OFFSET + CH-REF-W 15 128 2 I FM-OP-OFFSET + CH-REF-W LOOP algorithm 178 CH-REF-W 242 40 CH-REF-W ;\n'
    text += ': C3-REF-EVENTS { tick algorithm -- } tick 128 = tick 512 = OR tick 1280 = OR IF 64 39 CH-REF-W THEN tick 256 = tick 1024 = OR IF 192 39 CH-REF-W THEN tick 384 = tick 768 = OR tick 1536 = OR IF 0 39 CH-REF-W THEN tick 576 = IF 63 173 CH-REF-W THEN tick 577 = IF 34 170 CH-REF-W THEN tick 640 = IF 17 164 CH-REF-W THEN tick 641 = IF 65 162 CH-REF-W THEN tick 896 = IF 178 40 CH-REF-W THEN tick 1024 = IF 56 algorithm OR 178 CH-REF-W THEN tick 1152 = IF 242 40 CH-REF-W THEN tick 1664 = IF 2 40 CH-REF-W THEN ;\n'
    text += ': C3-REF-SNAP ( -- ) CH-REF-CTX CH-REF-SNAPSHOT /FM MOVE 68 C3-REF-SEQUENCE @ 2 CH-REF-CTX FM-CHANNEL-SAMPLE CH-REF-ROW 77 C3-REF-SEQUENCE @ 39 CH-REF-CTX FM-REG@ CH-REF-ROW 67 C3-REF-SEQUENCE @ CH-REF-CTX FM-EG-COUNTER@ CH-REF-ROW 72 C3-REF-SEQUENCE @ 2 CH-REF-CTX FM-CHANNEL-FB-OLDER@ CH-REF-ROW 74 C3-REF-SEQUENCE @ 2 CH-REF-CTX FM-CHANNEL-FB-NEWER@ CH-REF-ROW 73 C3-REF-SEQUENCE @ 2 CH-REF-CTX FM-CHANNEL-FB-IN@ CH-REF-ROW CH-REF-PURE CH-REF-CTX FM-CHANNEL-CAPTURE-ALL 75 C3-REF-SEQUENCE @ 2 CH-REF-CTX FM-CHANNEL-FB-IN@ CH-REF-ROW 4 0 DO 66 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-OP-FREQ@ CH-REF-ROW 82 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-PHASE-STEP@ CH-REF-ROW 65 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-EG-ATTEN@ CH-REF-ROW 83 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-EG-STAGE@ CH-REF-ROW 80 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-PHASE@ CH-REF-ROW 76 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-EG-KEY@ CH-REF-ROW 86 C3-REF-SEQUENCE @ 4 * I + 2 I CH-REF-CTX FM-KEY@ 1 AND CH-REF-ROW LOOP 1 C3-REF-SEQUENCE +! ;\n'
    text += ': C3-REF-RUN { algorithm -- } algorithm C3-REF-SETUP 2048 0 DO I algorithm C3-REF-EVENTS CH-REF-CTX FM-CHANNEL-CLOCK C3-REF-SNAP LOOP ;\n'
    text += ': CH-REF-DUMP ( -- ) 0 CH-REF-INDEX !\n'
    egs = [(0,0,0,0),(0,7,127,511),(0,0,897,0)]
    tls = [(0,0,0,0),(32,24,16,0),(0,1,0,16)]
    for algorithm in range(4):
        for eg, tl in zip(egs,tls):
            text += f' {algorithm} 176 CH-REF-W\n'
            for slot, value in enumerate(tl):
                text += f' {value} {64 + (0,8,4,12)[slot]} CH-REF-W\n'
            text += ' 1024 0 DO I ' + ' '.join(map(str,eg)) + ' CH-REF-PHASES CH-REF-ALL LOOP\n'
    boundaries = [(0,0,767,0),(767,0,767,0),(1023,)*4,(0x3fffff,0,0x3fffff,0),(0,767,767,0),(256,512,768,0)]
    for algorithm in range(4):
        text += f' {algorithm} 176 CH-REF-W\n'
        for offset in (0,8,4,12):
            text += f' 0 {64+offset} CH-REF-W\n'
        for phases in boundaries:
            for slot, phase in enumerate(phases):
                text += f' {(phase<<10) | (slot*257)} 0 {slot} CH-REF-INJECT\n'
            text += ' CH-REF-ALL\n'
    text += ' 0 CH-REF-SEQUENCE ! 0 CH-REF-TEMPORAL 1 CH-REF-TEMPORAL 2 CH-REF-TEMPORAL 3 CH-REF-TEMPORAL\n'
    text += ' CH-REF-CTX FM-RESET\n'
    for ch in range(3):
        for algorithm in range(8):
            for eg, tl in zip(egs,tls):
                text += f' {algorithm} {176+ch} CH-REF-W\n'
                for slot,value in enumerate(tl):
                    text += f' {value} {64+(0,8,4,12)[slot]+ch} CH-REF-W\n'
                text += f' {1024 if ch==0 else 256} 0 DO I {1 if ch==0 else 4} * {ch} ' + ' '.join(map(str,eg)) + f' CH-REF-EXT-PHASES {ch} CH-REF-ALL-CH LOOP\n'
    for ch in range(3):
        for algorithm in range(8):
            text += f' {algorithm} {176+ch} CH-REF-W\n'
            for offset in (0,8,4,12):
                text += f' 0 {64+offset+ch} CH-REF-W\n'
            for phases in boundaries:
                for slot,phase in enumerate(phases):
                    text += f' {(phase<<10)|(slot*257)} 0 {ch} {slot} CH-REF-INJECT-CH\n'
                text += f' {ch} CH-REF-ALL-CH\n'
    text += ' 4 CH-REF-NEW-TEMPORAL 5 CH-REF-NEW-TEMPORAL 6 CH-REF-NEW-TEMPORAL 7 CH-REF-NEW-TEMPORAL\n'
    for number,(clip,value) in enumerate((clip,value) for clip in (0,1,32767) for value in (-40000,-32769,-32768,-32767,-3,-2,-1,0,1,2,3,32766,32767,32768,40000)):
        text += f' 66 {number} {value} {clip} FM-CHANNEL-CLIP CH-REF-ROW\n'
    text += ' CH-REF-CTX FM-RESET\n'
    for ch in range(3):
        for algorithm in range(8):
            for fb in range(8):
                for old,newer,cap in ((0,0,0),(8168,8168,-25),(-8168,-8167,25),(-25,8168,-8168)):
                    text += f' {algorithm|(fb<<3)} {176+ch} CH-REF-W\n'
                    for slot in range(4):
                        text += f' {slot*8} {64+(0,8,4,12)[slot]+ch} CH-REF-W\n'
                    text += f' 32 0 DO I {ch} CH-REF-FB-PHASES {old} {newer} {cap} {ch} CH-REF-SET-HISTORY {ch} CH-REF-FB-ALL LOOP\n'
    text += ' CH-REF-FB-SETUP 0 CH-REF-SEQUENCE ! 8192 0 DO I CH-REF-FB-EVENTS CH-REF-CTX FM-CHANNEL-CLOCK 3 0 DO I CH-REF-HISTORY-SNAP LOOP LOOP\n'
    text += ' 0 C3-REF-SEQUENCE ! 8 0 DO I C3-REF-RUN LOOP\n'
    return text + ';\nCH-REF-DUMP BYE\n'


def algorithm_case(case, algorithm):
    BASE.require(case["id"] == f"fm_algorithm_{algorithm}", "Wrong channel case")
    BASE.require(case["duration_clocks"] == 262144, "Unexpected channel duration")
    registers = {}
    previous = 0
    for event in case["events"]:
        BASE.require(set(event) == {"t", "op", "register", "value"} and event["op"] == "write_register", "Unsupported channel event")
        previous = BASE.number(event["t"], previous, case["duration_clocks"] - 1, "channel event time")
        BASE.require(previous % 4 == 0, "Unaligned channel event")
        BASE.number(event["register"], 0, 255, "register"); BASE.number(event["value"], 0, 255, "value")
        if event["t"] == 0: registers[event["register"]] = event["value"]
        else: BASE.require(event["register"] == 0x28 and (event["t"],event["value"]) in [(1024,240),(131072,0)], "Unsupported key history")
    BASE.require(registers.get(0xb0) == algorithm, "Wrong algorithm/feedback")
    allowed = {0xa0,0xa4,0xb0,0x28}
    for slot, offset in enumerate((0,8,4,12)):
        patch = {0x30:(1,2,3,1)[slot],0x40:(32,24,16,0)[slot],0x50:31,0x60:0,0x70:0,0x80:15,0x90:0}
        for base, value in patch.items():
            BASE.require(registers.get(base+offset)==value,"Unsupported channel patch");allowed.add(base+offset)
    BASE.require(set(registers)<=allowed and registers.get(0xa4)==34 and registers.get(0xa0)==105,"Unsupported channel frequency/setup")
    BASE.require([(e["t"],e["value"]) for e in case["events"] if e["register"]==0x28]==[(1024,240),(131072,0)],"Wrong channel key history")


def feedback_case(case):
    endings = {
        "fm_feedback_0_3_7": [(1024,40,16),(65536,176,31),(131072,176,63),(196608,40,0)],
        "fm_frequency_block_multiple": [(1024,40,16),(65536,164,36),(65536,160,210),(131072,164,42),(131072,160,105),(196608,48,2),(262144,48,0),(327680,40,0)],
        "fm_detune_zero_positive_negative": [(1024,40,16),(65536,48,33),(131072,48,97),(196608,40,0)],
    }
    BASE.require(case["id"] in endings, "Unexpected feedback/frequency case")
    BASE.require(case["duration_clocks"] == (393216 if case["id"] == "fm_frequency_block_multiple" else 262144), "Wrong feedback duration")
    initial = {}
    later = []
    previous = 0
    for event in case["events"]:
        BASE.require(set(event)=={"t","op","register","value"} and event["op"]=="write_register", "Unsupported feedback event")
        previous = BASE.number(event["t"],previous,case["duration_clocks"]-1,"event time")
        BASE.require(previous%4==0,"Unaligned feedback event")
        BASE.number(event["register"],0,255,"register");BASE.number(event["value"],0,255,"value")
        if previous==0: initial[event["register"]]=event["value"]
        else: later.append((previous,event["register"],event["value"]))
    expected = {0xa4:34,0xa0:105,0xb0:7}
    for slot,offset in enumerate((0,8,4,12)):
        for base,value in {0x30:1,0x40:0 if slot==0 else 127,0x50:31,0x60:0,0x70:0,0x80:15,0x90:0}.items():expected[base+offset]=value
    BASE.require(initial==expected and later==endings[case["id"]],"Feedback/frequency fixed input changed")


def synthetic_case():
    events = []
    def add(time,reg,value): events.append({"t":time,"op":"write_register","register":reg,"value":value})
    for ch,packed in enumerate((8809,9001,9213)):
        add(0,0xa4+ch,packed>>8);add(0,0xa0+ch,packed&255);add(0,0xb0+ch,(0,5,7)[ch])
        for slot,offset in enumerate((0,8,4,12)):
            for base,value in {0x30:slot+1,0x40:(32,24,16,0)[slot]+ch*2,0x50:31,0x60:0,0x70:0,0x80:15,0x90:0}.items():add(0,base+offset+ch,value)
        add(1024,0x28,240|ch)
    for level in range(8):
        for ch in range(3):add(4096+level*8192,0xb0+ch,(((level+ch)%8)<<3)|((level+ch*2)%8))
    add(24576,0xa4,35);add(24576,0xa0,41);add(24576,0x31,0x21);add(32768,0x3a,0x63)
    for ch in range(3):
        add(65536,0x28,ch);add(98304,0xb0+ch,(7<<3)|((ch+3)%8));add(131072,0x28,240|ch)
        add(163840,0x28,ch)
        for offset in (0,8,4,12):add(164864,0x50+offset+ch,20)
        add(164864,0x28,240|ch);add(196608,0xb0+ch,(7,5,4)[ch]);add(212992,0xb0+ch,56|((ch+5)%8));add(245760,0x28,ch)
    add(196608,0x30,0)
    events.sort(key=lambda event:event["t"])
    return {"id":"synthetic_feedback_quiet_rekey_three_channels","duration_clocks":327680,"events":events}


def synthetic_ch3_case():
    events=[]
    def add(time,reg,value):events.append({"t":time,"op":"write_register","register":reg,"value":value})
    for ch,packed in enumerate((8809,9001,2427)):
        add(0,0xa4+ch,packed>>8);add(0,0xa0+ch,packed&255);add(0,0xb0+ch,(7,29,56)[ch])
        for slot,off in enumerate((0,8,4,12)):
            for base,value in {0x30:slot+1,0x40:(32,24,16,0)[slot]+ch*2,0x50:31,0x60:0,0x70:0,0x80:15,0x90:0}.items():add(0,base+off+ch,value)
        add(1024,0x28,240|ch)
    for low,packed in ((0xa9,6761),(0xaa,11049),(0xa8,15357)):
        add(0,low|4,packed>>8);add(0,low,packed&255)
    for time,mode,algorithm in ((32768,64,1),(65536,192,2),(98304,0,3),(147456,64,4),(180224,192,5),(212992,64,6),(245760,0,7)):
        add(time,0x27,mode);add(time,0xb2,56|algorithm)
    add(114688,0xad,63);add(115200,0xaa,34);add(131072,0xa4,17);add(131584,0xa2,65)
    add(163840,0x28,178);add(196608,0x28,242)
    for ch in range(3):add(262144,0x28,ch)
    events.sort(key=lambda event:event["t"])
    return {"id":"synthetic_ch3_modes_shared_latches_keys","duration_clocks":327680,"events":events}


def compare_synthetic(reference, rendered):
    BASE.require(len(reference)==len(rendered),"Synthetic native length mismatch")
    for (kind,clock,value),(time,raw,dac) in zip(reference,rendered):
        BASE.require(kind=="N" and clock==time and value==dac,"Synthetic native FB/quiet/rekey waveform differs")


def synthetic_native(executable,build,sigma,env,case=None,stem="feedback-native",coverage="feedback"):
    if case is None: case=synthetic_case()
    lines=[f'{case["duration_clocks"]} {len(case["events"])}']
    lines += [f'{e["t"]} {e["register"]} {e["value"]}' for e in case["events"]]
    data=("\n".join(lines)+"\n").encode("ascii")
    (build/f"{stem}-input.txt").write_bytes(data)
    original=subprocess.run([str(executable),"--native"],input=data,capture_output=True,check=True,cwd=ROOT,env=env,timeout=45).stdout
    (build/f"{stem}-oracle.txt").write_bytes(original)
    program=native_program(case,0,mix=True)
    path=build/f"{stem}.fs";path.write_text(program,encoding="utf-8",newline="\n")
    actual=subprocess.run([sigma,str(path)],capture_output=True,check=True,cwd=ROOT,env=env,timeout=45).stdout
    (build/f"{stem}-forth.txt").write_bytes(actual)
    reference=rows(original)
    rendered=[tuple(map(int,line.split())) for line in actual.decode("ascii").splitlines()]
    BASE.require(len(reference)==len(rendered)==case["duration_clocks"]//4,"Wrong synthetic native length")
    compare_synthetic(reference,rendered)
    quiet=(100000,131000) if coverage=="feedback" else (300000,327680)
    active=((132000,150000),(165000,180000)) if coverage=="feedback" else ((40000,60000),(70000,90000),(150000,160000),(200000,210000))
    BASE.require(not any(value for kind,clock,value in reference if quiet[0]<=clock<quiet[1]),"Synthetic quiet window was not quiet")
    for start,end in active: BASE.require(any(value for kind,clock,value in reference if start<=clock<end),"Synthetic active window stayed silent")
    mutation=rendered.copy();n=next(i for i,row in enumerate(rendered) if row[2]);time,raw,dac=mutation[n];mutation[n]=(time,raw,dac+1)
    shifted=[(time,raw,rendered[(i+1)%len(rendered)][2]) for i,(time,raw,dac) in enumerate(rendered)]
    for negative in (mutation,shifted):
        try: compare_synthetic(reference,negative)
        except ValueError: pass
        else: raise ValueError("Synthetic PCM mutation/shift accepted")
    pcm=b"".join(struct.pack("<4i",dac,0,0,0) for time,raw,dac in rendered)
    (build/f"{stem}.s32le").write_bytes(pcm)
    return {"case_id":case["id"],"frames":len(rendered),"input_sha256":digest(data),"program_sha256":digest(path.read_bytes()),
            "oracle_text_sha256":digest(original),"forth_text_sha256":digest(actual),"pcm_sha256":digest(pcm),
            "negative_mutations_rejected":2,"quiet_window_clocks":list(quiet),"comparison":"real ym2203.generate; three-channel sum; DAC post-output; native72/hold4; quiet optimization included",
            "raw_sum_min":min(row[1] for row in rendered),"raw_sum_max":max(row[1] for row in rendered),"clock_offset":0,"integer_tolerance":0}


def native_program(case, slot, channel=0, mix=False):
    source = (ROOT / "src/audio/fm-channel.fs").as_posix()
    text = f"INCLUDE {source}\nALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS DECIMAL\n"
    text += 'CREATE OP-REF-CTX /FM ALLOT CREATE OP-REF-SNAPSHOT /FM ALLOT OP-REF-CTX FM-RESET VARIABLE OP-REF-NEXT-EVENT VARIABLE OP-REF-HELD\n'
    text += 'CREATE OP-REF-EVENTS\n'
    for event in case["events"]:
        text += f" {event['t']} , {event['value']} , {event['register']} ,\n"
    text += f': OP-REF-APPLY {{ time | entry -- }} BEGIN OP-REF-NEXT-EVENT @ {len(case["events"])} < WHILE OP-REF-NEXT-EVENT @ 3 * CELLS OP-REF-EVENTS + TO entry entry @ time > IF EXIT THEN entry @ time < IF -8911 THROW THEN entry CELL+ @ entry 2 CELLS + @ OP-REF-CTX FM-WRITE 1 OP-REF-NEXT-EVENT +! REPEAT ;\n'
    text += ': OP-REF-PURE ( -- ) OP-REF-CTX /FM OP-REF-SNAPSHOT /FM COMPARE IF -8910 THROW THEN ;\n'
    take='0 OP-REF-HELD ! 3 0 DO I OP-REF-CTX FM-CHANNEL-SAMPLE OP-REF-HELD +! LOOP' if mix else f'{channel} OP-REF-CTX FM-CHANNEL-SAMPLE OP-REF-HELD !'
    text += f': OP-REF-RUN ( -- ) 0 OP-REF-NEXT-EVENT ! 0 OP-REF-HELD ! {case["duration_clocks"]} 0 DO I OP-REF-APPLY I 72 MOD 0= IF OP-REF-CTX FM-CHANNEL-CLOCK OP-REF-CTX OP-REF-SNAPSHOT /FM MOVE {take} OP-REF-PURE OP-REF-CTX FM-CHANNEL-CAPTURE-ALL THEN I . OP-REF-HELD @ . OP-REF-HELD @ FM-DAC-ROUNDTRIP . CR 4 +LOOP ;\nOP-REF-RUN BYE\n'
    return text


def ch3_cases(directory,build,sigma,env):
    directory=BASE.work_path(directory);suite_path=ROOT/"tests/audio/fm-ch3-cases.json";suite=BASE.load_json(suite_path)
    CH3.verify_configuration(suite)
    manifest_path=directory/"render-manifest.json";manifest=BASE.load_json(manifest_path)
    BASE.require(manifest.get("reference_revision")==SHA,"Wrong CH3 manifest")
    entries={entry["case_id"]:entry for entry in manifest["cases"]}
    BASE.require(len(entries)==len(manifest["cases"]),"Duplicate CH3 case")
    reports=[];signals={}
    for case in suite["cases"]:
        samples,logs=BASE.verify_case(directory,entries[case["id"]],suite_path,suite,case);FM.verify_fm_case(case,samples,logs)
        program=native_program(case,0,channel=2)
        path=build/(case["id"]+".fs");path.write_text(program,encoding="utf-8",newline="\n")
        output=subprocess.run([sigma,str(path)],capture_output=True,check=True,cwd=ROOT,env=env,timeout=45).stdout
        (build/(case["id"]+".txt")).write_bytes(output)
        values=[tuple(map(int,line.split())) for line in output.decode("ascii").splitlines()]
        BASE.require(len(values)==65536 and all(time==n*4 for n,(time,raw,dac) in enumerate(values)),"Wrong CH3 frame/timestamp")
        pcm=b"".join(struct.pack("<4i",dac,0,0,0) for time,raw,dac in values)
        expected=(directory/case["id"]/"samples.s32le").read_bytes();FM.compare_pcm(expected,pcm,case["id"])
        (build/(case["id"]+".s32le")).write_bytes(pcm);signals[case["id"]]=[dac for time,raw,dac in values]
        reports.append({"case_id":case["id"],"frames":len(values),"reference_pcm_sha256":digest(expected),"forth_pcm_sha256":digest(pcm),"program_sha256":digest(path.read_bytes()),"text_sha256":digest(output),"reference_metadata_sha256":entries[case["id"]]["metadata_sha256"]})
    metrics=CH3.check_mapping(signals);swaps=CH3.reject_special_swaps(signals)
    return {"suite_sha256":digest(suite_path.read_bytes()),"reference_manifest_sha256":digest(manifest_path.read_bytes()),"cases":reports,"mapping_metrics":metrics,"wrong_special_operator_swaps_rejected":swaps}


def native_cases(directory, build, sigma, env):
    directory = BASE.work_path(directory)
    suite_path = ROOT / "tests/audio/fm-cases.json"
    suite = BASE.load_json(suite_path)
    required = {"format_version": 1, "device": "ym2203", "reference_revision": SHA, "clock_hz": 3993600,
                "time_unit": "input_clock", "fidelity": "OPN_FIDELITY_MAX", "sample_step_clocks": 4,
                "initial_prescale": 6, "reset_each_case": True}
    BASE.require(all(type(suite.get(key)) is type(value) and suite.get(key) == value for key, value in required.items()), "Wrong channel suite header")
    manifest_path = directory / "render-manifest.json"
    manifest = BASE.load_json(manifest_path)
    BASE.require(manifest.get("reference_revision") == SHA, "Wrong reference manifest")
    entries = {}
    for entry in manifest["cases"]:
        BASE.validate_case_id(entry.get("case_id"))
        BASE.require(entry["case_id"] not in entries, "Duplicate reference case")
        entries[entry["case_id"]] = entry
    reports = []
    ids=[f"fm_algorithm_{number}" for number in range(8)]+["fm_feedback_0_3_7","fm_frequency_block_multiple","fm_detune_zero_positive_negative"]
    for slot,case_id in enumerate(ids):
        case = next(c for c in suite["cases"] if c["id"] == case_id)
        validate=(lambda item: algorithm_case(item,slot)) if slot<8 else feedback_case
        validate(case)
        negative_patch = []
        for register in (0xb0,0x40,0x28):
            altered = json.loads(json.dumps(case))
            event = next(e for e in altered["events"] if e["register"] == register)
            event["value"] ^= 0x10 if register==0x28 else 1
            try:
                validate(altered)
            except ValueError:
                negative_patch.append(register)
            else:
                raise ValueError("Unsupported channel patch mutation accepted")
        samples, logs = BASE.verify_case(directory, entries[case["id"]], suite_path, suite, case)
        FM.verify_fm_case(case, samples, logs)
        expected = (directory / case["id"] / "samples.s32le").read_bytes()
        program = build / (case["id"] + ".fs")
        program.write_text(native_program(case, slot), encoding="utf-8", newline="\n")
        output = subprocess.run([sigma, str(program)], cwd=ROOT, env=env, check=True, capture_output=True, timeout=45).stdout
        (build / (case["id"] + ".txt")).write_bytes(output)
        lines = output.decode("ascii").splitlines()
        BASE.require(len(lines) == case["duration_clocks"] // 4, "Wrong Forth frame count")
        pcm = bytearray()
        raw = []
        dac = []
        for number, line in enumerate(lines):
            fields = line.split()
            BASE.require(len(fields) == 3, "Malformed Forth native output")
            clock, operator, converted = map(int, fields)
            BASE.require(clock == number * 4 and -32768 <= operator <= 32767, "Wrong Forth native timestamp/range")
            raw.append(operator)
            dac.append(converted)
            pcm.extend(struct.pack("<4i", converted, 0, 0, 0))
        BASE.require(all(raw[n] == raw[n-1] and dac[n] == dac[n-1] for n in range(1,len(raw)) if n % 18), "Forth hold changed between native updates")
        FM.compare_pcm(expected, bytes(pcm), case["id"])
        (build / (case["id"] + ".s32le")).write_bytes(pcm)
        # A single native PCM integer change and a one-frame temporal shift must fail.
        altered = bytearray(pcm)
        offset = next(n*16 for n, value in enumerate(dac) if value)
        struct.pack_into("<i", altered, offset, struct.unpack_from("<i", altered, offset)[0] + 1)
        for negative in (bytes(altered), bytes(pcm[16:] + pcm[:16])):
            try:
                FM.compare_pcm(expected, negative, "negative")
            except ValueError:
                pass
            else:
                raise ValueError("PCM mutation/one-frame shift accepted")
        reports.append({"case_id": case["id"], "frames": len(raw), "first_clock": 0, "sample_step_clocks": 4,
                        "native_step_clocks": 72, "raw_channel_sha256": digest(json.dumps(raw).encode("ascii")),
                        "forth_pcm_sha256": digest(bytes(pcm)), "reference_pcm_sha256": digest(expected),
                        "program_sha256": digest(program.read_bytes()), "text_sha256": digest(output),
                        "reference_metadata_sha256": entries[case["id"]]["metadata_sha256"],
                        "negative_pcm_mutations_rejected": 2, "negative_patch_mutations_rejected": len(negative_patch), "normalization": False, "clock_offset": 0})
    return {"suite_sha256": digest(suite_path.read_bytes()), "reference_manifest_sha256": digest(manifest_path.read_bytes()),
            "cases": reports}


def rows(data):
    result = []
    for line in data.decode("ascii").splitlines():
        match = re.fullmatch(r"([RTCASPBFHJIVKNDML])\s+(-?\d+)\s+(-?\d+)\s*", line)
        if not match:
            raise ValueError(f"Unexpected output line: {line!r}")
        result.append((match[1], int(match[2]), int(match[3])))
    return result


def compare(expected, actual):
    if len(expected) != len(actual):
        raise ValueError(f"Result length differs: {len(expected)} vs {len(actual)}")
    for index, (left, right) in enumerate(zip(expected, actual)):
        if left != right:
            raise ValueError(f"Row {index} differs: oracle {left}, Forth {right}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sigma", required=True, help="Forth Sigma executable")
    parser.add_argument("--zig", default="zig", help="Zig C++14 compiler executable")
    parser.add_argument("--reference-dir", type=Path, default=ROOT / ".work/audio-main-check", help="Existing algorithm/feedback/frequency FM reference below .work")
    parser.add_argument("--ch3-reference-dir",type=Path,default=ROOT/".work/ch3-reference",help="Four isolated CH3 reference cases below .work")
    args = parser.parse_args()
    zig, sigma = shutil.which(args.zig), shutil.which(args.sigma)
    if zig is None or sigma is None:
        parser.error("Both --sigma and --zig executables must exist")
    build = ROOT / ".work/fm-channel"
    build.mkdir(parents=True, exist_ok=True)
    if not build.resolve().is_relative_to((ROOT / ".work").resolve()):
        parser.error("Build directory leaves .work")
    env = os.environ.copy()
    for key, directory in {"ZIG_GLOBAL_CACHE_DIR": build / "cache-global",
                           "ZIG_LOCAL_CACHE_DIR": build / "cache-local",
                           "TEMP": build / "tmp", "TMP": build / "tmp", "TMPDIR": build / "tmp"}.items():
        directory.mkdir(exist_ok=True)
        env[key] = str(directory)
    subprocess.run([sys.executable, str(ROOT / "scripts/snapshot-ymfm.py"), "--verify"], check=True, cwd=ROOT)
    executable = build / ("channel.exe" if os.name == "nt" else "channel")
    command = [zig, "c++", "-std=c++14", "-O2", "-I", str(ROOT / "vendor/ymfm/src"),
               str(ROOT / "tests/audio/reference/channel.cpp"), str(ROOT / "vendor/ymfm/src/ymfm_ssg.cpp"),
               str(ROOT / "vendor/ymfm/src/ymfm_adpcm.cpp"), "-o", str(executable)]
    print("Building verification-only C++ oracle", flush=True)
    subprocess.run(command, check=True, cwd=ROOT, env=env, timeout=240)
    program = build / "dump.fs"
    program.write_text(forth_program(), encoding="utf-8", newline="\n")
    oracle = subprocess.run([str(executable)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    actual = subprocess.run([sigma, str(program)], check=True, capture_output=True, cwd=ROOT, env=env, timeout=45).stdout
    (build / "oracle.txt").write_bytes(oracle)
    (build / "forth.txt").write_bytes(actual)
    expected, observed = rows(oracle), rows(actual)
    if digest(json.dumps(expected[:450992], separators=(",", ":")).encode("ascii")) != "61044e5ac010f4713f6d2417bb8b4de49a5097d62c68f7096bfac90829a60e69":
        raise ValueError("Original algorithm0..3 scalar prefix changed")
    if digest(json.dumps(expected[:1346557], separators=(",", ":")).encode("ascii")) != "9a2f6b59e1d82507f3e3153b895bb614f87329b51721e9d0b3b266773a8e712b":
        raise ValueError("Original algorithm0..7 scalar prefix changed")
    if digest(json.dumps(expected[:2010109], separators=(",", ":")).encode("ascii")) != "3037256b82a13b7ff43de7d69107f5e16a7b5cd608c8bda831b105381955be90":
        raise ValueError("Previous feedback/frequency scalar prefix changed")
    compare(expected, observed)
    # A mutation must fail at an interior table value, not just at an endpoint.
    for index in (123, 100000, 450989, 450992 + 250000, 1346557 + 10000, 2010109 + 10000):
        negative = observed.copy()
        kind, value, result = negative[index]
        negative[index] = (kind, value, result + 1)
        try:
            compare(expected, negative)
        except ValueError:
            pass
        else:
            raise ValueError("Negative mutation was not rejected")
    canonical = json.dumps(observed, separators=(",", ":")).encode("ascii")
    report = {"reference_revision": SHA, "rows_exact": len(observed), "static_routing_rows": 887760, "feedback_static_rows": 221184, "feedback_history_rows": 442368, "ch3_mode_trace_rows": 573440, "ch3_positive_modes": [0,64,192], "csm_auto_key_checked": False,
              "negative_mutations_rejected": 6, "integer_tolerance": 0,
              "compiler": zig, "compiler_version": subprocess.check_output([zig, "version"], env=env, text=True).strip(),
              "command": command, "sigma": sigma, "sigma_sha256": digest(Path(sigma).read_bytes()),
              "sigma_version": subprocess.check_output([sigma, "--version"], env=env, text=True).strip(), "oracle_sha256": digest(oracle), "forth_sha256": digest(actual),
              "canonical_results_sha256": digest(canonical),
              "inputs_sha256": {str(path.relative_to(ROOT)): digest(path.read_bytes()) for path in
                  [ROOT / "vendor/ymfm/manifest.json", ROOT / "src/audio/fm-channel.fs", ROOT / "src/audio/fm-operator.fs", ROOT / "src/audio/fm-state.fs", ROOT / "src/audio/fm-phase.fs", ROOT / "src/audio/fm-envelope.fs", ROOT / "src/audio/fm-tables.fs", ROOT / "tests/audio/reference/channel.cpp", program]}}
    report["native_channel_comparison"] = native_cases(args.reference_dir, build, sigma, env)
    report["synthetic_feedback_native"] = synthetic_native(executable, build, sigma, env)
    report["isolated_ch3_native"] = ch3_cases(args.ch3_reference_dir,build,sigma,env)
    report["synthetic_ch3_native"] = synthetic_native(executable,build,sigma,env,case=synthetic_ch3_case(),stem="ch3-native",coverage="ch3")
    (build / "result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"PASS {len(observed)} exact rows; channel routing/shift/clip/tick values; 6 negative mutations rejected")
    print("PASS eleven algorithm/FB/frequency reference cases, native72/hold4 integer exact; 22 PCM and 33 patch negative cases rejected")
    print("PASS synthetic real ym2203: 81920 frames, 3ch FB/quiet/rekey exact; 2 mutation/shift negatives rejected")
    print("PASS isolated CH3: 4 x65536 frames exact, theoretical per-slot periods and 3 wrong swaps rejected")
    print("PASS CH3 normal/40/C0 modes: real ym2203 81920 frames exact; latches/KEY/ALG transitions; 2 negatives")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"FM channel verification failed: {error}", file=sys.stderr)
        raise SystemExit(1)
