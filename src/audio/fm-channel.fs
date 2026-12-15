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
\ OPN output_4op algorithms0..7, FB0, translated from fixed ymfm.
\ Independent caller-owned pure API: project MIT; see FM_CHANNEL.md.
[UNDEFINED] PC88-FM-OPERATOR [IF] INCLUDE ./fm-operator.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FM-CHANNEL
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL DEFINITIONS
-8905 CONSTANT FM-CHANNEL-UNSUPPORTED-ERROR
-8906 CONSTANT FM-CHANNEL-ARGUMENT-ERROR
: FM-CHANNEL-VALIDATE { ch fm -- }
 ch fm FM-FEEDBACK@ 0<>
 39 fm FM-REG@ 192 AND 128 = OR IF FM-CHANNEL-UNSUPPORTED-ERROR THROW THEN
 4 0 DO ch I fm FM-EG-VALIDATE-OP LOOP ;
: FM-CHANNEL-MOD-PHASE ( phase modulation -- phase ) 1 FM-FLOOR-SHIFT + ;
: FM-CHANNEL-MOD-SAMPLE { modulation ch slot fm -- sample }
 ch slot fm FM-PHASE-INDEX@ modulation FM-CHANNEL-MOD-PHASE ch slot fm FM-OPERATOR-SAMPLE ;
: FM-CHANNEL-ROUTE { ch fm | algorithm a b c d -- a b c d }
 ch fm FM-CHANNEL-VALIDATE ch fm FM-ALGORITHM@ TO algorithm
 ch 0 fm FM-OPERATOR-OUTPUT TO a
 algorithm CASE
 0 OF a ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      b ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      c ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 1 OF 0 ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      a b + ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      c ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 2 OF 0 ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      b ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      a c + ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 3 OF a ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      0 ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      b c + ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 4 OF a ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      0 ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      c ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 5 OF a ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      a ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      a ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 6 OF a ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      0 ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      0 ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 7 OF 0 ch 1 fm FM-CHANNEL-MOD-SAMPLE TO b
      0 ch 2 fm FM-CHANNEL-MOD-SAMPLE TO c
      0 ch 3 fm FM-CHANNEL-MOD-SAMPLE TO d ENDOF
 ENDCASE a b c d ;
: FM-CHANNEL-CLIP { value clipmax -- clamped }
 value clipmax NEGATE 1- MAX clipmax MIN ;
: FM-CHANNEL-OUTPUT { rshift clipmax ch fm | algorithm a b c result -- raw }
 rshift 0 32 WITHIN clipmax 0 32768 WITHIN AND 0= IF FM-CHANNEL-ARGUMENT-ERROR THROW THEN
 ch fm FM-CHANNEL-ROUTE TO result TO c TO b TO a
 ch fm FM-ALGORITHM@ TO algorithm result rshift FM-FLOOR-SHIFT TO result
 algorithm 7 = IF result a rshift FM-FLOOR-SHIFT + clipmax FM-CHANNEL-CLIP TO result THEN
 algorithm 4 >= IF result b rshift FM-FLOOR-SHIFT + clipmax FM-CHANNEL-CLIP TO result THEN
 algorithm 5 >= IF result c rshift FM-FLOOR-SHIFT + clipmax FM-CHANNEL-CLIP TO result THEN
 result ;
: FM-CHANNEL-RAW { ch fm -- raw } 0 32767 ch fm FM-CHANNEL-OUTPUT ;
: FM-CHANNEL-SAMPLE ( ch fm -- raw ) FM-CHANNEL-RAW ;
: FM-CHANNEL-CLOCK { fm -- }
 3 0 DO I fm FM-CHANNEL-VALIDATE LOOP fm FM-OPERATOR-CLOCK ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
