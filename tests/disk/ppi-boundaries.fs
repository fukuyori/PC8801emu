INCLUDE ./../../src/ppi.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PPI ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /PPI ALLOT $5678 , GUARDED CELL+ CONSTANT PPI-A
CREATE PPI-B /PPI ALLOT CREATE SAVED /PPI ALLOT
VARIABLE EVENTS CREATE VALUES 3 CELLS ALLOT CREATE MASKS 3 CELLS ALLOT
CREATE CONTROLS 3 CELLS ALLOT CREATE PORT-ORDER 3 CELLS ALLOT
: OBSERVE { value mask port ppi -- }
 value VALUES port CELLS + ! mask MASKS port CELLS + !
 ppi PPI-CONTROL@ CONTROLS port CELLS + !
 EVENTS @ 3 < IF port PORT-ORDER EVENTS @ CELLS + ! THEN 1 EVENTS +! ;
\ Table rows: group mode, upper-free, handshake-output, initial-status,
\ A drive with ACK high, A drive with ACK low, input-read without capture.
\ Rows indexed by D6:D5:D4, including both mode2 encoding aliases.
CREATE A-TABLE
0 , $F0 , 0 , 0 , 255 , 255 , 0 ,
0 , $F0 , 0 , 0 , 0 , 0 , $5A ,
1 , $30 , $88 , $80 , 255 , 255 , 0 ,
1 , $C0 , $28 , 0 , 0 , 0 , 0 ,
2 , 0 , $A8 , $80 , 0 , 255 , 0 ,
2 , 0 , $A8 , $80 , 0 , 255 , 0 ,
2 , 0 , $A8 , $80 , 0 , 255 , 0 ,
2 , 0 , $A8 , $80 , 0 , 255 , 0 ,
\ B rows: group mode, handshake-output, initial-status, drive, uncaptured read.
CREATE B-TABLE
0 , 0 , 0 , 255 , 0 , 0 , 0 , 0 , 0 , $A5 ,
1 , 3 , 2 , 255 , 0 , 1 , 3 , 0 , 0 , 0 ,
\ Lower free C by A-handshake/B-handshake: 00,01,10,11.
CREATE LOWER-TABLE $0F , 8 , 7 , 0 ,
: A-FIELD { control field -- n } A-TABLE control $70 AND 4 RSHIFT 7 * field + CELLS + @ ;
: B-FIELD { control field -- n } B-TABLE control 6 AND 1 RSHIFT 5 * field + CELLS + @ ;
: C-FREE { control -- mask }
 control 1 A-FIELD LOWER-TABLE
 control 0 A-FIELD 0<> IF 2 ELSE 0 THEN control 0 B-FIELD + CELLS + @ OR ;
: C-DRIVEN { control -- mask }
 control 8 AND IF 0 ELSE $F0 THEN control 1 AND IF 0 ELSE $0F THEN OR
 control C-FREE AND control 2 A-FIELD OR control 1 B-FIELD OR ;
: C-INITIAL { control pins -- value }
 control C-FREE control C-DRIVEN INVERT AND pins AND
 control 3 A-FIELD OR control 2 B-FIELD OR ;
: A-DRIVEN { control pins -- mask } control pins 64 AND IF 4 ELSE 5 THEN A-FIELD ;
: SNAPSHOT ( -- ) PPI-A SAVED /PPI MOVE ;
: UNCHANGED ( -- ) PPI-A /PPI SAVED /PPI COMPARE 0 S" rejected operation preserves all context bytes" CHECK ;
: DIRTY { control pins -- }
 PPI-A PPI-INIT control PPI-A PPI-MODE!
 $5A 0 PPI-A PPI-INPUT! $A5 1 PPI-A PPI-INPUT! pins 2 PPI-A PPI-INPUT!
 $33 0 PPI-A PPI-WRITE $CC 1 PPI-A PPI-WRITE $55 2 PPI-A PPI-WRITE
 8 0 DO I 2 * 1+ PPI-A PPI-BSR! LOOP ;
: CHECK-CLEARED ( -- )
 3 0 DO I PPI-A PPI-OUTPUT@ 0 S" mode transition clears every output latch" CHECK LOOP
 2 0 DO
  PPI-A PPI>INPUT-LATCH + I CELLS + @ 0 S" mode transition clears input latch" CHECK
  I PPI>IBF PPI-A PPI-FLAG@ 0 S" mode transition clears IBF" CHECK
  I PPI>OBF PPI-A PPI-FLAG@ 1 S" mode transition leaves active-low OBF high" CHECK
  I PPI>INTE PPI-A PPI-FLAG@ 0 S" mode transition clears mode1 INTE" CHECK
  I PPI-A PPI-INTR@ 0 S" mode transition clears interrupt" CHECK
 LOOP
 PPI-A PPI>INTE1 + @ 0 S" mode transition clears INTE1" CHECK
 PPI-A PPI>INTE2 + @ 0 S" mode transition clears INTE2" CHECK ;
: CHECK-PUBLISH { control pins | expected mask -- }
 EVENTS @ 3 S" mode transition publishes all ports once" CHECK
 3 0 DO
  PORT-ORDER I CELLS + @ I S" transition observer order A B C" CHECK
  CONTROLS I CELLS + @ control S" every observer sees committed new control" CHECK
  I CASE
   0 OF control pins A-DRIVEN TO mask 0 ENDOF
   1 OF control 3 B-FIELD TO mask 0 ENDOF
   2 OF control C-DRIVEN TO mask control 3 A-FIELD control 2 B-FIELD OR ENDOF
  ENDCASE mask AND mask 255 XOR OR TO expected
  MASKS I CELLS + @ mask S" observer direction matches independent control table" CHECK
  VALUES I CELLS + @ expected S" observer sees cleared outputs and initial handshake flags" CHECK
  I PPI-A PPI-DRIVE@ mask S" drive mask matches observer and table" CHECK expected S" drive value matches observer and table" CHECK
 LOOP ;
: TRANSITION { from to pins -- }
 from pins DIRTY ['] OBSERVE PPI-A PPI-OBSERVE! 0 EVENTS !
 to PPI-A PPI-MODE!
 PPI-A PPI-CONTROL@ to S" all source-to-target transitions select target control" CHECK
 CHECK-CLEARED to pins CHECK-PUBLISH
 PPI-A PPI>OBSERVER + @ ['] OBSERVE S" transition preserves observer" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" transition leaves observer guard idle" CHECK
 0 PPI-A PPI-INPUT@ $5A S" transition preserves A external pins" CHECK
 1 PPI-A PPI-INPUT@ $A5 S" transition preserves B external pins" CHECK
 2 PPI-A PPI-INPUT@ pins S" transition preserves C external pins" CHECK
 2 PPI-A PPI-READ to pins C-INITIAL S" reset C read uses target status and retained free inputs" CHECK
 0 PPI-A PPI-OBSERVE!
 0 PPI-A PPI-READ to 6 A-FIELD S" target A read does not retain old input latch" CHECK
 1 PPI-A PPI-READ to 4 B-FIELD S" target B read does not retain old input latch" CHECK
 \ Rewriting identical external pins samples low STB after reset, not during it.
 pins 2 PPI-A PPI-INPUT!
 to 0 A-FIELD 2 = to $30 AND $30 = OR pins 16 AND 0= AND IF
  0 PPI>IBF PPI-A PPI-FLAG@ 1 S" next external update captures A low strobe" CHECK
  0 PPI-A PPI-READ $5A S" next sample captures retained A input pins" CHECK
 THEN
 to 6 AND 6 = pins 4 AND 0= AND IF
  1 PPI>IBF PPI-A PPI-FLAG@ 1 S" next external update captures B low strobe" CHECK
  1 PPI-A PPI-READ $A5 S" next sample captures retained B input pins" CHECK
 THEN ;
: TEST-TRANSITIONS ( -- )
 256 128 DO 256 128 DO J I 0 TRANSITION J I 255 TRANSITION LOOP LOOP ;
: RESET-CASE { control pins -- }
 control pins DIRTY ['] OBSERVE PPI-A PPI-OBSERVE! 0 EVENTS ! PPI-A PPI-RESET
 PPI-A PPI-CONTROL@ $9B S" RESET from every control chooses all-input mode0" CHECK
 CHECK-CLEARED $9B pins CHECK-PUBLISH
 0 PPI-A PPI-INPUT@ $5A S" RESET retains external A" CHECK
 1 PPI-A PPI-INPUT@ $A5 S" RESET retains external B" CHECK
 2 PPI-A PPI-INPUT@ pins S" RESET retains external C" CHECK
 PPI-A PPI>OBSERVER + @ ['] OBSERVE S" RESET retains callback" CHECK
 \ Cold INIT deliberately replaces pins/callbacks without notifying old binding.
 0 EVENTS ! PPI-A PPI-INIT EVENTS @ 0 S" cold INIT does not call former observer" CHECK
 PPI-A PPI>OBSERVER + @ 0 S" cold INIT removes observer" CHECK
 3 0 DO I PPI-A PPI-INPUT@ 255 S" cold INIT restores all external pins to default FF" CHECK LOOP
 CHECK-CLEARED ;
: TEST-RESETS ( -- ) 256 128 DO I 0 RESET-CASE I 255 RESET-CASE LOOP ;
VARIABLE THROW-PORT VARIABLE CALLBACK-OP
-7799 CONSTANT CALLBACK-ERROR
: MODE-CALL ( -- ) $C6 PPI-A PPI-MODE! ;
: RESET-CALL ( -- ) PPI-A PPI-RESET ;
: BSR-CALL ( -- ) 9 PPI-A PPI-BSR! ;
: NOTIFY-CALL ( -- ) 0 PPI-A PPI-NOTIFY ;
: INIT-CALL ( -- ) PPI-A PPI-INIT ;
: OBSERVER-CALL ( -- ) 0 PPI-A PPI-OBSERVE! ;
: INPUT-CALL ( -- ) 0 2 PPI-A PPI-INPUT! ;
: WRITE-CALL ( -- ) 55 0 PPI-A PPI-WRITE ;
: READ-CALL ( -- ) 0 PPI-A PPI-READ DROP ;
: THROW-OBSERVER { value mask port ppi -- }
 value mask port ppi OBSERVE port THROW-PORT @ = IF CALLBACK-ERROR THROW THEN ;
: REENTER-OBSERVER ( value mask port ppi -- ) 2DROP 2DROP CALLBACK-OP @ EXECUTE ;
CREATE MUTATORS ' MODE-CALL , ' RESET-CALL , ' BSR-CALL , ' NOTIFY-CALL ,
 ' INIT-CALL , ' OBSERVER-CALL , ' INPUT-CALL , ' WRITE-CALL , ' READ-CALL ,
: TEST-EXCEPTIONS ( -- )
 3 0 DO
  $A0 0 DIRTY I THROW-PORT ! ['] THROW-OBSERVER PPI-A PPI-OBSERVE! 0 EVENTS !
  ['] MODE-CALL CATCH CALLBACK-ERROR S" exception at each mode publication port propagates" CHECK
  EVENTS @ I 1+ S" failing publication skips remaining callbacks" CHECK
  PPI-A PPI-CONTROL@ $C6 S" failed publication still commits new mode" CHECK CHECK-CLEARED
  PPI-A PPI>NOTIFYING + @ 0 S" any observer failure restores guard" CHECK
  0 PPI-A PPI-OBSERVE! PPI-A PPI-RESET PPI-A PPI-CONTROL@ $9B S" reset recovers after publication error" CHECK
 LOOP
 9 0 DO
  $C0 255 DIRTY ['] REENTER-OBSERVER PPI-A PPI-OBSERVE!
  MUTATORS I CELLS + @ CALLBACK-OP !
  ['] MODE-CALL CATCH PPI-REENTRY-ERROR S" every documented mutator rejects same-context observer reentry" CHECK
  PPI-A PPI>NOTIFYING + @ 0 S" reentry at each API restores outer guard" CHECK
  PPI-A PPI-CONTROL@ $C6 S" reentry cannot roll back or overwrite outer mode commit" CHECK
  0 PPI-A PPI-OBSERVE! PPI-A PPI-RESET
 LOOP ;
VARIABLE BAD-REG
: BAD-READ ( -- ) BAD-REG @ PPI-A PPI-READ DROP ;
: BAD-WRITE ( -- ) 0 BAD-REG @ PPI-A PPI-WRITE ;
: BAD-INPUT ( -- ) 0 BAD-REG @ PPI-A PPI-INPUT! ;
: BAD-DRIVE ( -- ) BAD-REG @ PPI-A PPI-DRIVE@ 2DROP ;
: BAD-MODE ( -- ) BAD-REG @ PPI-A PPI-MODE! ;
: CHECK-REJECT { xt -- } xt CATCH PPI-ARGUMENT-ERROR S" invalid argument fails before mutation" CHECK UNCHANGED ;
: TEST-VALIDATION ( -- )
 $C6 0 DIRTY SNAPSHOT
 -1 BAD-REG ! ['] BAD-READ CHECK-REJECT ['] BAD-WRITE CHECK-REJECT ['] BAD-INPUT CHECK-REJECT ['] BAD-DRIVE CHECK-REJECT
 4 BAD-REG ! ['] BAD-READ CHECK-REJECT ['] BAD-WRITE CHECK-REJECT
 3 BAD-REG ! ['] BAD-INPUT CHECK-REJECT ['] BAD-DRIVE CHECK-REJECT
 128 0 DO I BAD-REG ! ['] BAD-MODE CHECK-REJECT LOOP
 \ Byte arguments have deliberate low8 semantics, including negative values.
 $1C6 PPI-A PPI-MODE! PPI-A PPI-CONTROL@ $C6 S" high mode byte bits discarded" CHECK
 -1 PPI-A PPI-MODE! PPI-A PPI-CONTROL@ $FF S" negative mode byte normalizes to FF" CHECK
 $1AB 0 PPI-A PPI-WRITE 0 PPI-A PPI-OUTPUT@ $AB S" output data normalized to byte" CHECK
 -1 0 PPI-A PPI-INPUT! 0 PPI-A PPI-INPUT@ $FF S" input pin data normalized to byte" CHECK
 GUARDED @ $1234 S" leading context guard" CHECK GUARDED CELL+ /PPI + @ $5678 S" trailing context guard" CHECK ;
CREATE CALLBACK-SAVED /PPI ALLOT
: GETTER-OBSERVER { value mask port ppi -- }
 ppi CALLBACK-SAVED /PPI MOVE
 ppi PPI-CONTROL@ DROP 0 ppi PPI-OUTPUT@ DROP 1 ppi PPI-INPUT@ DROP
 0 ppi PPI-INTR@ DROP 1 ppi PPI-INTR@ DROP
 3 0 DO I ppi PPI-DRIVE@ 2DROP LOOP
 2 ppi PPI-READ DROP 3 ppi PPI-READ DROP
 ppi /PPI CALLBACK-SAVED /PPI COMPARE 0 S" documented read-only APIs preserve context during observer" CHECK ;
: OTHER-OBSERVER ( value mask port ppi -- ) 2DROP 2DROP $A6 0 PPI-B PPI-WRITE ;
: TEST-GETTERS-OTHER ( -- )
 256 128 DO
  I 0 DIRTY ['] GETTER-OBSERVER PPI-A PPI-OBSERVE! I PPI-A PPI-MODE!
  PPI-A PPI>NOTIFYING + @ 0 S" read-only observer leaves guard idle" CHECK
 LOOP
 PPI-B PPI-INIT $80 PPI-B PPI-MODE!
 $C0 255 DIRTY ['] OTHER-OBSERVER PPI-A PPI-OBSERVE! $80 PPI-A PPI-MODE!
 0 PPI-B PPI-OUTPUT@ $A6 S" observer may update independent PPI context" CHECK
 PPI-A PPI-CONTROL@ $80 S" other-context observer leaves source mode intact" CHECK ;
CREATE INVALID /PPI ALLOT CREATE INVALID-SAVED /PPI ALLOT VARIABLE BAD-CONTEXT
: INVALID-WRITE ( -- ) 1 0 BAD-CONTEXT @ PPI-WRITE ;
: INVALID-READ ( -- ) 0 BAD-CONTEXT @ PPI-READ DROP ;
: INVALID-INPUT ( -- ) 1 0 BAD-CONTEXT @ PPI-INPUT! ;
: INVALID-INPUT@ ( -- ) 0 BAD-CONTEXT @ PPI-INPUT@ DROP ;
: INVALID-OUTPUT@ ( -- ) 0 BAD-CONTEXT @ PPI-OUTPUT@ DROP ;
: INVALID-DRIVE ( -- ) 0 BAD-CONTEXT @ PPI-DRIVE@ 2DROP ;
: INVALID-CONTROL ( -- ) BAD-CONTEXT @ PPI-CONTROL@ DROP ;
: INVALID-INTR ( -- ) 0 BAD-CONTEXT @ PPI-INTR@ DROP ;
: INVALID-OBSERVE ( -- ) 0 BAD-CONTEXT @ PPI-OBSERVE! ;
: INVALID-MODE ( -- ) $80 BAD-CONTEXT @ PPI-MODE! ;
: INVALID-RESET ( -- ) BAD-CONTEXT @ PPI-RESET ;
: INVALID-NOTIFY ( -- ) 0 BAD-CONTEXT @ PPI-NOTIFY ;
CREATE INVALID-OPS ' INVALID-WRITE , ' INVALID-READ , ' INVALID-INPUT , ' INVALID-INPUT@ ,
 ' INVALID-OUTPUT@ , ' INVALID-DRIVE , ' INVALID-CONTROL , ' INVALID-INTR ,
 ' INVALID-OBSERVE , ' INVALID-MODE , ' INVALID-RESET , ' INVALID-NOTIFY ,
: TEST-INVALID-CONTEXT ( -- )
 INVALID /PPI $A9 FILL 0 INVALID ! INVALID INVALID-SAVED /PPI MOVE SNAPSHOT
 2 0 DO I IF INVALID ELSE 0 THEN BAD-CONTEXT !
  12 0 DO
   INVALID-OPS I CELLS + @ CATCH PPI-STATE-ERROR S" public API rejects null or invalid marker" CHECK
   INVALID /PPI INVALID-SAVED /PPI COMPARE 0 S" invalid context is never partially initialized" CHECK
   UNCHANGED
  LOOP
 LOOP ;
TEST-TRANSITIONS TEST-RESETS TEST-EXCEPTIONS TEST-VALIDATION TEST-GETTERS-OTHER TEST-INVALID-CONTEXT
TEST-END BYE
