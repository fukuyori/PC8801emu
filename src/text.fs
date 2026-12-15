\ MAME-derived text dots, decoration priority and semigraphic masks.
\ Fixed 922fe7634458e210f17941c021cf597fa391323e:
\ src/devices/video/upd3301.cpp::write (attribute FIFO limit)
\ src/mame/nec/pc8001.cpp::draw_text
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
\ Changes: Forth caller-owned rendering state and bounded geometry validation.
\ Drawing derives from pc8001.cpp::draw_text; new API/validation MIT.
\ Underline compatibility facts independently implemented from QUASI88
\ 19898729564def241def40c663c4d78759dad203; no C source copied/translated.
[UNDEFINED] PC88-TEXT-DMA [IF] INCLUDE ./text-dma.fs [THEN]
[UNDEFINED] PC88-CHARACTERS [IF] INCLUDE ./characters.fs [THEN]
[UNDEFINED] PC88-TEXT-ATTRIBUTES [IF] INCLUDE ./text-attributes.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-TEXT
ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-TEXT-DMA ALSO PC88-CHARACTERS ALSO PC88-TEXT-ATTRIBUTES ALSO PC88-TEXT DEFINITIONS
-8960 CONSTANT TEXT-STATE-ERROR
-8961 CONSTANT TEXT-GEOMETRY-ERROR
-8962 CONSTANT TEXT-CAPACITY-ERROR
-8963 CONSTANT TEXT-ARGUMENT-ERROR
$54455854 CONSTANT TEXT-MAGIC
640 CONSTANT TEXT-FRAME-WIDTH
0 CONSTANT TEXT>MAGIC
1 CELLS CONSTANT TEXT>ANK
2 CELLS CONSTANT TEXT>CRTC
3 CELLS CONSTANT TEXT>DMA
4 CELLS CONSTANT TEXT>FRAME
5 CELLS CONSTANT TEXT>CAPACITY
6 CELLS CONSTANT TEXT>COLUMNS
7 CELLS CONSTANT TEXT>HEIGHT
8 CELLS CONSTANT TEXT>ROW-BYTES
9 CELLS CONSTANT TEXT>ROWS-DRAWN
10 CELLS CONSTANT TEXT>COMPLETE
11 CELLS CONSTANT TEXT>ROW-DMA
TEXT>ROW-DMA /TEXT-DMA + CONSTANT TEXT>ATTRIBUTES
TEXT>ATTRIBUTES /ATTR + CONSTANT TEXT>MASK
32000 CONSTANT TEXT-MASK-CAPACITY
TEXT>MASK TEXT-MASK-CAPACITY + CONSTANT TEXT>CURSOR-PHASE
TEXT>CURSOR-PHASE CELL+ CONSTANT TEXT>BLINK-PHASE
TEXT>BLINK-PHASE CELL+ CONSTANT TEXT>FOREGROUND
32000 CONSTANT TEXT-FOREGROUND-CAPACITY
TEXT>FOREGROUND TEXT-FOREGROUND-CAPACITY + CONSTANT /TEXT
: TEXT-CHECK ( context -- context )
 DUP 0= IF TEXT-STATE-ERROR THROW THEN
 DUP TEXT>MAGIC + @ TEXT-MAGIC <> IF TEXT-STATE-ERROR THROW THEN ;
: TEXT-INIT { ank crtc dma rowbuffer rowcapacity frame framecapacity context -- }
 context 0= frame 0= OR framecapacity 0< OR rowcapacity 0< OR
 rowcapacity 0<> rowbuffer 0= AND OR IF TEXT-ARGUMENT-ERROR THROW THEN
 ank ANK-CHECK DROP crtc CRTC-CHECK DROP dma DMA-CHECK DROP
 context /TEXT ERASE TEXT-MAGIC context TEXT>MAGIC + !
 TRUE context TEXT>CURSOR-PHASE + !
 ank context TEXT>ANK + ! crtc context TEXT>CRTC + ! dma context TEXT>DMA + !
 frame context TEXT>FRAME + ! framecapacity context TEXT>CAPACITY + !
 crtc dma rowbuffer rowcapacity context TEXT>ROW-DMA + TEXT-DMA-INIT
 context TEXT>ATTRIBUTES + ATTR-INIT ;
: TEXT-PHASE! ( cursor-visible attr-hidden context -- )
 TEXT-CHECK { cursor-visible attr-hidden context -- }
 cursor-visible 0<> context TEXT>CURSOR-PHASE + !
 attr-hidden 0<> context TEXT>BLINK-PHASE + ! ;
: TEXT-CURSOR? { sx row context | crtc mode -- flag }
 context TEXT>CRTC + @ TO crtc crtc CRTC-CURSOR-MODE TO mode
 crtc CRTC>CURSOR-ON + @ 0<>
 sx crtc CRTC>CURSOR-X + @ = AND row crtc CRTC>CURSOR-Y + @ = AND
 mode 1 AND 0= context TEXT>CURSOR-PHASE + @ OR AND ;
: TEXT-ROW-BYTES ( crtc -- bytes )
 CRTC-CHECK DUP CRTC-ATTRIBUTE-MODE DUP 2 > IF 2DROP TEXT-GEOMETRY-ERROR THROW THEN
 1 = IF DROP 80 ELSE CRTC-ATTRIBUTE-SLOTS 20 MIN 2* 80 + THEN ;
: TEXT-MODE-CHECK { columns height rowbytes context -- }
 columns 40 = columns 80 = OR height 200 = height 400 = OR AND 0=
 rowbytes 80 < OR IF TEXT-GEOMETRY-ERROR THROW THEN
 height TEXT-FRAME-WIDTH * context TEXT>CAPACITY + @ >
 rowbytes context TEXT>ROW-DMA + TD>CAPACITY + @ > OR IF TEXT-CAPACITY-ERROR THROW THEN ;
: TEXT-MODE! ( columns height rowbytes context -- )
 TEXT-CHECK { columns height rowbytes context -- }
 columns height rowbytes context TEXT-MODE-CHECK
 columns context TEXT>COLUMNS + ! height context TEXT>HEIGHT + ! rowbytes context TEXT>ROW-BYTES + !
 0 context TEXT>ROWS-DRAWN + ! FALSE context TEXT>COMPLETE + ! ;
: TEXT-FRAME@ ( context -- addr bytes )
 TEXT-CHECK DUP TEXT>HEIGHT + @ DUP 0= IF 2DROP TEXT-STATE-ERROR THROW THEN
 TEXT-FRAME-WIDTH * SWAP TEXT>FRAME + @ SWAP ;
: TEXT-MASK@ ( context -- addr bytes )
 TEXT-CHECK DUP TEXT>HEIGHT + @ DUP 0= IF 2DROP TEXT-STATE-ERROR THROW THEN
 80 * SWAP TEXT>MASK + SWAP ;
: TEXT-FOREGROUND@ ( context -- addr bytes )
 TEXT-CHECK DUP TEXT>HEIGHT + @ DUP 0= IF 2DROP TEXT-STATE-ERROR THROW THEN
 80 * SWAP TEXT>FOREGROUND + SWAP ;
: TEXT-STORE-FOREGROUND { row context | lines destination color -- }
 context TEXT>CRTC + @ CRTC-SCANLINES TO lines
 context TEXT>FOREGROUND + row lines * 80 * + TO destination
 80 0 DO
  context TEXT>CRTC + @ CRTC-ATTRIBUTE-MODE 2 = IF
   I context TEXT>ATTRIBUTES + ATTR-COLOR@ ELSE 7 THEN TO color
  lines 0 DO color destination I 80 * + J + C! LOOP
 LOOP ;
: TEXT-OPAQUE! { offset context -- }
 context TEXT>MASK + offset 3 RSHIFT + DUP C@ $80 offset 7 AND RSHIFT OR SWAP C! ;
: TEXT-DRAW-GLYPH { code sx row context | hscale vscale lineheight font frame bits base pixel attr color semigraphic cursor reverse underline lower-start -- }
 context TEXT>COLUMNS + @ 40 = IF 2 ELSE 1 THEN TO hscale
 context TEXT>HEIGHT + @ 200 / TO vscale
 context TEXT>CRTC + @ CRTC-SCANLINES TO lineheight
 context TEXT>ANK + @ TO font context TEXT>FRAME + @ TO frame
 sx context TEXT>ATTRIBUTES + ATTR-COLUMN@ TO attr
 sx row context TEXT-CURSOR? TO cursor
 cursor context TEXT>CRTC + @ CRTC-CURSOR-MODE 2 < AND TO underline
 underline IF attr $20 XOR TO attr THEN
 lineheight underline IF vscale ELSE 1 THEN - TO lower-start
 attr 4 AND 0<> context TEXT>CRTC + @ CRTC>REVERSE + @ 0<> XOR TO reverse
 context TEXT>CRTC + @ CRTC-ATTRIBUTE-MODE 2 = IF
  attr 13 RSHIFT 7 AND TO color attr $1000 AND 0<> TO semigraphic
 ELSE 7 TO color attr $80 AND 0<> TO semigraphic THEN
 lineheight 0 DO
  semigraphic IF code ELSE
   I vscale / DUP 8 < IF code SWAP font ANK-ROW@ ELSE DROP 0 THEN
  THEN TO bits
  attr 1 AND IF 0 TO bits THEN
  cursor underline 0= AND IF bits 255 XOR TO bits ELSE
   attr 2 AND context TEXT>BLINK-PHASE + @ AND IF 0 TO bits THEN
  THEN
  I 0= attr $10 AND 0<> AND I lower-start >= attr $20 AND 0<> AND OR IF 255 TO bits THEN
  reverse IF bits 255 XOR TO bits THEN
  row lineheight * I + TEXT-FRAME-WIDTH * frame + sx 8 * + TO base
  8 0 DO
   semigraphic IF
    I 4 < IF 1 ELSE 16 THEN J vscale 2* / 3 AND LSHIFT bits AND
   ELSE bits $80 I RSHIFT AND THEN IF
    base I hscale * + TO pixel hscale 0 DO
     color pixel I + C! pixel I + frame - context TEXT-OPAQUE!
    LOOP
   THEN
  LOOP
 LOOP ;
: TEXT-DRAW-ROW { row count context | data -- }
 context TEXT>ROW-DMA + TD>BUFFER + @ TO data
 count 80 MIN 0 ?DO
  context TEXT>COLUMNS + @ 80 = I 1 AND 0= OR IF
   data I + C@ I row context TEXT-DRAW-GLYPH
  THEN
 LOOP ;
: TEXT-ACQUIRE ( context -- count complete )
 DUP TEXT>ROW-BYTES + @ SWAP TEXT>ROW-DMA + TEXT-DMA-ROW ;
: TEXT-DECODE { context | bytes mode -- }
 context TEXT>ROW-BYTES + @ 80 - TO bytes
 context TEXT>CRTC + @ CRTC-ATTRIBUTE-MODE TO mode
 context TEXT>ROW-DMA + TD>BUFFER + @ 80 + bytes mode context TEXT>ATTRIBUTES + ATTR-DECODE ;
: TEXT-DRAW ( context -- complete )
 TEXT-CHECK { context | crtc dma rows count row-complete -- }
 context TEXT>COLUMNS + @ context TEXT>HEIGHT + @ context TEXT>ROW-BYTES + @ context TEXT-MODE-CHECK
 context TEXT>CRTC + @ CRTC-CHECK TO crtc context TEXT>DMA + @ DMA-CHECK TO dma
 crtc CRTC-STATUS-PEEK CRTC-VE AND IF
  crtc CRTC-ROWS TO rows
  crtc CRTC-COLUMNS 80 = rows 20 = rows 25 = OR AND crtc CRTC-SKIP? 0= AND 0=
  IF TEXT-GEOMETRY-ERROR THROW THEN
  crtc CRTC-SCANLINES context TEXT>HEIGHT + @ rows / <> IF TEXT-GEOMETRY-ERROR THROW THEN
  crtc TEXT-ROW-BYTES context TEXT>ROW-BYTES + @ <> IF TEXT-GEOMETRY-ERROR THROW THEN
  context TEXT>ANK + @ ANK-CHECK DROP
  2 dma DMA-ENABLED? IF dma TEXT-DMA-TYPE-CHECK THEN
 ELSE 0 TO rows THEN
 0 context TEXT>ROWS-DRAWN + ! FALSE context TEXT>COMPLETE + !
 context TEXT-FRAME@ ERASE
 context TEXT-MASK@ ERASE
 context TEXT-FOREGROUND@ 7 FILL
 context TEXT>ATTRIBUTES + ATTR-FRAME
 rows 0 ?DO
  context ['] TEXT-ACQUIRE CATCH DUP IF
   NIP CRTC-U crtc CRTC-STATUS-SET THROW
  THEN DROP TO row-complete TO count
  row-complete 0= crtc CRTC-ATTRIBUTE-MODE 1 <> AND IF FALSE UNLOOP EXIT THEN
  context TEXT-DECODE
  I context TEXT-STORE-FOREGROUND
  I count context TEXT-DRAW-ROW 1 context TEXT>ROWS-DRAWN + +!
  row-complete 0= IF FALSE UNLOOP EXIT THEN
 LOOP
 TRUE context TEXT>COMPLETE + ! TRUE ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
