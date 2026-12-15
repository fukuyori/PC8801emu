\ Opt-in Sigma screen upload; no SHOW/window and no HOST callback binding here.
\ New Forth adapter, MIT. Sigma API facts: docs/HOST_WINDOW.md.
[UNDEFINED] PC88-HOST [IF] INCLUDE ./host.fs [THEN]
REQUIRE-GRAPHICS
BASE @ DECIMAL
VOCABULARY PC88-HOST-WINDOW
ALSO GRAPHICS ALSO PC88-TIME ALSO PC88-HOST-WINDOW DEFINITIONS
-9130 CONSTANT HW-STATE-ERROR
-9131 CONSTANT HW-ARGUMENT-ERROR
-9132 CONSTANT HW-CAPACITY-ERROR
$48574E31 CONSTANT HW-MAGIC
0 CONSTANT HW>MAGIC
1 CELLS CONSTANT HW>WIDTH
2 CELLS CONSTANT HW>HEIGHT
3 CELLS CONSTANT HW>STAGING
4 CELLS CONSTANT HW>CAPACITY
5 CELLS CONSTANT HW>BYTES
6 CELLS CONSTANT HW>UPLOADS
7 CELLS CONSTANT /HOST-WINDOW
: HW-CHECK ( context -- context )
 DUP 0= IF HW-STATE-ERROR THROW THEN
 DUP HW>MAGIC + @ HW-MAGIC <> IF HW-STATE-ERROR THROW THEN ;
: HW-DIMENSIONS { width height -- bytes }
 width 1 641 WITHIN height 1 401 WITHIN AND 0= IF HW-ARGUMENT-ERROR THROW THEN
 width height * 4 * ;
: HW-OVERLAP? { left leftbytes right rightbytes -- flag }
 left right rightbytes + < right left leftbytes + < AND ;
: HW-INIT { width height staging capacity context | bytes -- }
 context 0= staging 0= OR capacity 0< OR IF HW-ARGUMENT-ERROR THROW THEN
 width height HW-DIMENSIONS TO bytes capacity bytes < IF HW-CAPACITY-ERROR THROW THEN
 staging bytes context /HOST-WINDOW HW-OVERLAP? IF HW-ARGUMENT-ERROR THROW THEN
 context /HOST-WINDOW ERASE HW-MAGIC context HW>MAGIC + !
 width context HW>WIDTH + ! height context HW>HEIGHT + !
 staging context HW>STAGING + ! capacity context HW>CAPACITY + ! bytes context HW>BYTES + ! ;
: HW-STAGING@ ( context -- addr bytes )
 HW-CHECK DUP HW>STAGING + @ SWAP HW>BYTES + @ ;
: HW-INPUT-CHECK { rgba bytes context | expected -- }
 context HW-CHECK DROP context HW>WIDTH + @ context HW>HEIGHT + @ HW-DIMENSIONS TO expected
 context HW>BYTES + @ expected <> IF HW-STATE-ERROR THROW THEN
 rgba 0= bytes expected <> OR IF HW-ARGUMENT-ERROR THROW THEN
 context HW>STAGING + @ 0= IF HW-STATE-ERROR THROW THEN
 context HW>CAPACITY + @ expected < IF HW-CAPACITY-ERROR THROW THEN
 rgba bytes context HW>STAGING + @ expected HW-OVERLAP?
 rgba bytes context /HOST-WINDOW HW-OVERLAP? OR IF HW-ARGUMENT-ERROR THROW THEN
 context HW>UPLOADS + @ DUP 0< SWAP TIME-MAX = OR IF TIME-RANGE-ERROR THROW THEN
 bytes 4 / 0 DO rgba I 4 * + 3 + C@ 255 <> IF HW-ARGUMENT-ERROR THROW THEN LOOP ;
: HW-CONVERT { rgba context | destination -- }
 context HW>STAGING + @ TO destination
 context HW>BYTES + @ 4 / 0 DO
  rgba I 4 * + 2 + C@ destination I 4 * + C!
  rgba I 4 * + 1+ C@ destination I 4 * + 1+ C!
  rgba I 4 * + C@ destination I 4 * + 2 + C!
  0 destination I 4 * + 3 + C!
 LOOP ;
: (HW-UPLOAD) { rgba context -- }
 SCREEN DRAW-TO
 GFX-WIDTH context HW>WIDTH + @ <> GFX-HEIGHT context HW>HEIGHT + @ <> OR IF
  context HW>WIDTH + @ context HW>HEIGHT + @ GFX-INIT
 THEN NO-CLIP rgba context HW-CONVERT
 context HW>STAGING + @ context HW>WIDTH + @ context HW>HEIGHT + @ 0 0 0 -1 GFX-RGB ;
: HW-SUBMIT { rgba bytes context | target error -- }
 rgba bytes context HW-INPUT-CHECK DRAWING TO target
 rgba context ['] (HW-UPLOAD) CATCH DUP IF >R 2DROP R> THEN TO error
 target DRAW-TO error THROW 1 context HW>UPLOADS + +! ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
