INCLUDE ./../../src/bitmap.fs
INCLUDE ./../support/assert.fs
ALSO PC88-GVRAM ALSO PC88-BITMAP ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE D-RAM GVRAM-BYTES ALLOT CREATE D-GV /GVRAM ALLOT
CREATE D-FRAME 256000 ALLOT CREATE D-CTX /BITMAP ALLOT
CREATE D-SAVED /BITMAP ALLOT CREATE D-BEFORE 256000 ALLOT
: D-INIT ( -- )
 D-RAM GVRAM-BYTES $FF FILL
 3 0 DO 16000 0 DO I 29 * J 59 * + 255 AND D-RAM J 16384 * + I + C! LOOP LOOP
 D-RAM GVRAM-BYTES D-GV GVRAM-INIT D-GV D-FRAME 256000 D-CTX BITMAP-INIT ;
: D-EXPECTED { gfx layers x y height | row pixel -- value }
 gfx 8 AND 0= IF gfx 16 AND IF 0 ELSE 8 THEN EXIT THEN
 gfx 17 AND IF y height 200 / / ELSE y 200 MOD THEN TO row
 x row D-GV GVRAM-COLOR@ TO pixel
 gfx 16 AND IF pixel EXIT THEN
 gfx 1 AND IF pixel layers 1 RSHIFT 7 AND INVERT AND 7 AND
 ELSE pixel 1 y 200 / LSHIFT AND THEN
 IF 7 ELSE 8 THEN ;
: TEST-ALL-MODES { | gfx layers height -- }
 D-INIT
 2 0 DO I 200 * 200 + TO height
  8 0 DO I 1 AND I 2 AND 4 * OR I 4 AND 4 * OR TO gfx
   16 0 DO I TO layers
    gfx layers 0 0 height D-CTX BITMAP-DRAW
    height 640 * S" mode result length" CHECK D-FRAME S" mode result address" CHECK
    height 0 DO 640 0 DO
     D-FRAME J 640 * + I + C@ gfx layers I J height D-EXPECTED
     S" mode enable/color/mono/mask/row formula" CHECK
    LOOP LOOP
   LOOP
  LOOP
 LOOP ;
: BAD400 ( -- ) $18 0 0 0 400 D-CTX BITMAP-DRAW 2DROP ;
: TEST-PREFLIGHT ( -- )
 D-INIT 128000 D-CTX BM>CAPACITY + !
 D-CTX D-SAVED /BITMAP MOVE D-FRAME D-BEFORE 256000 MOVE
 ['] BAD400 CATCH BITMAP-CAPACITY-ERROR S" doubled color preflight before any draw" CHECK
 D-CTX /BITMAP D-SAVED /BITMAP COMPARE 0 S" capacity failure preserves mode/result" CHECK
 D-FRAME 256000 D-BEFORE 256000 COMPARE 0 S" capacity failure preserves full image" CHECK
 $10 255 1 -1 200 D-CTX BITMAP-DRAW 2DROP
 D-FRAME C@ 0 S" disabled color ignores unused attribute pointer" CHECK
 $00 255 1 -1 200 D-CTX BITMAP-DRAW 2DROP
 D-FRAME C@ 8 S" disabled mono background domain" CHECK ;
TEST-ALL-MODES TEST-PREFLIGHT
TEST-END BYE
