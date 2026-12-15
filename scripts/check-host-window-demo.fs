\ Pure artificial fixture and mocked lifecycle checks. Never opens an OS window.
INCLUDE ./../examples/host-window-demo.fs
INCLUDE ./../tests/support/assert.fs
ONLY FORTH ALSO GRAPHICS ALSO PC88-HOST ALSO PC88-HOST-WINDOW ALSO PC88-WINDOW-DEMO ALSO PC88-TEST DEFINITIONS DECIMAL
VARIABLE MOCK-SHOWS VARIABLE MOCK-CLOSE-COUNT VARIABLE MOCK-CLOSE-AFTER VARIABLE MOCK-CLOSES VARIABLE MOCK-FAIL
VARIABLE ORIGINAL-FRAME
: MOCK-OPEN ( w h -- ) 2DROP ;
: MOCK-SHOW ( -- )
 1 MOCK-SHOWS +! MOCK-FAIL @ IF -1234 THROW THEN
 MOCK-SHOWS @ MOCK-CLOSE-AFTER @ = IF 1 MOCK-CLOSE-COUNT ! THEN ;
: MOCK-CLOSE ( -- ) 1 MOCK-CLOSES +! ;
: MOCK-CLOSED ( -- n ) MOCK-CLOSE-COUNT @ ;
: MOCK-FRAMES ( -- submitted painted ) MOCK-SHOWS @ DUP ;
: MOCK-WAIT ( ms -- flag ) DROP TRUE ;
: CAPABLE ( -- flag ) TRUE ;
: USE-MOCKS ( -- )
 ['] CAPABLE IS HW-NATIVE-AVAILABLE? ['] MOCK-OPEN IS HW-NATIVE-OPEN
 ['] MOCK-SHOW IS HW-NATIVE-SHOW ['] MOCK-CLOSE IS HW-NATIVE-CLOSE
 ['] MOCK-CLOSED IS HW-NATIVE-CLOSES ['] MOCK-FRAMES IS HW-NATIVE-FRAMES ['] MOCK-WAIT IS HW-NATIVE-WAIT
 0 MOCK-SHOWS ! 0 MOCK-CLOSE-COUNT ! 0 MOCK-CLOSE-AFTER ! 0 MOCK-CLOSES ! 0 MOCK-FAIL ! ;
: PIXEL-INDEX ( x y -- index ) 640 * + ;
: OPAQUE? ( index -- flag ) DUP 3 RSHIFT DEMO-MASK + C@ SWAP 7 AND $80 SWAP RSHIFT AND 0<> ;
: RGB@ ( index -- rgb )
 4 * DEMO-RGBA + DUP C@ 16 LSHIFT OVER 1+ C@ 8 LSHIFT OR SWAP 2 + C@ OR ;
: CHECK-ARTIFICIAL { height -- }
 height DEMO-PREPARE
 8 0 DO I 80 * 40 + height 6 / PIXEL-INDEX DUP OPAQUE? TRUE S" all color bars opaque" CHECK
  RGB@ I CELLS DEMO-COLORS + @ S" expected artificial bar color" CHECK LOOP
 40 height 2/ 24 + PIXEL-INDEX DUP DEMO-PALETTE + C@ 0 S" black panel palette0" CHECK
 DUP OPAQUE? TRUE S" black panel opaque" CHECK RGB@ 0 S" opaque black remains black" CHECK
 184 height 2/ 24 + PIXEL-INDEX DUP DEMO-PALETTE + C@ 0 S" transparent panel also palette0" CHECK
 DUP OPAQUE? FALSE S" transparency represented by mask" CHECK RGB@ 0<> TRUE S" transparent panel reveals checker" CHECK
 0 DEMO-ANIMATE 320 height 2/ 16 + PIXEL-INDEX DUP OPAQUE? TRUE S" moving square source mask set" CHECK
 RGB@ $0000FF S" first square blue" CHECK
 10 DEMO-ANIMATE 320 height 2/ 16 + PIXEL-INDEX OPAQUE? FALSE S" previous square mask cleared" CHECK ;
: RUN-FAIL ( -- ) 200 2 0 WINDOW-DEMO ;
200 CHECK-ARTIFICIAL 400 CHECK-ARTIFICIAL
' HOST-FRAME DEFER@ ORIGINAL-FRAME !
USE-MOCKS 200 2 0 WINDOW-DEMO
MOCK-SHOWS @ 2 S" bounded demo presents exactly two artificial frames" CHECK
MOCK-CLOSES @ 1 S" normal exit closes resources" CHECK
HW-OWNER @ 0 S" normal owner cleared" CHECK HW-BINDING @ 0 S" normal binding cleared" CHECK
' HOST-FRAME DEFER@ ORIGINAL-FRAME @ S" normal demo restores prior host frame callback" CHECK
USE-MOCKS 1 MOCK-CLOSE-AFTER ! 200 5 0 WINDOW-DEMO
MOCK-SHOWS @ 1 S" user close suppresses later frames" CHECK
DEMO-USER-CLOSED @ TRUE S" user close recorded as exit reason" CHECK
USE-MOCKS TRUE MOCK-FAIL !
' RUN-FAIL CATCH -1234 S" demo propagates render exception" CHECK
HW-OWNER @ 0 S" exception cleanup clears owner" CHECK HW-BINDING @ 0 S" exception cleanup clears binding" CHECK
' HOST-FRAME DEFER@ ORIGINAL-FRAME @ S" failed demo restores prior host frame callback" CHECK
WINDOW-OPEN? FALSE S" all demo verification remains non-GUI" CHECK
TEST-END BYE
