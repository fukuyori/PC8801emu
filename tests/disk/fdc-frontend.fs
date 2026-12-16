INCLUDE ./../../src/fdc.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /FDC ALLOT $5678 , GUARDED CELL+ CONSTANT FDC-A
CREATE FDC-B /FDC ALLOT CREATE SAVED /FDC ALLOT
CREATE RAW-RESULT 7 ALLOT CREATE EXPECTED-RESULT $80 C, $21 C, $32 C, $43 C, $54 C, $65 C, $76 C,
VARIABLE BAD-SIZE VARIABLE BAD-ADDR VARIABLE BAD-CONTEXT
: ARTIFICIAL-WAIT ( fdc -- ) DROP ;
: INSTALL-WAIT { fdc -- }
 16 1 DO I FDC-CMD-SPECIFY <> IF ['] ARTIFICIAL-WAIT I fdc FDC-HANDLER! THEN LOOP ;
: PHASE? { expected -- } FDC-A FDC-PHASE@ expected S" exact frontend phase" CHECK ;
: SNAPSHOT ( -- ) FDC-A SAVED /FDC MOVE ;
: UNCHANGED ( -- ) FDC-A /FDC SAVED /FDC COMPARE 0 S" rejected operation keeps complete caller context" CHECK ;
: SEND { opcode fdc | count -- }
 fdc INSTALL-WAIT
 opcode FDC-DECODE FDC-COMMAND-BYTES TO count
 opcode fdc FDC-DATA! count 1 ?DO $20 I + fdc FDC-DATA! LOOP ;
: TEST-ALL-COLLECTION { | id count addr size -- }
 256 0 DO
  FDC-A FDC-INIT FDC-A INSTALL-WAIT I FDC-DECODE TO id id FDC-COMMAND-BYTES TO count
  I FDC-A FDC-DATA!
  count 1 ?DO
   FDC-PHASE-COMMAND PHASE?
   FDC-A FDC-COMMAND@ TO size TO addr size I S" partial input count grows one byte at a time" CHECK
   $20 I + FDC-A FDC-DATA!
  LOOP
  id FDC-CMD-INVALID = IF
   FDC-PHASE-RESULT PHASE? FDC-A FDC-RESULT-REMAINING 1 S" invalid directly queues one result" CHECK
   FDC-A FDC-DATA@ $80 S" invalid opcode returns real invalid80, not success" CHECK
   FDC-PHASE-COMMAND PHASE?
  ELSE id FDC-CMD-SPECIFY = IF
   FDC-PHASE-COMMAND PHASE? FDC-A FDC-SPECIFY-RAW@ $2122 S" Specify commits encoded timing and ND fields" CHECK
   FDC-A FDC-RESULT-REMAINING 0 S" Specify has no invented result byte" CHECK
  ELSE
   FDC-PHASE-EXECUTION PHASE? FDC-A FDC-BACKEND-PENDING? TRUE S" valid operation awaits real backend" CHECK
   FDC-A FDC-COMMAND-ID@ id S" exact accepted command identity" CHECK
   FDC-A FDC-COMMAND@ TO size TO addr size count S" complete command retained for backend" CHECK
   addr C@ I S" original opcode including flags retained" CHECK
   size 1 ?DO addr I + C@ $20 I + S" exact parameter bytes retained" CHECK LOOP
   FDC-A FDC-RESULT-REMAINING 0 S" no fake result for unimplemented valid operation" CHECK
  THEN THEN
  FDC-A FDC-FRONTEND-RESET FDC-PHASE-COMMAND PHASE?
 LOOP ;
: TEST-SPECIFY ( -- )
 FDC-A FDC-INIT $03 FDC-A FDC-DATA! $AB FDC-A FDC-DATA!
 FDC-A FDC-SPECIFY-RAW@ 0 S" partial Specify does not change live settings" CHECK
 $CD FDC-A FDC-DATA! FDC-A FDC-SPECIFY@
 1 S" Specify ND rawbit" CHECK $66 S" Specify HLT rawencoding" CHECK $B S" Specify HUT rawencoding" CHECK $A S" Specify SRT rawencoding" CHECK
 FDC-A FDC-FRONTEND-RESET FDC-A FDC-SPECIFY-RAW@ $ABCD S" frontend reset preserves Specify and is not chip reset" CHECK
 $103 FDC-A FDC-DATA! -1 FDC-A FDC-DATA! $100 FDC-A FDC-DATA!
 FDC-A FDC-SPECIFY-RAW@ $FF00 S" input bytes normalize independently" CHECK
 FDC-A FDC-INIT FDC-A FDC-SPECIFY-RAW@ 0 S" cold INIT clears raw Specify" CHECK ;
: DRAIN { opcode length | value -- }
 FDC-A FDC-INIT opcode FDC-A SEND
 EXPECTED-RESULT RAW-RESULT 7 MOVE RAW-RESULT length FDC-A FDC-PUBLISH-RESULT
 RAW-RESULT 7 ERASE \ publication owns a copy; caller's source can change.
 FDC-PHASE-RESULT PHASE?
 length 0 DO
  FDC-A FDC-RESULT-REMAINING length I - S" result read consumes exactly one byte" CHECK
  SNAPSHOT $FF FDC-A FDC-DATA! UNCHANGED
  FDC-A FDC-DATA@ EXPECTED-RESULT I + C@ S" owned result byte survives source mutation" CHECK
  I length 1- < IF FDC-PHASE-RESULT PHASE? ELSE FDC-PHASE-COMMAND PHASE? THEN
 LOOP
 FDC-A FDC-RESULT-REMAINING 0 S" final result byte reopens command phase" CHECK
 FDC-A FDC-COMMAND@ NIP 0 S" new command collector begins empty" CHECK
 SNAPSHOT FDC-A FDC-DATA@ 255 S" empty command data read returns FF" CHECK UNCHANGED ;
: TEST-DRAIN ( -- ) $04 1 DRAIN $08 1 DRAIN $08 2 DRAIN $46 7 DRAIN ;
: TEST-PARTIAL-READ ( -- )
 FDC-A FDC-INIT $03 FDC-A FDC-DATA!
 FDC-A FDC-DATA@ 255 S" partial command read returns FF" CHECK
 FDC-A FDC-COMMAND@ NIP 2 S" read in partial command injects FF parameter per fixed MAME fifo_r" CHECK
 FDC-A FDC-SPECIFY-RAW@ 0 S" injected first parameter still does not complete Specify" CHECK
 FDC-A FDC-DATA@ 255 S" second partial read completes with another FF" CHECK
 FDC-A FDC-SPECIFY-RAW@ $FFFF S" Specify captures actual injected bytes" CHECK
 FDC-PHASE-COMMAND PHASE?
 FDC-A INSTALL-WAIT $46 FDC-A FDC-DATA! 8 0 DO FDC-A FDC-DATA@ 255 S" partial read can finish a nine-byte command" CHECK LOOP
 FDC-PHASE-EXECUTION PHASE? FDC-A FDC-COMMAND@ NIP 9 S" complete injected command still awaits backend" CHECK ;
: BAD-PUBLISH ( -- ) BAD-ADDR @ BAD-SIZE @ FDC-A FDC-PUBLISH-RESULT ;
: EXEC-READ ( -- ) FDC-A FDC-DATA@ DROP ;
: EXEC-WRITE ( -- ) 0 FDC-A FDC-DATA! ;
: BAD-INIT ( -- ) BAD-CONTEXT @ FDC-INIT ;
: BAD-READ ( -- ) BAD-CONTEXT @ FDC-DATA@ DROP ;
: BAD-WRITE ( -- ) 0 BAD-CONTEXT @ FDC-DATA! ;
: BAD-RESET ( -- ) BAD-CONTEXT @ FDC-FRONTEND-RESET ;
: TEST-ERRORS ( -- )
 FDC-A FDC-INIT $46 FDC-A SEND SNAPSHOT RAW-RESULT BAD-ADDR !
 0 BAD-SIZE ! ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" zero result length rejected" CHECK UNCHANGED
 8 BAD-SIZE ! ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" oversized result rejected" CHECK UNCHANGED
 -1 BAD-SIZE ! ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" negative result length rejected" CHECK UNCHANGED
 1 BAD-SIZE ! ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" command expecting seven cannot publish one" CHECK UNCHANGED
 7 BAD-SIZE ! 0 BAD-ADDR ! ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" null result source rejected" CHECK UNCHANGED
 FDC-A FDC-DATA@ 255 S" attached backend without byte request reads FF" CHECK UNCHANGED
 ['] EXEC-WRITE CATCH 0 S" attached backend without request ignores write" CHECK UNCHANGED
 FDC-A FDC-FRONTEND-RESET SNAPSHOT RAW-RESULT BAD-ADDR ! 1 BAD-SIZE !
 ['] BAD-PUBLISH CATCH FDC-PHASE-ERROR S" publish only allowed in execution, not command" CHECK UNCHANGED
 $04 FDC-A SEND RAW-RESULT 1 FDC-A FDC-PUBLISH-RESULT SNAPSHOT
 ['] BAD-PUBLISH CATCH FDC-PHASE-ERROR S" result cannot be replaced while draining" CHECK UNCHANGED
 FDC-A FDC-FRONTEND-RESET $08 FDC-A SEND SNAPSHOT 3 BAD-SIZE !
 ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" SIS allows one or two, never three result bytes" CHECK UNCHANGED
 FDC-A FDC-FRONTEND-RESET $0F FDC-A SEND SNAPSHOT 1 BAD-SIZE !
 ['] BAD-PUBLISH CATCH FDC-ARGUMENT-ERROR S" seek cannot invent a direct result byte" CHECK UNCHANGED
 0 BAD-CONTEXT !
 ['] BAD-INIT CATCH FDC-STATE-ERROR S" null INIT rejected" CHECK
 ['] BAD-READ CATCH FDC-STATE-ERROR S" null read rejected" CHECK
 ['] BAD-WRITE CATCH FDC-STATE-ERROR S" null write rejected" CHECK
 ['] BAD-RESET CATCH FDC-STATE-ERROR S" null diagnostic reset rejected" CHECK
 FDC-B /FDC ERASE FDC-B BAD-CONTEXT !
 ['] BAD-READ CATCH FDC-STATE-ERROR S" uninitialized read rejected" CHECK
 ['] BAD-WRITE CATCH FDC-STATE-ERROR S" uninitialized write rejected" CHECK
 ['] BAD-RESET CATCH FDC-STATE-ERROR S" uninitialized reset rejected" CHECK ;
: TEST-ISOLATION-RESET ( -- )
 FDC-A FDC-INIT FDC-B FDC-INIT $03 FDC-A FDC-DATA! $12 FDC-A FDC-DATA! $35 FDC-A FDC-DATA!
 $46 FDC-A SEND SNAPSHOT $0F FDC-B SEND UNCHANGED
 FDC-B FDC-COMMAND-ID@ FDC-CMD-SEEK S" independent context holds different pending command" CHECK
 FDC-A FDC-FRONTEND-RESET FDC-A FDC-SPECIFY-RAW@ $1235 S" reset keeps committed Specify" CHECK
 FDC-B FDC-BACKEND-PENDING? TRUE S" resetting one frontend leaves other execution untouched" CHECK
 $1234 FDC-A FDC>HANDLERS + CELL+ ! $0A FDC-A FDC>DRIVE-BUSY + !
 1 FDC-A FDC>TRANSFER-ACTIVE + ! 1 FDC-A FDC>TRANSFER-REQUEST + !
 FDC-A FDC-FRONTEND-RESET
 FDC-A FDC>HANDLERS + CELL+ @ $1234 S" frontend-only reset preserves future backend bindings" CHECK
 FDC-A FDC>DRIVE-BUSY + @ $0A S" frontend-only reset does not claim drive reset" CHECK
 FDC-A FDC>TRANSFER-ACTIVE + @ 0 S" frontend reset clears abandoned transfer active" CHECK
 FDC-A FDC>TRANSFER-REQUEST + @ 0 S" frontend reset clears abandoned byte request" CHECK
 $04 FDC-A SEND RAW-RESULT 1 FDC-A FDC-PUBLISH-RESULT FDC-A FDC-FRONTEND-RESET
 FDC-A FDC-RESULT-REMAINING 0 S" diagnostic reset discards pending result" CHECK
 FDC-A FDC-COMMAND@ NIP 0 S" diagnostic reset clears command collection" CHECK
 FDC-A FDC-INIT FDC-A FDC>HANDLERS + CELL+ @ 0 S" cold INIT clears old bindings" CHECK
 FDC-A FDC>DRIVE-BUSY + @ 0 S" cold INIT clears old drive metadata" CHECK
 /FDC 480 S" fixed eight-byte-cell context size including per-drive seek generations" CHECK
 FDC>RESULT FDC>COMMAND - 16 S" command has room beyond nine-byte maximum" CHECK
 FDC>HANDLERS FDC>RESULT - 16 S" result has room beyond seven-byte maximum" CHECK
 GUARDED @ $1234 S" leading context guard" CHECK GUARDED CELL+ /FDC + @ $5678 S" trailing context guard" CHECK ;
TEST-ALL-COLLECTION TEST-SPECIFY TEST-DRAIN TEST-PARTIAL-READ TEST-ERRORS TEST-ISOLATION-RESET
TEST-END BYE
