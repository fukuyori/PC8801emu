\ Artificial event queue and mocked lifecycle only; no physical window.
INCLUDE ./../examples/keyboard-demo.fs
INCLUDE ./../tests/support/assert.fs
ONLY FORTH ALSO GRAPHICS ALSO PC88-HOST ALSO PC88-HOST-WINDOW ALSO PC88-KEYBOARD
ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-NATIVE ALSO PC88-KEYBOARD-DEMO ALSO PC88-TEST DEFINITIONS DECIMAL
VARIABLE MOCK-STEP VARIABLE MOCK-SHOWS VARIABLE MOCK-CLOSES VARIABLE MOCK-CLOSED VARIABLE MOCK-FAIL
VARIABLE CLOSE-AFTER
VARIABLE OLD-FRAME
VARIABLE OLD-NEXT VARIABLE OLD-RESYNC VARIABLE REPLACE-INPUT
: OTHER-NEXT ( -- false ) FALSE ; : OTHER-RESYNC ( addr -- ) DROP ;
: M-OPEN ( w h -- ) 2DROP ;
: M-SHOW ( -- ) 1 MOCK-SHOWS +! CLOSE-AFTER @ IF 1 MOCK-CLOSED ! THEN
 REPLACE-INPUT @ IF ['] OTHER-NEXT IS KN-NEXT ['] OTHER-RESYNC IS KN-RESYNC THEN
 MOCK-FAIL @ 1 = IF -1234 THROW THEN ;
: M-CLOSE ( -- ) 1 MOCK-CLOSES +! MOCK-FAIL @ 3 = IF -1236 THROW THEN ;
: M-CLOSED ( -- n ) MOCK-CLOSED @ ;
: M-FRAMES ( -- submitted painted ) MOCK-SHOWS @ DUP ;
: M-WAIT ( ms -- flag ) DROP TRUE ;
: M-YES ( -- flag ) TRUE ; : M-SUPPORTED ( scan -- flag ) DROP TRUE ;
: M-NEXT ( -- scan kind true | false )
 MOCK-FAIL @ 2 = IF -1235 THROW THEN
 MOCK-STEP @ 7 >= IF FALSE EXIT THEN
 MOCK-STEP @ 1 MOCK-STEP +!
 CASE 0 OF 4 1 ENDOF 1 OF 4 2 ENDOF
 2 OF 40 1 ENDOF 3 OF 88 1 ENDOF 4 OF 40 2 ENDOF 5 OF 88 2 ENDOF
 6 OF 0 3 ENDOF ENDCASE TRUE ;
: M-RESYNC ( addr -- ) DUP 32 ERASE 2 OVER 9 + C! DROP ;
: MOCKS ( -- )
 ['] M-YES IS HW-NATIVE-AVAILABLE? ['] M-OPEN IS HW-NATIVE-OPEN
 ['] M-SHOW IS HW-NATIVE-SHOW ['] M-CLOSE IS HW-NATIVE-CLOSE
 ['] M-CLOSED IS HW-NATIVE-CLOSES ['] M-FRAMES IS HW-NATIVE-FRAMES ['] M-WAIT IS HW-NATIVE-WAIT
 ['] M-NEXT IS KD-RAW-NEXT ['] M-RESYNC IS KD-RAW-RESYNC
 ['] M-YES IS KN-AVAILABLE? ['] M-SUPPORTED IS KN-SUPPORTED?
 0 MOCK-STEP ! 0 MOCK-SHOWS ! 0 MOCK-CLOSES ! 0 MOCK-CLOSED ! 0 MOCK-FAIL ! 0 CLOSE-AFTER ! 0 REPLACE-INPUT ! ;
: INPUT-SAME ( -- )
 ['] KN-NEXT DEFER@ OLD-NEXT @ S" prior native event provider restored" CHECK
 ['] KN-RESYNC DEFER@ OLD-RESYNC @ S" prior native snapshot provider restored" CHECK
 KD-INPUT-BOUND @ FALSE S" input ownership released" CHECK ;
: RUN-DEMO ( -- ) 3 0 KEYBOARD-DEMO ;
: PIXEL ( x y -- rgba ) 640 * + 4 * KD-RGBA + L@ ;
' HOST-FRAME DEFER@ OLD-FRAME !
' KN-NEXT DEFER@ OLD-NEXT ! ' KN-RESYNC DEFER@ OLD-RESYNC !
KD-PREPARE KD-DRAW
KD-MAPPED 93 S" selected full US profile has 93 physical scans" CHECK
KD-TARGETS 90 S" standard keyboard has 90 virtual targets" CHECK
INPUT-SAME
81 25 PIXEL $FF606060 S" released matrix cell gray" CHECK
KB-PAD0 KD-KEYS KB-PRESS KD-DRAW
81 25 PIXEL $FF30D030 S" held matrix cell green" CHECK
145 25 PIXEL $FF606060 S" neighbor cell remains released" CHECK
MOCKS RUN-DEMO
INPUT-SAME
KD-RAW-COUNT @ 7 S" artificial raw queue counted separately" CHECK
KD-RESYNCS @ 1 S" resync uses native snapshot path" CHECK
KD-EDGES @ 5 S" A Return and snapshot target edges aggregate" CHECK
KD-RETURN-MAX @ 2 S" both Return sources observed even in one poll" CHECK
KD-PRESSES KB-RETURN CELLS + @ 1 S" Return aggregate press only once" CHECK
KD-RELEASES KB-RETURN CELLS + @ 1 S" Return aggregate release only once" CHECK
KB-YEN KD-KEYS KB-HELD? TRUE S" mock snapshot adopts Insert substitute" CHECK
MOCK-SHOWS @ 3 S" frame bound honored" CHECK
HW-OWNER @ 0 S" owner cleaned after bound" CHECK HW-BINDING @ 0 S" binding cleaned after bound" CHECK
' HOST-FRAME DEFER@ OLD-FRAME @ S" previous host frame restored" CHECK
MOCKS 1 CLOSE-AFTER ! RUN-DEMO
INPUT-SAME
MOCK-SHOWS @ 1 S" closed window never reopened by later SHOW" CHECK
KD-CLOSED @ TRUE S" close reason observed" CHECK
MOCKS 1 MOCK-FAIL ! ' RUN-DEMO CATCH -1234 S" upload error preserved" CHECK
INPUT-SAME
HW-OWNER @ 0 S" upload exception cleanup" CHECK
MOCKS 2 MOCK-FAIL ! ' RUN-DEMO CATCH -1235 S" raw input exception preserved" CHECK
INPUT-SAME
KD-HOST KH-FAILED? TRUE S" failed native chain remains diagnosed" CHECK
KD-HOST KH>BUSY + @ 0 S" host guard released after exception" CHECK
KD-NATIVE KN>BUSY + @ 0 S" native guard released after exception" CHECK
HW-OWNER @ 0 S" input exception cleanup owner" CHECK
HW-BINDING @ 0 S" input exception cleanup binding" CHECK
' HOST-FRAME DEFER@ OLD-FRAME @ S" exception restores prior host frame" CHECK
MOCKS 3 MOCK-FAIL ! ' RUN-DEMO CATCH -1236 S" cleanup error propagated" CHECK
INPUT-SAME
HW-OWNER @ KD-WINDOW S" failed cleanup retains recoverable window owner" CHECK
0 MOCK-FAIL ! KD-WINDOW HW-CLOSE
HW-OWNER @ 0 S" explicit retry recovers failed cleanup" CHECK
MOCKS TRUE REPLACE-INPUT ! RUN-DEMO
' KN-NEXT DEFER@ ' OTHER-NEXT S" replacement event provider retained" CHECK
' KN-RESYNC DEFER@ ' OTHER-RESYNC S" replacement snapshot provider retained" CHECK
KD-INPUT-BOUND @ FALSE S" replacement does not retain demo ownership" CHECK
OLD-NEXT @ IS KN-NEXT OLD-RESYNC @ IS KN-RESYNC
\ Shift/Ctrl sides, ignored Alt, F8 GRAPH+A, and latch transitions in one poll.
CREATE SPECIAL-EVENTS
 225 , 1 , 229 , 1 , 225 , 2 , 229 , 2 ,
 224 , 1 , 228 , 1 , 224 , 2 , 228 , 2 ,
 226 , 1 , 230 , 1 , 226 , 2 , 230 , 2 ,
 65 , 1 , 65 , 2 ,
 65 , 1 , 4 , 1 , 4 , 2 , 65 , 2 ,
 63 , 1 , 63 , 2 , 63 , 1 , 63 , 2 ,
 64 , 1 , 64 , 2 , 64 , 1 , 64 , 2 ,
 68 , 1 , 68 , 2 , 69 , 1 , 69 , 2 , 77 , 1 , 77 , 2 ,
 75 , 1 , 75 , 2 , 78 , 1 , 78 , 2 ,
 58 , 1 , 58 , 2 , 59 , 1 , 59 , 2 , 60 , 1 , 60 , 2 ,
 61 , 1 , 61 , 2 , 62 , 1 , 62 , 2 ,
HERE SPECIAL-EVENTS - 2 CELLS / CONSTANT SPECIAL-EVENT-COUNT
VARIABLE SPECIAL-POS
: SPECIAL-NEXT ( -- scan kind true | false )
 SPECIAL-POS @ SPECIAL-EVENT-COUNT >= IF FALSE EXIT THEN
 SPECIAL-POS @ 12 = IF
  KD-PRESSES KB-GRAPH CELLS + @ 0 S" ignored Alt group produces no GRAPH press" CHECK
  KB-GRAPH KD-KEYS KB-HELD? FALSE S" ignored Alt leaves GRAPH released" CHECK
  KB-CTRL KD-KEYS KB-HELD? FALSE S" ignored Alt leaves CTRL released" CHECK
 THEN
 SPECIAL-EVENTS SPECIAL-POS @ 2* CELLS + DUP @ SWAP CELL+ @
 1 SPECIAL-POS +! TRUE ;
: CHECK-SPECIAL { id -- }
 KD-PRESSES id CELLS + @ 1 S" selected special target switched on once" CHECK
 KD-RELEASES id CELLS + @ 1 S" selected special target switched off once" CHECK
 id KD-KEYS KB-HELD? FALSE S" selected special target ends off" CHECK ;
: TEST-SPECIAL ( -- )
 MOCKS 0 SPECIAL-POS ! ['] SPECIAL-NEXT IS KD-RAW-NEXT RUN-DEMO INPUT-SAME
 KD-RAW-COUNT @ 46 S" all synthetic physical edges consumed" CHECK
 KD-EDGES @ 34 S" physical and virtual transition counts differ as expected" CHECK
 KD-SHIFT-MAX @ 2 S" left and right Shift maximum captured within one batch" CHECK
 KD-CTRL-MAX @ 2 S" left and right Ctrl maximum captured within one batch" CHECK
 KD-GRAPH-MAX @ 1 S" F8 is the sole GRAPH source" CHECK
 KB-SHIFT CHECK-SPECIAL KB-CTRL CHECK-SPECIAL KB-KANA CHECK-SPECIAL KB-CAPS CHECK-SPECIAL
 KB-STOP CHECK-SPECIAL KB-COPY CHECK-SPECIAL KB-HELP CHECK-SPECIAL
 KB-ROLL-UP CHECK-SPECIAL KB-ROLL-DOWN CHECK-SPECIAL
 KB-F1 CHECK-SPECIAL KB-F2 CHECK-SPECIAL KB-F3 CHECK-SPECIAL KB-F4 CHECK-SPECIAL KB-F5 CHECK-SPECIAL
 KD-PRESSES KB-GRAPH CELLS + @ 2 S" GRAPH activates for F8 alone and F8+A" CHECK
 KD-RELEASES KB-GRAPH CELLS + @ 2 S" GRAPH releases with F8" CHECK
 16 0 DO I KD-KEYS KB-ROW@ 255 S" all matrix rows finish released including latches" CHECK LOOP
 KD-DRAW 337 201 PIXEL $FF606060 S" GRAPH cell finishes gray" CHECK ;
TEST-SPECIAL
0 KD-LOGGED ! 0 KD-DROPPED !
: FILL-LOG ( -- ) 520 0 DO KD-LOG? DROP LOOP ; FILL-LOG
KD-LOGGED @ 512 S" verbose event records bounded" CHECK KD-DROPPED @ 8 S" excess logs counted" CHECK
WINDOW-OPEN? FALSE S" checks never open native window" CHECK
TEST-END BYE
