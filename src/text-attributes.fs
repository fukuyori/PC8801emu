\ MAME-derived attribute strip expansion and color/decoration latches.
\ Fixed 922fe7634458e210f17941c021cf597fa391323e:
\ src/devices/video/upd3301.cpp::default_attr_fetch
\ src/mame/nec/pc8001.cpp::attr_fetch
\ copyright-holders: Curt Coder, Angelo Salese
\ license:BSD-3-Clause
\
\ Redistribution and use in source and binary forms, with or without
\ modification, are permitted provided that the following conditions are
\ met:
\
\ 1. Redistributions of source code must retain the above copyright
\    notice, this list of conditions and the following disclaimer.
\ 2. Redistributions in binary form must reproduce the above copyright
\    notice, this list of conditions and the following disclaimer in the
\    documentation and/or other materials provided with the distribution.
\
\ 3. Neither the name of the copyright holder nor the names of its
\    contributors may be used to endorse or promote products derived from
\    this software without specific prior written permission.
\ THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS
\ IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED
\ TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A
\ PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL THE COPYRIGHT
\ HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
\ SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED
\ TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR
\ PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
\ LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
\ NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
\ SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
\
\ Changes: caller-owned Forth state/API, bounded validation, virtual final
\ column 80 at the end of the supplied pairs, explicit frame reset.
\ New state layout/API/validation portions are MIT; see LICENSE.
BASE @ DECIMAL
VOCABULARY PC88-TEXT-ATTRIBUTES
ALSO PC88-TEXT-ATTRIBUTES DEFINITIONS
-8980 CONSTANT ATTR-STATE-ERROR
-8981 CONSTANT ATTR-ARGUMENT-ERROR
-8982 CONSTANT ATTR-UNSUPPORTED-ERROR
-8983 CONSTANT ATTR-INDEX-ERROR
80 CONSTANT ATTR-COLUMNS
20 CONSTANT ATTR-MAX-PAIRS
40 CONSTANT ATTR-MAX-BYTES
$41545452 CONSTANT ATTR-MAGIC
0 CONSTANT ATTR>MAGIC
1 CELLS CONSTANT ATTR>COLOR
2 CELLS CONSTANT ATTR>DECORATION
3 CELLS CONSTANT ATTR>ROWS
4 CELLS CONSTANT ATTR>MODE
5 CELLS CONSTANT ATTR>RAW
ATTR>RAW ATTR-COLUMNS + CONSTANT ATTR>OUTPUT
ATTR>OUTPUT ATTR-COLUMNS CELLS + CONSTANT /ATTR
: ATTR-CHECK ( context -- context )
 DUP 0= IF ATTR-STATE-ERROR THROW THEN
 DUP ATTR>MAGIC + @ ATTR-MAGIC <> IF ATTR-STATE-ERROR THROW THEN ;
: ATTR-FRAME ( context -- )
 ATTR-CHECK { context -- }
 $E8 context ATTR>COLOR + ! 0 context ATTR>DECORATION + !
 0 context ATTR>ROWS + ! 1 context ATTR>MODE + !
 context ATTR>RAW + ATTR-COLUMNS ERASE
 ATTR-COLUMNS 0 DO $E800 context ATTR>OUTPUT + I CELLS + ! LOOP ;
: ATTR-INIT ( context -- )
 DUP 0= IF ATTR-STATE-ERROR THROW THEN
 DUP /ATTR ERASE DUP ATTR-MAGIC SWAP ATTR>MAGIC + ! ATTR-FRAME ;
: ATTR-FILL { first last value context -- }
 last first > IF context ATTR>RAW + first + last first - value FILL THEN ;
: ATTR-STRIPS { raw pairs context | shift first last value -- }
 raw C@ 0<> IF
  0 raw C@ ATTR-COLUMNS MIN raw 1+ C@ context ATTR-FILL 1 TO shift
 ELSE 0 TO shift THEN
 pairs shift - 0 ?DO
  raw I 2* + C@ ATTR-COLUMNS MIN TO first
  raw I shift + 2* + 1+ C@ TO value
  I 1+ pairs < IF raw I 1+ 2* + C@ ATTR-COLUMNS MIN ELSE ATTR-COLUMNS THEN TO last
  last 0= IF ATTR-COLUMNS TO last THEN
  first last value context ATTR-FILL
  last ATTR-COLUMNS = IF LEAVE THEN
 LOOP ;
: ATTR-DECODE { raw bytes mode context | value color decoration -- }
 context ATTR-CHECK DROP
 mode 0 3 WITHIN 0= IF ATTR-UNSUPPORTED-ERROR THROW THEN
 mode 1 = IF
  bytes 0<> IF ATTR-ARGUMENT-ERROR THROW THEN
 ELSE
  bytes 2 ATTR-MAX-BYTES 1+ WITHIN 0= bytes 1 AND 0<> OR raw 0= OR
  IF ATTR-ARGUMENT-ERROR THROW THEN
 THEN
 context ATTR>RAW + ATTR-COLUMNS ERASE
 mode 1 <> IF raw bytes 2 / context ATTR-STRIPS THEN
 context ATTR>COLOR + @ TO color context ATTR>DECORATION + @ TO decoration
 ATTR-COLUMNS 0 DO
  context ATTR>RAW + I + C@ TO value
  mode 2 = IF
   value 8 AND IF value TO color ELSE value TO decoration THEN
   color 8 LSHIFT decoration OR
  ELSE $E800 value OR THEN
  context ATTR>OUTPUT + I CELLS + !
 LOOP
 mode 2 = IF color context ATTR>COLOR + ! decoration context ATTR>DECORATION + ! THEN
 mode context ATTR>MODE + ! 1 context ATTR>ROWS + +! ;
: ATTR-ROW@ ( context -- addr slots ) ATTR-CHECK ATTR>OUTPUT + ATTR-COLUMNS ;
: ATTR-COLUMN@ ( column context -- packed )
 ATTR-CHECK { column context -- }
 column 0 ATTR-COLUMNS WITHIN 0= IF ATTR-INDEX-ERROR THROW THEN
 context ATTR>OUTPUT + column CELLS + @ ;
: ATTR-COLOR-BYTE@ ( column context -- byte ) ATTR-COLUMN@ 8 RSHIFT 255 AND ;
: ATTR-DECORATION@ ( column context -- byte ) ATTR-COLUMN@ 255 AND ;
: ATTR-COLOR@ ( column context -- color ) ATTR-COLOR-BYTE@ 5 RSHIFT 7 AND ;
PREVIOUS DEFINITIONS
BASE !
