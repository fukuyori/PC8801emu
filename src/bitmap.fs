\ Palette-index bitmap from borrowed GVRAM. Independent Forth, MIT.
[UNDEFINED] PC88-GVRAM [IF] INCLUDE ./gvram.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-BITMAP
ALSO PC88-GVRAM ALSO PC88-BITMAP DEFINITIONS
-9122 CONSTANT BITMAP-STATE-ERROR
-9123 CONSTANT BITMAP-CAPACITY-ERROR
-9124 CONSTANT BITMAP-ARGUMENT-ERROR
$424D5031 CONSTANT BITMAP-MAGIC
0 CONSTANT BM>MARK
1 CELLS CONSTANT BM>GVRAM
2 CELLS CONSTANT BM>FRAME
3 CELLS CONSTANT BM>CAPACITY
4 CELLS CONSTANT BM>HEIGHT
5 CELLS CONSTANT BM>READY
6 CELLS CONSTANT /BITMAP
CREATE BITMAP-ENDIAN 1 ,
: BITMAP-LAYOUT-CHECK ( -- )
 1 CELLS 8 <> BITMAP-ENDIAN C@ 1 <> OR IF BITMAP-STATE-ERROR THROW THEN ;
BITMAP-LAYOUT-CHECK
CREATE BITMAP-SPREAD 256 CELLS ALLOT
: (BITMAP-BUILD-SPREAD) { | packed -- }
 256 0 DO 0 TO packed 8 0 DO J 7 I - RSHIFT 1 AND I 8 * LSHIFT packed OR TO packed LOOP
  packed I CELLS BITMAP-SPREAD + ! LOOP ;
(BITMAP-BUILD-SPREAD)
: BITMAP-OVERLAP? { a an b bn -- flag } a b bn + < b a an + < AND ;
: BITMAP-CHECK ( bitmap -- bitmap )
 DUP 0= IF BITMAP-STATE-ERROR THROW THEN
 DUP BM>MARK + @ BITMAP-MAGIC <> IF BITMAP-STATE-ERROR THROW THEN ;
: BITMAP-BUFFER-CHECK { gvram frame bytes capacity bitmap -- }
 gvram GVRAM-CHECK DROP
 frame 0= bitmap 0= OR IF BITMAP-ARGUMENT-ERROR THROW THEN
 capacity bytes < IF BITMAP-CAPACITY-ERROR THROW THEN
 gvram GV>BASE + @ 0= gvram GV>BYTES + @ GVRAM-BYTES < OR
 IF GVRAM-STATE-ERROR THROW THEN
 frame bytes bitmap /BITMAP BITMAP-OVERLAP?
 frame bytes gvram /GVRAM BITMAP-OVERLAP? OR
 frame bytes gvram GV>BASE + @ GVRAM-BYTES BITMAP-OVERLAP? OR
 bitmap /BITMAP gvram /GVRAM BITMAP-OVERLAP? OR
 bitmap /BITMAP gvram GV>BASE + @ GVRAM-BYTES BITMAP-OVERLAP? OR
 IF BITMAP-ARGUMENT-ERROR THROW THEN ;
: BITMAP-INIT { gvram frame capacity bitmap -- }
 gvram frame 128000 capacity bitmap BITMAP-BUFFER-CHECK
 BITMAP-MAGIC bitmap BM>MARK + ! gvram bitmap BM>GVRAM + ! frame bitmap BM>FRAME + !
 capacity bitmap BM>CAPACITY + ! 0 bitmap BM>HEIGHT + ! FALSE bitmap BM>READY + ! ;
: BITMAP-PREPARE { height bitmap -- base frame }
 bitmap BITMAP-CHECK DROP height 200 <> height 400 <> AND IF BITMAP-ARGUMENT-ERROR THROW THEN
 bitmap BM>GVRAM + @ bitmap BM>FRAME + @ height 640 * bitmap BM>CAPACITY + @ bitmap BITMAP-BUFFER-CHECK
 bitmap BM>GVRAM + @ GV>BASE + @ bitmap BM>FRAME + @ ;
: BITMAP-RESULT@ ( bitmap -- addr bytes )
 BITMAP-CHECK DUP BM>READY + @ 0= IF DROP BITMAP-STATE-ERROR THROW THEN
 DUP BM>FRAME + @ SWAP BM>HEIGHT + @ 640 * ;
: BITMAP-COLOR200 { bitmap | source frame blue red green -- addr bytes }
 200 bitmap BITMAP-PREPARE TO frame TO source
 16000 0 DO
  source I + C@ CELLS BITMAP-SPREAD + @ TO blue
  source I + GVRAM-PLANE-BYTES + C@ CELLS BITMAP-SPREAD + @ TO red
  source I + GVRAM-PLANE-BYTES 2 * + C@ CELLS BITMAP-SPREAD + @ TO green
  blue red 1 LSHIFT OR green 2 LSHIFT OR frame I 8 * + !
 LOOP
 200 bitmap BM>HEIGHT + ! TRUE bitmap BM>READY + ! bitmap BITMAP-RESULT@ ;
8 CONSTANT BITMAP-BACKGROUND
$0101010101010101 CONSTANT BITMAP-ONES
: BITMAP-FG-CHECK { colors bytes height bitmap -- }
 colors 0= IF bytes 0<> IF BITMAP-ARGUMENT-ERROR THROW THEN EXIT THEN
 bytes height 80 * < IF BITMAP-CAPACITY-ERROR THROW THEN
 colors height 80 * bitmap BM>FRAME + @ height 640 * BITMAP-OVERLAP?
 colors height 80 * bitmap /BITMAP BITMAP-OVERLAP? OR
 IF BITMAP-ARGUMENT-ERROR THROW THEN
 height 80 * 0 DO colors I + C@ 7 > IF BITMAP-ARGUMENT-ERROR THROW THEN LOOP ;
: BITMAP-MONO-PACK { bits color | spread -- packed }
 color 0= IF BITMAP-ONES BITMAP-BACKGROUND * EXIT THEN
 bits CELLS BITMAP-SPREAD + @ TO spread
 spread color * BITMAP-ONES spread XOR BITMAP-BACKGROUND * OR ;
: BITMAP-FG@ { colors offset -- color }
 colors IF colors offset + C@ ELSE 7 THEN ;
: BITMAP-MONO200 { planes colors bytes height bitmap | source frame bits packed row outrow -- addr length }
 planes 0 8 WITHIN 0= IF BITMAP-ARGUMENT-ERROR THROW THEN
 height bitmap BITMAP-PREPARE TO frame TO source
 colors bytes height bitmap BITMAP-FG-CHECK
 200 0 DO I 80 * TO row I height 200 / * TO outrow
  80 0 DO 0 TO bits
   3 0 DO planes 1 I LSHIFT AND IF
    source I GVRAM-PLANE-BYTES * + row + J + C@ bits OR TO bits THEN LOOP
   bits colors outrow 80 * I + BITMAP-FG@ BITMAP-MONO-PACK TO packed
   packed frame outrow 640 * + I 8 * + !
   height 400 = IF packed frame outrow 1+ 640 * + I 8 * + ! THEN
  LOOP
 LOOP height bitmap BM>HEIGHT + ! TRUE bitmap BM>READY + ! bitmap BITMAP-RESULT@ ;
: BITMAP-MONO400 { colors bytes height bitmap | source frame offset bits -- addr length }
 height bitmap BITMAP-PREPARE TO frame TO source
 colors bytes height bitmap BITMAP-FG-CHECK
 height 0 DO I 200 MOD 80 * I 200 / GVRAM-PLANE-BYTES * + TO offset
  80 0 DO source offset + I + C@ TO bits
   bits colors J 80 * I + BITMAP-FG@ BITMAP-MONO-PACK frame J 640 * + I 8 * + !
  LOOP
 LOOP height bitmap BM>HEIGHT + ! TRUE bitmap BM>READY + ! bitmap BITMAP-RESULT@ ;
: BITMAP-COLOR400 { bitmap | frame -- addr length }
 400 bitmap BITMAP-PREPARE NIP TO frame
 bitmap BITMAP-COLOR200 2DROP
 200 0 DO
  frame 199 I - 640 * + frame 199 I - 1280 * + 640 MOVE
  frame 199 I - 1280 * + DUP 640 + 640 MOVE
 LOOP 400 bitmap BM>HEIGHT + ! bitmap BITMAP-RESULT@ ;
: BITMAP-DRAW { gfx layers colors bytes height bitmap | frame background -- addr length }
 height bitmap BITMAP-PREPARE NIP TO frame
 gfx 8 AND 0= IF
  gfx 16 AND IF 0 ELSE BITMAP-BACKGROUND THEN TO background
  frame height 640 * background FILL
  height bitmap BM>HEIGHT + ! TRUE bitmap BM>READY + ! bitmap BITMAP-RESULT@ EXIT
 THEN
 gfx 16 AND IF
  height 400 = IF bitmap BITMAP-COLOR400 ELSE bitmap BITMAP-COLOR200 THEN EXIT
 THEN
 gfx 1 AND IF
  layers 1 RSHIFT 7 AND 7 XOR colors bytes height bitmap BITMAP-MONO200
 ELSE colors bytes height bitmap BITMAP-MONO400 THEN ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
