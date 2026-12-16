\ Combined callback-order CPU/DMA diagnostic ring. Independent MIT code.
\ Load before ordinary CPU/text modules; existing BT/DT API and buffers unchanged.
[UNDEFINED] PC88-BUS-TRACE [IF] INCLUDE ./z80/bus-trace.fs [THEN]
[UNDEFINED] PC88-DMA-TRACE [IF] INCLUDE ./dma-trace.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-BUS-DMA-TRACE
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-TEXT-DMA ALSO PC88-BUS-TRACE ALSO PC88-DMA-TRACE ALSO PC88-BUS-DMA-TRACE DEFINITIONS
-9370 CONSTANT XT-STATE-ERROR -9371 CONSTANT XT-ARGUMENT-ERROR
-9372 CONSTANT XT-OWNER-ERROR -9373 CONSTANT XT-REENTRY-ERROR
0 CONSTANT XT>MARK 1 CELLS CONSTANT XT>DATA 2 CELLS CONSTANT XT>CAPACITY
3 CELLS CONSTANT XT>HEAD 4 CELLS CONSTANT XT>COUNT 5 CELLS CONSTANT XT>DROPPED
6 CELLS CONSTANT /XT
0 CONSTANT XTR>TAG 1 CELLS CONSTANT XTR>PAYLOAD
0 CONSTANT XT-CPU 1 CONSTANT XT-DMA 10 CELLS CONSTANT /XT-RECORD
VARIABLE XT-ACTIVE 0 XT-ACTIVE !
: XT-CHECK ( trace -- trace ) DUP 0= IF XT-STATE-ERROR THROW THEN
 DUP XT>MARK + @ OVER <> IF XT-STATE-ERROR THROW THEN ;
: XT-IDLE ( -- ) CPU-RUNNING @ Z80-TRACE-BUSY @ OR TD-TRACE-BUSY @ OR IF XT-REENTRY-ERROR THROW THEN ;
: XT-OVERLAP? { a na b nb -- flag }
 a b U< IF b a - na U< ELSE a b - nb U< THEN ;
: XT-FOREIGN-OVERLAP? { address bytes | owner -- flag }
 BT-ACTIVE @ TO owner owner IF
  address bytes owner /BT XT-OVERLAP?
  address bytes owner BT>DATA + @ owner BT>CAPACITY + @ /BT-RECORD * XT-OVERLAP? OR IF TRUE EXIT THEN THEN
 DT-ACTIVE @ TO owner owner IF
  address bytes owner /DT XT-OVERLAP?
  address bytes owner DT>DATA + @ owner DT>CAPACITY + @ /DT-RECORD * XT-OVERLAP? OR IF TRUE EXIT THEN THEN FALSE ;
: XT-INIT { data capacity trace -- }
 XT-IDLE trace 0= data 0= OR capacity 1 4097 WITHIN 0= OR IF XT-ARGUMENT-ERROR THROW THEN
 trace XT-ACTIVE @ = IF XT-OWNER-ERROR THROW THEN
 trace /XT XT-FOREIGN-OVERLAP? data capacity /XT-RECORD * XT-FOREIGN-OVERLAP? OR IF XT-OWNER-ERROR THROW THEN

 data capacity /XT-RECORD * trace /XT XT-OVERLAP? IF XT-ARGUMENT-ERROR THROW THEN
 XT-ACTIVE @ ?DUP IF { active -- }
  data capacity /XT-RECORD * active /XT XT-OVERLAP?
  trace /XT active /XT XT-OVERLAP? OR
  data capacity /XT-RECORD * active XT>DATA + @ active XT>CAPACITY + @ /XT-RECORD * XT-OVERLAP? OR
  trace /XT active XT>DATA + @ active XT>CAPACITY + @ /XT-RECORD * XT-OVERLAP? OR
  IF XT-OWNER-ERROR THROW THEN
 THEN
 trace /XT ERASE trace trace XT>MARK + ! data trace XT>DATA + ! capacity trace XT>CAPACITY + ! ;
: XT-COUNT@ ( trace -- count ) XT-CHECK XT>COUNT + @ ;
: XT-DROPPED@ ( trace -- count ) XT-CHECK XT>DROPPED + @ ;
: XT-CLEAR { trace -- } XT-IDLE trace XT-CHECK DROP
 0 trace XT>HEAD + ! 0 trace XT>COUNT + ! 0 trace XT>DROPPED + ! ;
: XT-ENTRY { index trace -- record } trace XT>DATA + @ index /XT-RECORD * + ;
: XT-SLOT { trace | entry -- entry-or0 }
 trace XT-COUNT@ trace XT>CAPACITY + @ = IF
  trace XT-DROPPED@ TIME-MAX < IF 1 trace XT>DROPPED + +! THEN 0 EXIT THEN
 trace XT>HEAD + @ trace XT-COUNT@ + trace XT>CAPACITY + @ MOD trace XT-ENTRY ;
: XT-CPU-RECORD { kind address base-t start-t end-t | trace cpu hz start-ns end-ns entry payload -- }
 XT-ACTIVE @ XT-CHECK TO trace
 ACTIVE-CPU @ DUP MAIN-CPU = IF DROP 0 TO cpu MAIN-HZ TO hz
 ELSE SUB-CPU = IF 1 TO cpu SUB-HZ TO hz ELSE XT-STATE-ERROR THROW THEN THEN
 kind 0 5 WITHIN 0= address 0 65536 WITHIN 0= OR base-t 0<= OR
 start-t 0< OR end-t start-t < OR IF XT-ARGUMENT-ERROR THROW THEN
 end-t start-t - base-t < IF XT-ARGUMENT-ERROR THROW THEN
 start-t hz T>NS TO start-ns end-t hz T>NS TO end-ns
 trace XT-SLOT TO entry entry 0= IF EXIT THEN entry XTR>PAYLOAD + TO payload
 XT-CPU entry XTR>TAG + ! cpu payload BTR>CPU + ! kind payload BTR>KIND + !
 address payload BTR>ADDRESS + ! base-t payload BTR>BASE + ! start-t payload BTR>START + ! end-t payload BTR>END + !
 end-t start-t - base-t - payload BTR>ADDED + !
 start-ns payload BTR>START-NS + ! end-ns payload BTR>END-NS + ! 1 trace XT>COUNT + +! ;
: XT-DMA-RECORD { address transfer terminal source row | trace entry payload -- }
 XT-ACTIVE @ XT-CHECK TO trace trace XT-SLOT TO entry entry 0= IF EXIT THEN
 entry XTR>PAYLOAD + TO payload XT-DMA entry XTR>TAG + !
 row payload DTR>ROW + ! address payload DTR>ADDRESS + ! transfer payload DTR>TRANSFER + !
 terminal payload DTR>TERMINAL + ! source payload DTR>SOURCE + ! 0 payload 8 CELLS + !
 row TD-SCOPE-ROW @ = IF
  1 payload DTR>MARKER + ! TD-SCOPE-AT @ payload DTR>AT + ! TD-SCOPE-APPLIED @ payload DTR>APPLIED + !
 ELSE 0 payload DTR>MARKER + ! -1 payload DTR>AT + ! -1 payload DTR>APPLIED + ! THEN
 1 trace XT>COUNT + +! ;
: XT-ATTACH { trace -- }
 XT-IDLE trace XT-CHECK DROP XT-ACTIVE @ BT-ACTIVE @ OR DT-ACTIVE @ OR IF XT-OWNER-ERROR THROW THEN
 ['] Z80-BUS-OBSERVER DEFER@ ['] (NO-Z80-BUS-OBSERVER) <>
 ['] TD-BYTE-OBSERVER DEFER@ ['] (NO-TD-BYTE-OBSERVER) <> OR IF XT-OWNER-ERROR THROW THEN
 trace XT-ACTIVE ! ['] XT-CPU-RECORD IS Z80-BUS-OBSERVER ['] XT-DMA-RECORD IS TD-BYTE-OBSERVER ;
: XT-DETACH { trace -- }
 XT-IDLE trace XT-CHECK DROP trace XT-ACTIVE @ <>
 ['] Z80-BUS-OBSERVER DEFER@ ['] XT-CPU-RECORD <> OR
 ['] TD-BYTE-OBSERVER DEFER@ ['] XT-DMA-RECORD <> OR IF XT-OWNER-ERROR THROW THEN
 ['] (NO-Z80-BUS-OBSERVER) IS Z80-BUS-OBSERVER
 ['] (NO-TD-BYTE-OBSERVER) IS TD-BYTE-OBSERVER 0 XT-ACTIVE ! ;
: XT-POP { destination trace | source -- flag }
 XT-IDLE trace XT-CHECK DROP destination 0= IF XT-ARGUMENT-ERROR THROW THEN
 destination /XT-RECORD XT-FOREIGN-OVERLAP? IF XT-OWNER-ERROR THROW THEN
 destination /XT-RECORD trace /XT XT-OVERLAP?
 destination /XT-RECORD trace XT>DATA + @ trace XT>CAPACITY + @ /XT-RECORD * XT-OVERLAP? OR
 IF XT-ARGUMENT-ERROR THROW THEN
 XT-ACTIVE @ ?DUP IF { active -- }
  destination /XT-RECORD active /XT XT-OVERLAP?
  destination /XT-RECORD active XT>DATA + @ active XT>CAPACITY + @ /XT-RECORD * XT-OVERLAP? OR
  IF XT-OWNER-ERROR THROW THEN
 THEN
 trace XT-COUNT@ 0= IF FALSE EXIT THEN
 trace XT>HEAD + @ trace XT-ENTRY TO source source destination /XT-RECORD MOVE
 trace XT>HEAD + @ 1+ trace XT>CAPACITY + @ MOD trace XT>HEAD + ! -1 trace XT>COUNT + +! TRUE ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
