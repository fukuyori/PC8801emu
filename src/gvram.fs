\ Three borrowed 16KiB GVRAM planes. Independent Forth code, MIT.
\ Bit/plane layout facts: fixed MAME pc8801.cpp draw_bitmap/screen_update.
BASE @ DECIMAL
VOCABULARY PC88-GVRAM
ALSO PC88-GVRAM DEFINITIONS
-9120 CONSTANT GVRAM-STATE-ERROR
-9121 CONSTANT GVRAM-ARGUMENT-ERROR
16384 CONSTANT GVRAM-PLANE-BYTES
49152 CONSTANT GVRAM-BYTES
3 CELLS CONSTANT /GVRAM
0 CONSTANT GV>MARK
1 CELLS CONSTANT GV>BASE
2 CELLS CONSTANT GV>BYTES
$47565231 CONSTANT GVRAM-MAGIC
: GVRAM-CHECK ( gvram -- gvram )
 DUP 0= IF GVRAM-STATE-ERROR THROW THEN
 DUP GV>MARK + @ GVRAM-MAGIC <> IF GVRAM-STATE-ERROR THROW THEN ;
: GVRAM-INIT { base bytes gvram -- }
 base 0= gvram 0= OR IF GVRAM-STATE-ERROR THROW THEN
 bytes GVRAM-BYTES < IF GVRAM-ARGUMENT-ERROR THROW THEN
 base gvram /GVRAM + < gvram base GVRAM-BYTES + < AND
 IF GVRAM-ARGUMENT-ERROR THROW THEN
 GVRAM-MAGIC gvram GV>MARK + ! base gvram GV>BASE + ! bytes gvram GV>BYTES + ! ;
: GVRAM-ADDRESS { offset plane gvram -- address }
 gvram GVRAM-CHECK DROP
 offset 0 GVRAM-PLANE-BYTES WITHIN plane 0 3 WITHIN AND 0=
 IF GVRAM-ARGUMENT-ERROR THROW THEN
 gvram GV>BASE + @ plane GVRAM-PLANE-BYTES * + offset + ;
: GVRAM-BYTE@ ( offset plane gvram -- byte ) GVRAM-ADDRESS C@ ;
: GVRAM-BYTE! { value offset plane gvram -- }
 value 255 AND offset plane gvram GVRAM-ADDRESS C! ;
: GVRAM-POINT-CHECK { x y -- }
 x 0 640 WITHIN y 0 200 WITHIN AND 0= IF GVRAM-ARGUMENT-ERROR THROW THEN ;
: GVRAM-BIT@ { x y plane gvram -- bit }
 x y GVRAM-POINT-CHECK y 80 * x 8 / + plane gvram GVRAM-BYTE@
 7 x 7 AND - RSHIFT 1 AND ;
: GVRAM-BIT! { flag x y plane gvram | address mask -- }
 x y GVRAM-POINT-CHECK
 y 80 * x 8 / + plane gvram GVRAM-ADDRESS TO address
 1 7 x 7 AND - LSHIFT TO mask
 address C@ mask INVERT AND flag IF mask OR THEN address C! ;
: GVRAM-COLOR@ { x y gvram -- index }
 x y 0 gvram GVRAM-BIT@
 x y 1 gvram GVRAM-BIT@ 1 LSHIFT OR
 x y 2 gvram GVRAM-BIT@ 2 LSHIFT OR ;
PREVIOUS DEFINITIONS
BASE !
