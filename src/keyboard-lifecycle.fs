\ Keyboard lifetime ownership. Independent MIT; no native queue drain.
BASE @ GET-CURRENT GET-ORDER
[UNDEFINED] PC88-KEYBOARD-PUMP [IF] INCLUDE ./keyboard-pump.fs [THEN]
[UNDEFINED] PC88-KEYBOARD-IO [IF] INCLUDE ./keyboard-io.fs [THEN]
[UNDEFINED] PC88-HOST-WINDOW [IF] INCLUDE ./host-window.fs [THEN]
ONLY FORTH DEFINITIONS DECIMAL
VOCABULARY PC88-KEYBOARD-LIFECYCLE
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED
ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-NATIVE
ALSO PC88-KEYBOARD-CONTROL ALSO PC88-KEYBOARD-PUMP ALSO PC88-KEYBOARD-IO
ALSO PC88-HOST-WINDOW ALSO PC88-KEYBOARD-LIFECYCLE DEFINITIONS
-9350 CONSTANT KL-STATE-ERROR -9351 CONSTANT KL-ARGUMENT-ERROR
-9352 CONSTANT KL-OWNER-ERROR -9353 CONSTANT KL-PROOF-ERROR
-9354 CONSTANT KL-REENTRY-ERROR
0 CONSTANT KL>MARK 1 CELLS CONSTANT KL>INPUT 2 CELLS CONSTANT KL>FRONT
3 CELLS CONSTANT KL>BACKEND 4 CELLS CONSTANT KL>HOST 5 CELLS CONSTANT KL>NATIVE
6 CELLS CONSTANT KL>PUMP 7 CELLS CONSTANT KL>IO 8 CELLS CONSTANT KL>WINDOW
9 CELLS CONSTANT KL>GENERATION 10 CELLS CONSTANT KL>STAGE
11 CELLS CONSTANT KL>BUSY 12 CELLS CONSTANT KL>ERROR
13 CELLS CONSTANT /KEYBOARD-LIFECYCLE
/KEYBOARD-LIFECYCLE CONSTANT /KL
: KL-CHECK ( lifecycle -- lifecycle ) DUP 0= IF KL-STATE-ERROR THROW THEN
 DUP KL>MARK + @ OVER <> IF KL-STATE-ERROR THROW THEN ;
: KL-ERROR@ ( lifecycle -- error ) KL-CHECK KL>ERROR + @ ;
: KL-STAGE@ ( lifecycle -- stage ) KL-CHECK KL>STAGE + @ ;
: KL-OVERLAP { address bytes lifecycle -- }
 address bytes lifecycle /KL KH-OVERLAP? IF KL-ARGUMENT-ERROR THROW THEN ;
: KL-LINKS { lifecycle | input host native pump binding window -- }
 lifecycle KL-CHECK DROP lifecycle KL>INPUT + @ KI-CHECK TO input
 lifecycle KL>HOST + @ KH-CHECK TO host lifecycle KL>NATIVE + @ KN-CHECK TO native
 lifecycle KL>PUMP + @ KIP-CHECK TO pump lifecycle KL>IO + @ KIO-CHECK TO binding
 lifecycle KL>WINDOW + @ HW-CHECK TO window
 pump KIP>MODE + @ 0 3 WITHIN 0= IF KL-STATE-ERROR THROW THEN
 input KI>FRONT + @ lifecycle KL>FRONT + @ <> input KI>BACKEND + @ lifecycle KL>BACKEND + @ <> OR
 host KH>KEYBOARD + @ lifecycle KL>FRONT + @ <> OR native KN>HOST + @ host <> OR
 pump KIP>INPUT + @ input <> OR pump KIP>NATIVE + @ native <> OR pump KIP>HOST + @ host <> OR
 binding KIO>INPUT + @ input <> OR input KI>GENERATION + @ lifecycle KL>GENERATION + @ <> OR
 pump KIP>GENERATION + @ lifecycle KL>GENERATION + @ <> OR
 binding KIO>GENERATION + @ lifecycle KL>GENERATION + @ <> OR
 IF KL-OWNER-ERROR THROW THEN
 input KI>HOST + @ DUP 0<> SWAP host <> AND IF KL-OWNER-ERROR THROW THEN
 input KI>BUSY + @ host KH>BUSY + @ OR native KN>BUSY + @ OR pump KIP>BUSY + @ OR
 IF KL-REENTRY-ERROR THROW THEN
 lifecycle KL>FRONT + @ KB-CHECK DROP lifecycle KL>BACKEND + @ KB-CHECK DROP ;
: KL-INIT { pump binding window lifecycle | input host native -- }
 SCHED-IDLE lifecycle 0= IF KL-ARGUMENT-ERROR THROW THEN
 pump KIP-CHECK DROP binding KIO-CHECK DROP window HW-CHECK DROP
 pump KIP>INPUT + @ KI-CHECK TO input pump KIP>HOST + @ KH-CHECK TO host
 pump KIP>NATIVE + @ KN-CHECK TO native
 pump KIP>MODE + @ 0 3 WITHIN 0= IF KL-STATE-ERROR THROW THEN
 binding KIO>INPUT + @ input <> native KN>HOST + @ host <> OR
 host KH-KEYBOARD@ input KI>FRONT + @ <> OR
 input KI>GENERATION + @ pump KIP>GENERATION + @ <> OR
 input KI>GENERATION + @ binding KIO>GENERATION + @ <> OR IF KL-OWNER-ERROR THROW THEN
 input KI>HOST + @ DUP 0<> SWAP host <> AND IF KL-OWNER-ERROR THROW THEN
 input KI>FRONT + @ KB-CHECK DROP input KI-BACKEND@ DROP
 input KI>BUSY + @ host KH>BUSY + @ OR native KN>BUSY + @ OR pump KIP>BUSY + @ OR
 IF KL-REENTRY-ERROR THROW THEN
 lifecycle /KL input /KEYBOARD-CONTROL KH-OVERLAP? IF KL-ARGUMENT-ERROR THROW THEN
 input /KEYBOARD-CONTROL lifecycle KL-OVERLAP host /KEYBOARD-HOST lifecycle KL-OVERLAP
 native /KEYBOARD-NATIVE lifecycle KL-OVERLAP pump /KEYBOARD-PUMP lifecycle KL-OVERLAP
 binding /KEYBOARD-IO lifecycle KL-OVERLAP window /HOST-WINDOW lifecycle KL-OVERLAP
 host KH>MAP + @ KH-SCANS lifecycle KL-OVERLAP
 window HW>STAGING + @ window HW>CAPACITY + @ lifecycle KL-OVERLAP
 input KI>FRONT + @ /KEYBOARD lifecycle KL-OVERLAP input KI>BACKEND + @ /KEYBOARD lifecycle KL-OVERLAP
 lifecycle KL>MARK + @ lifecycle = IF lifecycle KL>BUSY + @ lifecycle KL>STAGE + @ 2 < OR IF KL-STATE-ERROR THROW THEN THEN
 \ Cache links only after the caller has provided valid component pointers.
 lifecycle /KL ERASE lifecycle lifecycle KL>MARK + ! input lifecycle KL>INPUT + !
 input KI>FRONT + @ lifecycle KL>FRONT + ! input KI>BACKEND + @ lifecycle KL>BACKEND + !
 host lifecycle KL>HOST + ! native lifecycle KL>NATIVE + ! pump lifecycle KL>PUMP + !
 binding lifecycle KL>IO + ! window lifecycle KL>WINDOW + ! input KI>GENERATION + @ lifecycle KL>GENERATION + !
 lifecycle KL-LINKS 1 lifecycle KL>STAGE + ! ;
: KL-SLOT-PROOF { slot input | record -- }
 slot KS>OWNER + @ input <> slot KS>GENERATION + @ input KI>GENERATION + @ <> OR
 slot KS>ID + @ 0<= OR IF KL-PROOF-ERROR THROW THEN
 E-COUNT @ 0 ?DO I E-ENTRY TO record record E-SERIAL + @ slot KS>ID + @ = IF
  record E-XT + @ ['] KI-FIRE <> record E-PAYLOAD + @ slot <> OR
  record E-TIME + @ slot KS>AT + @ <> OR record E-CLASS + @ E-CPU-NOTIFY <> OR record E-DEVICE + @ 0<> OR
  IF KL-PROOF-ERROR THROW THEN UNLOOP EXIT THEN LOOP KL-PROOF-ERROR THROW ;
: KL-PENDING-PROOF { lifecycle | input slot count -- }
 lifecycle KL>INPUT + @ TO input 0 TO count
 KI-CAPACITY 0 DO I input KI-SLOT TO slot slot KS>USED + @ IF
  slot input KL-SLOT-PROOF count 1+ TO count THEN LOOP
 count input KI>COUNT + @ <> IF KL-PROOF-ERROR THROW THEN ;
: (KL-DEARM) { lifecycle | input host pump slot -- }
 lifecycle KL>INPUT + @ TO input lifecycle KL>HOST + @ TO host lifecycle KL>PUMP + @ TO pump
 SCHED-STOP 0 pump KIP>MODE + !
 KI-CAPACITY 0 DO I input KI-SLOT TO slot slot KS>USED + @ IF
  slot KS>ID + @ E-CANCEL 0= IF KL-PROOF-ERROR THROW THEN slot KI-FREE THEN LOOP
 lifecycle KL>IO + @ KIO-DETACH
 KI-BINDING @ input = IF input KI-DETACH ELSE 0 input KI>HOST + ! THEN
 FALSE input KI>READY + ! 2 lifecycle KL>STAGE + ! ;
: KL-DEARM { lifecycle | error -- }
 SCHED-IDLE lifecycle KL-CHECK DROP lifecycle KL>BUSY + @ IF KL-REENTRY-ERROR THROW THEN
 lifecycle KL-LINKS lifecycle KL-PENDING-PROOF
 TRUE lifecycle KL>BUSY + ! lifecycle ['] (KL-DEARM) CATCH DUP IF NIP THEN TO error
 FALSE lifecycle KL>BUSY + ! error IF lifecycle KL>ERROR + @ 0= IF error lifecycle KL>ERROR + ! THEN error THROW THEN ;
SET-ORDER SET-CURRENT BASE !
