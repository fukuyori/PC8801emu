\ Opt-in Sigma screen upload; no SHOW/window and no HOST callback binding here.
\ New Forth adapter, MIT. Sigma API facts: docs/HOST_WINDOW.md.
[UNDEFINED] PC88-HOST [IF] INCLUDE ./host.fs [THEN]
REQUIRE-GRAPHICS
BASE @ DECIMAL
VOCABULARY PC88-HOST-WINDOW
ALSO GRAPHICS ALSO PC88-TIME ALSO PC88-HOST ALSO PC88-HOST-WINDOW DEFINITIONS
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
7 CELLS CONSTANT HW>OPEN
8 CELLS CONSTANT HW>CLOSED
9 CELLS CONSTANT HW>FAILED
10 CELLS CONSTANT HW>OLD-FRAME
11 CELLS CONSTANT HW>CLOSES-BEFORE
12 CELLS CONSTANT HW>LAST-ERROR
13 CELLS CONSTANT HW>CLEANUP-ERROR
14 CELLS CONSTANT /HOST-WINDOW
VARIABLE HW-OWNER 0 HW-OWNER !
VARIABLE HW-BINDING 0 HW-BINDING !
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
 context HW-OWNER @ = context HW-BINDING @ = OR IF HW-STATE-ERROR THROW THEN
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
\ Replaceable native boundary: mocks do not open a desktop window.
DEFER HW-NATIVE-AVAILABLE? \ ( -- flag )
DEFER HW-NATIVE-OPEN       \ ( width height -- )
DEFER HW-NATIVE-SHOW       \ ( -- )
DEFER HW-NATIVE-CLOSE      \ ( -- )
DEFER HW-NATIVE-CLOSES     \ ( -- count )
DEFER HW-NATIVE-FRAMES     \ ( -- submitted painted-through )
DEFER HW-NATIVE-WAIT       \ ( ms -- flag )
: (HW-NATIVE-OPEN) { width height -- }
 SCREEN DRAW-TO GFX-WIDTH width <> GFX-HEIGHT height <> OR IF width height GFX-INIT THEN
 width height WINDOW-SIZE FIT-INTEGER WINDOW-FIT FALSE WINDOW-SMOOTH FALSE WINDOW-KEEP-OPEN
 DISPLAY-WINDOW SHOW ;
: (HW-NATIVE-SHOW) ( -- ) DISPLAY-WINDOW SHOW ;
' GFX-WINDOW? IS HW-NATIVE-AVAILABLE?
' (HW-NATIVE-OPEN) IS HW-NATIVE-OPEN
' (HW-NATIVE-SHOW) IS HW-NATIVE-SHOW
' GFX-WINDOW-CLOSE IS HW-NATIVE-CLOSE
' GFX-WINDOW-CLOSES IS HW-NATIVE-CLOSES
' GFX-WINDOW-FRAMES IS HW-NATIVE-FRAMES
' GFX-FRAME-WAIT IS HW-NATIVE-WAIT
DEFER HW-FRAME-WRAPPER \ ( rgba bytes -- )
: HW-DETACH ( -- )
 HW-BINDING @ ?DUP IF HW-CHECK
  ['] HOST-FRAME DEFER@ ['] HW-FRAME-WRAPPER = IF HW>OLD-FRAME + @ ['] HOST-FRAME DEFER! ELSE DROP THEN
 THEN 0 HW-BINDING ! ;
: HW-CLOSE { context | error -- }
 context HW-CHECK DROP
 HW-BINDING @ context = IF HW-DETACH THEN
 context HW>OPEN + @ 0= IF EXIT THEN
 HW-OWNER @ context <> IF HW-STATE-ERROR THROW THEN
 ['] HW-NATIVE-CLOSE CATCH TO error
 error IF TRUE context HW>FAILED + ! error context HW>LAST-ERROR + ! error THROW THEN
 FALSE context HW>OPEN + ! TRUE context HW>CLOSED + ! FALSE context HW>FAILED + !
 0 HW-OWNER ! 0 context HW>LAST-ERROR + ! ;
: HW-FAILED-CLEANUP { error context | cleanup -- }
 context ['] HW-CLOSE CATCH DUP IF >R DROP R> THEN TO cleanup
 error context HW>LAST-ERROR + ! cleanup context HW>CLEANUP-ERROR + ! error THROW ;
: HW-OPEN { context | target error closes -- }
 context HW-CHECK DROP
 HW-OWNER @ ?DUP IF context <> IF HW-STATE-ERROR THROW THEN
  context HW>FAILED + @ IF HW-STATE-ERROR THROW THEN EXIT
 THEN
 context HW>WIDTH + @ context HW>HEIGHT + @ HW-DIMENSIONS context HW>BYTES + @ <>
 IF HW-STATE-ERROR THROW THEN
 HW-NATIVE-AVAILABLE? 0= IF -21 THROW THEN
 HW-NATIVE-CLOSES TO closes DRAWING TO target
 context HW>WIDTH + @ context HW>HEIGHT + @ ['] HW-NATIVE-OPEN CATCH DUP IF >R 2DROP R> THEN TO error
 target DRAW-TO
 context HW-OWNER ! TRUE context HW>OPEN + ! FALSE context HW>CLOSED + !
 closes context HW>CLOSES-BEFORE + ! 0 context HW>CLEANUP-ERROR + !
 error IF error context HW-FAILED-CLEANUP THEN
 FALSE context HW>FAILED + ! 0 context HW>LAST-ERROR + ! ;
: HW-RESOURCE-CHECK ( context -- context )
 HW-CHECK DUP HW-OWNER @ <> OVER HW>OPEN + @ 0= OR OVER HW>FAILED + @ OR
 IF DROP HW-STATE-ERROR THROW THEN ;
: HW-CLOSED? ( context -- flag )
 HW-CHECK DUP HW>OPEN + @ 0= IF DROP TRUE EXIT THEN
 HW-RESOURCE-CHECK DUP HW>CLOSED + @ IF DROP TRUE EXIT THEN
 DUP HW>CLOSES-BEFORE + @ HW-NATIVE-CLOSES <> IF TRUE OVER HW>CLOSED + ! THEN HW>CLOSED + @ ;
: HW-ATTACH { context -- }
 context HW-RESOURCE-CHECK DROP
 HW-BINDING @ context = IF EXIT THEN HW-DETACH
 ['] HOST-FRAME DEFER@ context HW>OLD-FRAME + !
 context HW-BINDING ! ['] HW-FRAME-WRAPPER ['] HOST-FRAME DEFER! ;
: HW-PAINT-COUNTERS ( context -- submitted painted-through )
 HW-RESOURCE-CHECK DROP HW-NATIVE-FRAMES ;
: HW-PAINT-WAIT { ms context -- flag }
 context HW-RESOURCE-CHECK DROP ms 0 60001 WITHIN 0= IF HW-ARGUMENT-ERROR THROW THEN
 ms HW-NATIVE-WAIT ;
: (HW-PRESENT) { rgba bytes context -- shown }
 context HW-CLOSED? IF FALSE EXIT THEN
 rgba bytes context HW-SUBMIT HW-NATIVE-SHOW TRUE ;
: HW-PRESENT { rgba bytes context | error -- shown }
 context HW-RESOURCE-CHECK DROP
 rgba bytes context ['] (HW-PRESENT) CATCH DUP IF >R 2DROP DROP R> THEN TO error
 error IF error context HW-FAILED-CLEANUP THEN ;
: (HW-FRAME-WRAPPER) ( rgba bytes -- ) HW-BINDING @ HW-PRESENT DROP ;
' (HW-FRAME-WRAPPER) IS HW-FRAME-WRAPPER
PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
