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
\ YM2203 non-LFO phase semantics translated from fixed ymfm; see FM_PHASE.md.
\ Independent caller-owned API and validation: project MIT.
[UNDEFINED] PC88-FM [IF] INCLUDE ./fm-state.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FM-PHASE
ALSO PC88-FM ALSO PC88-FM-PHASE DEFINITIONS
-8902 CONSTANT FM-PHASE-ARGUMENT-ERROR
CREATE FM-DETUNE-TABLE
 0 , 0 , 1 , 2 , 0 , 0 , 1 , 2 ,
 0 , 0 , 1 , 2 , 0 , 0 , 1 , 2 ,
 0 , 1 , 2 , 2 , 0 , 1 , 2 , 3 ,
 0 , 1 , 2 , 3 , 0 , 1 , 2 , 3 ,
 0 , 1 , 2 , 4 , 0 , 1 , 3 , 4 ,
 0 , 1 , 3 , 4 , 0 , 1 , 3 , 5 ,
 0 , 2 , 4 , 5 , 0 , 2 , 4 , 6 ,
 0 , 2 , 4 , 6 , 0 , 2 , 5 , 7 ,
 0 , 2 , 5 , 8 , 0 , 3 , 6 , 8 ,
 0 , 3 , 6 , 9 , 0 , 3 , 7 , 10 ,
 0 , 4 , 8 , 11 , 0 , 4 , 8 , 12 ,
 0 , 4 , 9 , 13 , 0 , 5 , 10 , 14 ,
 0 , 5 , 11 , 16 , 0 , 6 , 12 , 17 ,
 0 , 6 , 13 , 19 , 0 , 7 , 14 , 20 ,
 0 , 8 , 16 , 22 , 0 , 8 , 16 , 22 ,
 0 , 8 , 16 , 22 , 0 , 8 , 16 , 22 ,
: FM-FREQ-KEYCODE ( packed -- keycode )
 DUP 0 16384 WITHIN 0= IF FM-PHASE-ARGUMENT-ERROR THROW THEN
 DUP 10 RSHIFT 15 AND 2* SWAP 7 RSHIFT 15 AND
 65152 SWAP RSHIFT 1 AND OR ;
: FM-DETUNE { dt keycode | value -- adjustment }
 dt 0 8 WITHIN keycode 0 32 WITHIN AND 0= IF FM-PHASE-ARGUMENT-ERROR THROW THEN
 keycode 4 * dt 3 AND + CELLS FM-DETUNE-TABLE + @ TO value
 dt 4 AND IF value NEGATE ELSE value THEN ;
: FM-FREQ-STEP { packed dt multiple | adjustment -- step }
 multiple 0 16 WITHIN 0= IF FM-PHASE-ARGUMENT-ERROR THROW THEN
 dt packed FM-FREQ-KEYCODE FM-DETUNE TO adjustment
 packed 2047 AND 2* packed 11 RSHIFT LSHIFT 2 RSHIFT
 adjustment + 131071 AND
 multiple DUP 0= IF DROP 1 ELSE 2* THEN * 1 RSHIFT ;
: FM-PHASE-STEP@ { ch slot fm -- step }
 ch slot fm FM-OP-FREQ@ ch slot fm FM-DT@ ch slot fm FM-MULTIPLE@ FM-FREQ-STEP ;
: FM-PHASE@ ( ch slot fm -- raw32 ) FM-OPERATOR FM-OP-PHASE + @ ;
: FM-PHASE! { raw ch slot fm -- }
 raw 0 4294967296 WITHIN 0= IF FM-PHASE-ARGUMENT-ERROR THROW THEN
 raw ch slot fm FM-OPERATOR FM-OP-PHASE + ! ;
: FM-PHASE-RESET { ch slot fm -- } 0 ch slot fm FM-PHASE! ;
: FM-PHASE-INDEX@ ( ch slot fm -- index ) FM-PHASE@ 10 RSHIFT 1023 AND ;
: FM-PHASE-CLOCK { ch slot fm -- }
 ch slot fm FM-PHASE@ ch slot fm FM-PHASE-STEP@ + 4294967295 AND
 ch slot fm FM-PHASE! ;
: FM-PHASE-CLOCK-ALL { fm -- }
 3 0 DO 4 0 DO J I fm FM-PHASE-CLOCK LOOP LOOP ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
