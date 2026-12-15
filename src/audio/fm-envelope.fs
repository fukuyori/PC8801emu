\ BSD 3-Clause License
\
\ Copyright (c) 2021, Aaron Giles
\ All rights reserved.
\
\ Redistribution and use in source and binary forms, with or without
\ modification, are permitted provided that the following conditions are met:
\
\ 1. Redistributions of source code must retain the above copyright notice, this
\    list of conditions and the following disclaimer.
\
\ 2. Redistributions in binary form must reproduce the above copyright notice,
\    this list of conditions and the following disclaimer in the documentation
\    and/or other materials provided with the distribution.
\
\ 3. Neither the name of the copyright holder nor the names of its
\    contributors may be used to endorse or promote products derived from
\    this software without specific prior written permission.
\
\ THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
\ AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
\ IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
\ DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
\ FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
\ DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
\ SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
\ CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
\ OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
\ OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
\ Attack/decay/sustain/release OPN EG semantics translated from fixed ymfm; see FM_ENVELOPE.md.
\ Independent Forth API and validation: project MIT.
[UNDEFINED] PC88-FM-PHASE [IF] INCLUDE ./fm-phase.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FM-ENVELOPE
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE DEFINITIONS
-8903 CONSTANT FM-EG-ARGUMENT-ERROR
-8904 CONSTANT FM-EG-UNSUPPORTED-ERROR
CREATE FM-EG-INCREMENT-TABLE
 0 , 0 , 269488144 , 269488144 ,
 269488144 , 269488144 , 286265616 , 286265616 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 269488144 , 269553680 , 286265616 , 286331152 ,
 286331153 , 554770705 , 555819297 , 572596769 ,
 572662306 , 1109541410 , 1111638594 , 1145193538 ,
 1145324612 , 2219082820 , 2223277188 , 2290387076 ,
 2290649224 , 2290649224 , 2290649224 , 2290649224 ,
: FM-EG-ATTEN@ ( ch slot fm -- attenuation ) FM-OPERATOR FM-OP-EG-ATTEN + @ ;
: FM-EG-STAGE@ ( ch slot fm -- stage ) FM-OPERATOR FM-OP-EG-STAGE + @ ;
: FM-EG-KEY@ ( ch slot fm -- key ) FM-OPERATOR FM-OP-EG-KEY + @ ;
: FM-EG-COUNTER@ ( fm -- counter ) FM-EG-COUNTER + @ ;
: FM-EG-EFFECTIVE-RATE { raw ksr -- rate }
 raw 0 64 WITHIN ksr 0 32 WITHIN AND 0= IF FM-EG-ARGUMENT-ERROR THROW THEN
 raw 0= IF 0 ELSE raw ksr + 63 MIN THEN ;
: FM-EG-ATTACK-RATE@ { ch slot fm -- rate }
 ch slot fm FM-AR@ 2* ch slot fm FM-OP-FREQ@ FM-FREQ-KEYCODE
 ch slot fm FM-KSR@ 3 XOR RSHIFT FM-EG-EFFECTIVE-RATE ;
: FM-EG-DECAY-RATE@ { ch slot fm -- rate }
 ch slot fm FM-D1R@ 2* ch slot fm FM-OP-FREQ@ FM-FREQ-KEYCODE
 ch slot fm FM-KSR@ 3 XOR RSHIFT FM-EG-EFFECTIVE-RATE ;
: FM-EG-SUSTAIN-RATE@ { ch slot fm -- rate }
 ch slot fm FM-D2R@ 2* ch slot fm FM-OP-FREQ@ FM-FREQ-KEYCODE
 ch slot fm FM-KSR@ 3 XOR RSHIFT FM-EG-EFFECTIVE-RATE ;
: FM-EG-RELEASE-RATE@ { ch slot fm -- rate }
 ch slot fm FM-RR@ 4 * 2 + ch slot fm FM-OP-FREQ@ FM-FREQ-KEYCODE
 ch slot fm FM-KSR@ 3 XOR RSHIFT FM-EG-EFFECTIVE-RATE ;
: FM-EG-SUSTAIN-LEVEL@ ( ch slot fm -- attenuation )
 FM-SL@ DUP 15 = IF DROP 31 THEN 5 LSHIFT ;
: FM-EG-INCREMENT@ { rate index -- increment }
 rate 0 64 WITHIN index 0 8 WITHIN AND 0= IF FM-EG-ARGUMENT-ERROR THROW THEN
 rate CELLS FM-EG-INCREMENT-TABLE + @ index 4 * RSHIFT 15 AND ;
: FM-EG-NEXT-COUNTER ( counter -- next )
 DUP 0 4294967296 WITHIN 0= IF FM-EG-ARGUMENT-ERROR THROW THEN
 1+ 4294967295 AND DUP 3 AND 3 = IF 1+ 4294967295 AND THEN ;
: FM-EG-VALIDATE-OP { ch slot fm -- }
 ch slot fm FM-OPERATOR DROP ;
: FM-EG-VALIDATE { fm -- }
 3 0 DO 4 0 DO J I fm FM-EG-VALIDATE-OP LOOP LOOP ;
\ SSG-EG cycle and effective attenuation primitives.
\ Translated from the same fixed ymfm clock_ssg_eg_state/envelope_attenuation.
: FM-SSG-ATTEN@ { ch slot fm | attenuation -- effective }
 ch slot fm FM-EG-ATTEN@ TO attenuation
 ch slot fm FM-OPERATOR FM-OP-EG-INVERT + @
 IF 512 attenuation - 1023 AND ELSE attenuation THEN ;
: FM-SSG-LINEAR { attenuation increment enabled -- next }
 attenuation 0 1024 WITHIN increment 0 17 WITHIN AND 0=
 IF FM-EG-ARGUMENT-ERROR THROW THEN
 enabled IF attenuation 512 >= IF attenuation EXIT THEN increment 4 * TO increment THEN
 attenuation increment + 1023 MIN ;
: FM-SSG-CYCLE { ch slot fm | operator attenuation mode stage restart -- restart }
 ch slot fm FM-OPERATOR TO operator
 ch slot fm FM-SSG-EG-ENABLE? 0= IF 0 operator FM-OP-EG-INVERT + ! FALSE EXIT THEN
 operator FM-OP-EG-ATTEN + @ TO attenuation
 attenuation 512 AND 0= IF FALSE EXIT THEN
 ch slot fm FM-SSG-EG-MODE@ TO mode operator FM-OP-EG-STAGE + @ TO stage FALSE TO restart
 mode 1 AND IF
  mode 2 RSHIFT mode 1 RSHIFT XOR 1 AND operator FM-OP-EG-INVERT + !
  stage FM-EG-ATTACK <> IF
   operator FM-OP-EG-INVERT + @ IF 512 ELSE 1023 THEN operator FM-OP-EG-ATTEN + !
  THEN
 ELSE
  operator FM-OP-EG-INVERT + DUP @ mode 1 RSHIFT 1 AND XOR SWAP !
  stage FM-EG-DECAY = stage FM-EG-SUSTAIN = OR TO restart
  mode 2 AND 0= IF ch slot fm FM-PHASE-RESET THEN
 THEN
 stage FM-EG-RELEASE = IF 1023 operator FM-OP-EG-ATTEN + ! THEN restart ;
: FM-EG-START-ATTACK { restart ch slot fm | operator -- }
 ch slot fm FM-OPERATOR TO operator
 operator FM-OP-EG-STAGE + @ FM-EG-ATTACK = IF EXIT THEN
 FM-EG-ATTACK operator FM-OP-EG-STAGE + !
 restart 0= IF
  ch slot fm FM-SSG-EG-ENABLE? ch slot fm FM-SSG-EG-MODE@ 4 AND 0<> AND 1 AND
  operator FM-OP-EG-INVERT + ! ch slot fm FM-PHASE-RESET
 THEN
 ch slot fm FM-EG-ATTACK-RATE@ 62 >= IF 0 operator FM-OP-EG-ATTEN + ! THEN ;
: FM-EG-KEY-EDGE { key ch slot fm | operator -- }
 ch slot fm FM-OPERATOR TO operator
 key operator FM-OP-EG-KEY + @ = IF EXIT THEN
 key operator FM-OP-EG-KEY + !
 key IF
  FALSE ch slot fm FM-EG-START-ATTACK
 ELSE
  operator FM-OP-EG-STAGE + @ FM-EG-RELEASE < IF
   FM-EG-RELEASE operator FM-OP-EG-STAGE + !
   operator FM-OP-EG-INVERT + @ IF
    512 operator FM-OP-EG-ATTEN + @ - 1023 AND operator FM-OP-EG-ATTEN + !
    0 operator FM-OP-EG-INVERT + !
   THEN
  THEN
 THEN ;
: FM-EG-PREPARE-OP { ch slot fm | key -- }
 ch slot fm FM-EG-VALIDATE-OP
 ch slot fm FM-KEY@ 0<> ch slot fm FM-CSM-LIVE@ 0<> OR 1 AND TO key
 key ch slot fm FM-EG-KEY-EDGE
 0 ch slot fm FM-OPERATOR FM-OP-CSM-LIVE + ! ;
: FM-EG-PREPARE { fm -- }
 fm FM-EG-VALIDATE 3 0 DO 4 0 DO J I fm FM-EG-PREPARE-OP LOOP LOOP ;
: FM-EG-OP-CLOCK { counter ch slot fm | operator stage rate shift scaled increment attenuation -- }
 counter 0 4294967296 WITHIN 0= IF FM-EG-ARGUMENT-ERROR THROW THEN
 ch slot fm FM-EG-VALIDATE-OP
 ch slot fm FM-SSG-CYCLE IF TRUE ch slot fm FM-EG-START-ATTACK THEN
 counter 3 AND IF EXIT THEN
 ch slot fm FM-OPERATOR TO operator
 operator FM-OP-EG-STAGE + @ TO stage operator FM-OP-EG-ATTEN + @ TO attenuation
 stage FM-EG-ATTACK = attenuation 0= AND IF FM-EG-DECAY TO stage THEN
 stage FM-EG-DECAY = IF
  attenuation ch slot fm FM-EG-SUSTAIN-LEVEL@ >= IF FM-EG-SUSTAIN TO stage THEN
 THEN
 stage operator FM-OP-EG-STAGE + !
 stage FM-EG-ATTACK = IF ch slot fm FM-EG-ATTACK-RATE@ TO rate
 ELSE stage FM-EG-DECAY = IF ch slot fm FM-EG-DECAY-RATE@ TO rate
 ELSE stage FM-EG-SUSTAIN = IF ch slot fm FM-EG-SUSTAIN-RATE@ TO rate
 ELSE stage FM-EG-RELEASE = IF ch slot fm FM-EG-RELEASE-RATE@ TO rate
 ELSE EXIT THEN THEN THEN THEN
 stage FM-EG-ATTACK = rate 62 >= AND IF EXIT THEN
 rate 2 RSHIFT TO shift
 counter 2 RSHIFT shift LSHIFT 4294967295 AND TO scaled
 scaled 2047 AND IF EXIT THEN
 rate scaled shift 11 MAX RSHIFT 7 AND FM-EG-INCREMENT@ TO increment
 stage FM-EG-ATTACK = IF
  attenuation attenuation 1+ increment * 15 + 4 RSHIFT -
 ELSE attenuation increment ch slot fm FM-SSG-EG-ENABLE? FM-SSG-LINEAR THEN
 operator FM-OP-EG-ATTEN + ! ;
: FM-EG-CLOCK { fm | counter -- }
 fm FM-EG-VALIDATE fm FM-EG-COUNTER@ FM-EG-NEXT-COUNTER TO counter
 counter fm FM-EG-COUNTER + !
 3 0 DO 4 0 DO counter J I fm FM-EG-OP-CLOCK LOOP LOOP ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
