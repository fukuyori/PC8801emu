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
\ Register semantics translated from ymfm 7c14828549bcfc0fde5347aa32518eb25386d68b.
\ Independent caller-owned layout and API: project MIT. See THIRD_PARTY_NOTICES.md.
BASE @ DECIMAL
VOCABULARY PC88-FM
ALSO PC88-FM DEFINITIONS
-8900 CONSTANT FM-ARGUMENT-ERROR
256 CONSTANT FM-REGS-SIZE
256 CONSTANT FM-LATCHES
FM-LATCHES 2 CELLS + CONSTANT FM-EG-COUNTER
FM-EG-COUNTER CELL+ CONSTANT FM-PREPARE-COUNT
FM-PREPARE-COUNT CELL+ CONSTANT FM-MODIFIED
FM-MODIFIED CELL+ CONSTANT FM-CHANNELS
8 CELLS CONSTANT /FM-CHANNEL
FM-CHANNELS 3 /FM-CHANNEL * + CONSTANT FM-OPERATORS
16 CELLS CONSTANT /FM-OPERATOR
FM-OPERATORS 12 /FM-OPERATOR * + CONSTANT /FM
\ Channel cells: key mask, algorithm, feedback, FB older/newer/in/pending, one reserved.
3 CELLS CONSTANT FM-CH-FB-OLDER
4 CELLS CONSTANT FM-CH-FB-NEWER
5 CELLS CONSTANT FM-CH-FB-IN
6 CELLS CONSTANT FM-CH-FB-PENDING
\ Operator cells: normal key, phase, EG attenuation/stage/applied-key/invert/CSM-live, nine reserved.
1 CELLS CONSTANT FM-OP-PHASE
2 CELLS CONSTANT FM-OP-EG-ATTEN
3 CELLS CONSTANT FM-OP-EG-STAGE
4 CELLS CONSTANT FM-OP-EG-KEY
5 CELLS CONSTANT FM-OP-EG-INVERT
6 CELLS CONSTANT FM-OP-CSM-LIVE
1 CONSTANT FM-EG-ATTACK
2 CONSTANT FM-EG-DECAY
3 CONSTANT FM-EG-SUSTAIN
4 CONSTANT FM-EG-RELEASE
: FM-RESET { fm | operator -- }
 fm /FM ERASE 7 fm FM-MODIFIED + !
 12 0 DO fm FM-OPERATORS + I /FM-OPERATOR * + TO operator
  1023 operator FM-OP-EG-ATTEN + ! FM-EG-RELEASE operator FM-OP-EG-STAGE + !
 LOOP ;
: FM-WARM-RESET { fm | counter count -- }
 fm FM-EG-COUNTER + @ TO counter fm FM-PREPARE-COUNT + @ TO count
 fm FM-RESET counter fm FM-EG-COUNTER + ! count fm FM-PREPARE-COUNT + ! ;
: FM-CH-CHECK ( ch -- ch ) DUP 0 3 WITHIN 0= IF FM-ARGUMENT-ERROR THROW THEN ;
: FM-SLOT-CHECK ( slot -- slot ) DUP 0 4 WITHIN 0= IF FM-ARGUMENT-ERROR THROW THEN ;
: FM-BYTE-CHECK ( byte -- byte ) DUP 0 256 WITHIN 0= IF FM-ARGUMENT-ERROR THROW THEN ;
: FM-CHANNEL { ch fm -- addr } ch FM-CH-CHECK /FM-CHANNEL * fm FM-CHANNELS + + ;
: FM-OPERATOR { ch slot fm -- addr }
 ch FM-CH-CHECK 4 * slot FM-SLOT-CHECK + /FM-OPERATOR * fm FM-OPERATORS + + ;
: FM-OP-OFFSET { ch slot -- offset }
 ch FM-CH-CHECK slot FM-SLOT-CHECK
 DUP 1 AND 3 LSHIFT SWAP 2 AND 1 LSHIFT + + ;
: FM-REG@ { reg fm -- byte } reg FM-BYTE-CHECK fm + C@ ;
: FM-KEY-MASK@ ( ch fm -- mask ) FM-CHANNEL @ ;
: FM-KEY@ ( ch slot fm -- flag ) FM-OPERATOR @ ;
: FM-CSM-LIVE@ ( ch slot fm -- live ) FM-OPERATOR FM-OP-CSM-LIVE + @ ;
: FM-CSM-TIMER-EXPIRED { timer fm -- }
 timer 0 2 WITHIN 0= IF FM-ARGUMENT-ERROR THROW THEN
 timer 0<> IF EXIT THEN
 39 fm FM-REG@ 192 AND 128 <> IF EXIT THEN
 4 0 DO 1 2 I fm FM-OPERATOR FM-OP-CSM-LIVE + ! LOOP
 4 fm FM-MODIFIED + DUP @ ROT OR SWAP ! ;
: FM-ALGORITHM@ ( ch fm -- algorithm ) FM-CHANNEL CELL+ @ ;
: FM-FEEDBACK@ ( ch fm -- feedback ) FM-CHANNEL 2 CELLS + @ ;
: FM-KEY-WRITE { value fm | ch mask -- }
 value 3 AND TO ch ch 3 = IF EXIT THEN
 value 4 RSHIFT 15 AND TO mask mask ch fm FM-CHANNEL !
 4 0 DO mask 1 I LSHIFT AND 0<> ch I fm FM-OPERATOR ! LOOP ;
: FM-WRITE { value reg fm | latch ch -- }
 value FM-BYTE-CHECK DROP reg FM-BYTE-CHECK DROP
 7 fm FM-MODIFIED + !
 reg 240 AND 160 = IF
  reg 3 AND 3 = IF EXIT THEN
  reg 3 RSHIFT 1 AND CELLS fm FM-LATCHES + + TO latch
  reg 4 AND IF value 63 AND latch ! ELSE
   value fm reg + C! latch @ fm reg 4 OR + C!
  THEN EXIT
 THEN
 reg 248 AND 184 = IF EXIT THEN
 value fm reg + C!
 reg 40 = IF value fm FM-KEY-WRITE THEN
 reg 176 179 WITHIN IF
  reg 176 - TO ch
  value 7 AND ch fm FM-CHANNEL CELL+ !
  value 3 RSHIFT 7 AND ch fm FM-CHANNEL 2 CELLS + !
 THEN ;
: FM-PAIR@ { low fm -- packed } low fm FM-REG@ low 4 OR fm FM-REG@ 8 LSHIFT OR ;
: FM-CH-FREQ@ { ch fm -- packed } ch FM-CH-CHECK 160 + fm FM-PAIR@ ;
: FM-OP-FREQ@ { ch slot fm -- packed }
 ch FM-CH-CHECK DROP slot FM-SLOT-CHECK DROP
 ch 2 = 39 fm FM-REG@ 192 AND 0<> AND IF
  slot CASE 0 OF 169 ENDOF 1 OF 170 ENDOF 2 OF 168 ENDOF 3 OF 162 ENDOF ENDCASE
  fm FM-PAIR@
 ELSE ch fm FM-CH-FREQ@ THEN ;
: FM-OP-FNUM@ ( ch slot fm -- fnum ) FM-OP-FREQ@ 2047 AND ;
: FM-OP-BLOCK@ ( ch slot fm -- block ) FM-OP-FREQ@ 11 RSHIFT 7 AND ;
: FM-OP-REG@ { base ch slot fm -- byte }
 base 48 < base 144 > OR base 15 AND 0<> OR IF FM-ARGUMENT-ERROR THROW THEN
 ch slot FM-OP-OFFSET base + fm FM-REG@ ;
: FM-DT@ ( ch slot fm -- dt ) >R 48 -ROT R> FM-OP-REG@ 4 RSHIFT 7 AND ;
: FM-MULTIPLE@ ( ch slot fm -- multiple ) >R 48 -ROT R> FM-OP-REG@ 15 AND ;
: FM-MULTIPLE-X2@ ( ch slot fm -- x2 ) FM-MULTIPLE@ DUP 0= IF DROP 1 ELSE 2* THEN ;
: FM-TL@ ( ch slot fm -- tl ) >R 64 -ROT R> FM-OP-REG@ 127 AND ;
: FM-KSR@ ( ch slot fm -- ksr ) >R 80 -ROT R> FM-OP-REG@ 6 RSHIFT 3 AND ;
: FM-AR@ ( ch slot fm -- ar ) >R 80 -ROT R> FM-OP-REG@ 31 AND ;
: FM-D1R@ ( ch slot fm -- rate ) >R 96 -ROT R> FM-OP-REG@ 31 AND ;
: FM-D2R@ ( ch slot fm -- rate ) >R 112 -ROT R> FM-OP-REG@ 31 AND ;
: FM-SL@ ( ch slot fm -- level ) >R 128 -ROT R> FM-OP-REG@ 4 RSHIFT 15 AND ;
: FM-RR@ ( ch slot fm -- rate ) >R 128 -ROT R> FM-OP-REG@ 15 AND ;
: FM-SSG-EG-ENABLE? ( ch slot fm -- flag ) >R 144 -ROT R> FM-OP-REG@ 8 AND 0<> ;
: FM-SSG-EG-MODE@ ( ch slot fm -- mode ) >R 144 -ROT R> FM-OP-REG@ 7 AND ;
PREVIOUS DEFINITIONS
BASE !
