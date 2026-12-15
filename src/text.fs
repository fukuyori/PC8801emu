\ Standard monochrome text surfaces. New Forth code, MIT; see LICENSE.
\ Layout facts: fixed MAME pc8001_base_state::draw_text; docs/TEXT.md.
[UNDEFINED] PC88-TEXT-DMA [IF] INCLUDE ./text-dma.fs [THEN]
[UNDEFINED] PC88-CHARACTERS [IF] INCLUDE ./characters.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-TEXT
ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-TEXT-DMA ALSO PC88-CHARACTERS ALSO PC88-TEXT DEFINITIONS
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
TEXT>ROW-DMA /TEXT-DMA + CONSTANT /TEXT
: TEXT-CHECK ( context -- context )
 DUP 0= IF TEXT-STATE-ERROR THROW THEN
 DUP TEXT>MAGIC + @ TEXT-MAGIC <> IF TEXT-STATE-ERROR THROW THEN ;
: TEXT-INIT { ank crtc dma rowbuffer rowcapacity frame framecapacity context -- }
 context 0= frame 0= OR framecapacity 0< OR rowcapacity 0< OR
 rowcapacity 0<> rowbuffer 0= AND OR IF TEXT-ARGUMENT-ERROR THROW THEN
 ank ANK-CHECK DROP crtc CRTC-CHECK DROP dma DMA-CHECK DROP
 context /TEXT ERASE TEXT-MAGIC context TEXT>MAGIC + !
 ank context TEXT>ANK + ! crtc context TEXT>CRTC + ! dma context TEXT>DMA + !
 frame context TEXT>FRAME + ! framecapacity context TEXT>CAPACITY + !
 crtc dma rowbuffer rowcapacity context TEXT>ROW-DMA + TEXT-DMA-INIT ;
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
: TEXT-DRAW-GLYPH { code sx row context | hscale vscale lineheight font frame glyph-y bits base pixel -- }
 context TEXT>COLUMNS + @ 40 = IF 2 ELSE 1 THEN TO hscale
 context TEXT>HEIGHT + @ 200 / TO vscale
 context TEXT>CRTC + @ CRTC-SCANLINES TO lineheight
 context TEXT>ANK + @ TO font context TEXT>FRAME + @ TO frame
 8 0 DO
  I TO glyph-y code glyph-y font ANK-ROW@ TO bits
  vscale 0 DO
   row lineheight * glyph-y vscale * + I + TEXT-FRAME-WIDTH * frame + sx 8 * + TO base
   8 0 DO
    bits 7 I - RSHIFT 1 AND IF
     base I hscale * + TO pixel hscale 0 DO 1 pixel I + C! LOOP
    THEN
   LOOP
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
: TEXT-DRAW ( context -- complete )
 TEXT-CHECK { context | crtc dma rows count row-complete -- }
 context TEXT>COLUMNS + @ context TEXT>HEIGHT + @ context TEXT>ROW-BYTES + @ context TEXT-MODE-CHECK
 context TEXT>CRTC + @ CRTC-CHECK TO crtc context TEXT>DMA + @ DMA-CHECK TO dma
 crtc CRTC-STATUS-PEEK CRTC-VE AND IF
  crtc CRTC-ROWS TO rows
  crtc CRTC-COLUMNS 80 = rows 20 = rows 25 = OR AND crtc CRTC-SKIP? 0= AND 0=
  IF TEXT-GEOMETRY-ERROR THROW THEN
  crtc CRTC-SCANLINES context TEXT>HEIGHT + @ rows / <> IF TEXT-GEOMETRY-ERROR THROW THEN
  context TEXT>ANK + @ ANK-CHECK DROP
  2 dma DMA-ENABLED? IF dma TEXT-DMA-TYPE-CHECK THEN
 ELSE 0 TO rows THEN
 0 context TEXT>ROWS-DRAWN + ! FALSE context TEXT>COMPLETE + !
 context TEXT-FRAME@ ERASE
 rows 0 ?DO
  context ['] TEXT-ACQUIRE CATCH DUP IF
   NIP CRTC-U crtc CRTC-STATUS-SET THROW
  THEN DROP TO row-complete TO count
  I count context TEXT-DRAW-ROW 1 context TEXT>ROWS-DRAWN + +!
  row-complete 0= IF FALSE UNLOOP EXIT THEN
 LOOP
 TRUE context TEXT>COMPLETE + ! TRUE ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
