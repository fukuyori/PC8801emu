INCLUDE ./../../src/fdc.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /FDC ALLOT $5678 , GUARDED CELL+ CONSTANT FDC-A
CREATE FDC-B /FDC ALLOT CREATE SAVED /FDC ALLOT
CREATE RESULT-BYTES 0 C, 1 C, 2 C, 3 C, 4 C, 5 C, 6 C,
VARIABLE CALLS VARIABLE READS VARIABLE WRITES VARIABLE RECEIVED VARIABLE CALLBACK
VARIABLE BAD-DIRECTION VARIABLE BAD-BUSY
: WAIT-BACKEND ( fdc -- ) DROP 1 CALLS +! ;
: SEND { opcode fdc | count -- }
 opcode FDC-DECODE FDC-COMMAND-BYTES TO count opcode fdc FDC-DATA!
 count 1 ?DO $20 I + fdc FDC-DATA! LOOP ;
: SPEC { nd fdc -- } 3 fdc FDC-DATA! $AB fdc FDC-DATA! nd fdc FDC-DATA! ;
: EXEC { nd -- }
 FDC-A FDC-INIT 0 CALLS ! nd FDC-A SPEC ['] WAIT-BACKEND FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
 $46 FDC-A SEND ;
: SNAPSHOT ( -- ) FDC-A SAVED /FDC MOVE ;
: UNCHANGED ( -- ) FDC-A /FDC SAVED /FDC COMPARE 0 S" failed or readonly action preserves full context" CHECK ;
CREATE EXPECTED-EXEC $10 C, $10 C, $90 C, $D0 C, $10 C, $10 C, $90 C, $D0 C,
 $10 C, $10 C, $90 C, $D0 C, $30 C, $70 C, $B0 C, $F0 C,
: MSR-CONFIG { nd active request direction -- }
 direction active request FDC-A FDC-TRANSFER!
 16 0 DO
  I FDC-A FDC-DRIVE-BUSY! SNAPSHOT
  FDC-A FDC-MSR@ EXPECTED-EXEC nd 8 * active 4 * + request 2 * + direction + + C@ I OR
  S" complete ND active request direction busy matrix" CHECK UNCHANGED
 LOOP ;
: MSR-DIRECTIONS { nd active request -- }
 2 0 DO nd active request I MSR-CONFIG LOOP ;
: MSR-REQUESTS { nd active -- } 2 0 DO nd active I MSR-DIRECTIONS LOOP ;
: TEST-MATRIX ( -- )
 2 0 DO I EXEC 2 0 DO J I MSR-REQUESTS LOOP LOOP
 1 EXEC 1 TRUE TRUE FDC-A FDC-TRANSFER! FDC-A FDC-MSR@ $F0 S" TRUE flags normalize as backend booleans" CHECK ;
: TEST-PHASE-MSR ( -- )
 16 0 DO
  FDC-A FDC-INIT I FDC-A FDC-DRIVE-BUSY!
  FDC-A FDC-MSR@ $80 I OR S" command-empty RQM with independent drive mask" CHECK
  $46 FDC-A FDC-DATA! FDC-A FDC-MSR@ $90 I OR S" partial command adds CB" CHECK
  FDC-A FDC-FRONTEND-RESET ['] WAIT-BACKEND FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
  $46 FDC-A SEND RESULT-BYTES 7 FDC-A FDC-PUBLISH-RESULT
  SNAPSHOT FDC-A FDC-MSR@ $D0 I OR S" result RQM DIO CB with unchanged drive mask" CHECK UNCHANGED
  7 0 DO FDC-A FDC-DATA@ I S" byte drain remains exact under busy mask" CHECK LOOP
  FDC-A FDC-MSR@ $80 I OR S" final result resets command phase but not drive busy" CHECK
 LOOP ;
: DATA-READ { fdc -- byte }
 1 READS +! fdc FDC>TRANSFER-DIRECTION + @ TRUE FALSE fdc FDC-TRANSFER! $1AB ;
: DATA-WRITE { value fdc -- }
 1 WRITES +! value RECEIVED ! fdc FDC>TRANSFER-DIRECTION + @ TRUE FALSE fdc FDC-TRANSFER! ;
: STREAM-BACKEND { fdc -- }
 ['] DATA-READ ['] DATA-WRITE fdc FDC-TRANSFER-HANDLERS! 1 TRUE TRUE fdc FDC-TRANSFER! ;
: READ-A ( -- ) FDC-A FDC-DATA@ DROP ;
: WRITE-A ( -- ) -1 FDC-A FDC-DATA! ;
: TEST-TRANSFER ( -- )
 FDC-A FDC-INIT 1 FDC-A SPEC ['] STREAM-BACKEND FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
 0 READS ! 0 WRITES ! $46 FDC-A SEND FDC-A FDC-MSR@ $F0 S" handler can publish byte request" CHECK
 FDC-A FDC-DATA@ $AB S" read callback result normalizes to byte" CHECK READS @ 1 S" one request one read callback" CHECK
 FDC-A FDC-MSR@ $70 S" backend cleared request without ending nonDMA transfer" CHECK
 FDC-A FDC-DATA@ 255 S" no request reads FF even with live backend" CHECK
 1 FDC-A FDC-DATA! WRITES @ 0 S" no request ignores write" CHECK
 1 TRUE TRUE FDC-A FDC-TRANSFER! -1 FDC-A FDC-DATA!
 WRITES @ 1 S" DIO read direction does not invent a write rejection" CHECK RECEIVED @ 255 S" write callback gets normalized hardware byte" CHECK
 0 TRUE TRUE FDC-A FDC-TRANSFER! FDC-A FDC-DATA@ $AB S" DIO write direction likewise passes a read callback" CHECK
 READS @ 2 S" wrong-direction read invokes supplied callback once" CHECK
 1 TRUE TRUE FDC-A FDC-TRANSFER! 0 0 FDC-A FDC-TRANSFER-HANDLERS! SNAPSHOT
 ['] READ-A CATCH FDC-BACKEND-ERROR S" requested read without callback diagnoses missing backend" CHECK UNCHANGED
 ['] WRITE-A CATCH FDC-BACKEND-ERROR S" requested write without callback diagnoses missing backend" CHECK UNCHANGED
 FDC-A FDC>EXECUTING + @ 0 S" missing callback leaves guard clear" CHECK ;
: SEND-READ ( -- ) $46 FDC-A SEND ;
: SEND-SEEK ( -- ) $0F FDC-A SEND ;
: DONE-A ( -- ) FDC-A FDC-COMMAND-DONE ;
: TEST-MISSING ( -- )
 FDC-A FDC-INIT ['] SEND-READ CATCH FDC-BACKEND-ERROR S" valid full command missing backend is never invalid80 or success" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-EXECUTION S" failed dispatch retains execution entry" CHECK
 FDC-A FDC-COMMAND@ NIP 9 S" failed dispatch retains complete nine-byte command" CHECK
 FDC-A FDC-COMMAND-ID@ FDC-CMD-READ-DATA S" failed dispatch keeps exact valid ID" CHECK
 FDC-A FDC-RESULT-REMAINING 0 S" missing backend has no fabricated result" CHECK
 SNAPSHOT ['] READ-A CATCH FDC-BACKEND-ERROR S" unbound execution read remains diagnostic" CHECK UNCHANGED
 ['] WRITE-A CATCH FDC-BACKEND-ERROR S" unbound execution write remains diagnostic" CHECK UNCHANGED
 FDC-A FDC-FRONTEND-RESET FDC-A FDC-MSR@ $80 S" reset recovers clean collector" CHECK
 0 EXEC SNAPSHOT ['] DONE-A CATCH FDC-PHASE-ERROR S" read command cannot pretend no-result completion" CHECK UNCHANGED ;
-7780 CONSTANT CALLBACK-ERROR
: PUBLISH-THROW { fdc -- } RESULT-BYTES 7 fdc FDC-PUBLISH-RESULT CALLBACK-ERROR THROW ;
: DONE-THROW { fdc -- } 3 fdc FDC-DRIVE-BUSY! fdc FDC-COMMAND-DONE CALLBACK-ERROR THROW ;
: FAIL-BACKEND ( fdc -- ) DROP CALLBACK-ERROR THROW ;
: SIMPLE-DONE { fdc -- } 1 fdc FDC-DRIVE-BUSY! fdc FDC-COMMAND-DONE ;
: BAD-RESULT { fdc -- } 4 fdc FDC-DRIVE-BUSY! RESULT-BYTES 1 fdc FDC-PUBLISH-RESULT ;
: READ-THROW { fdc -- byte } RESULT-BYTES 7 fdc FDC-PUBLISH-RESULT CALLBACK-ERROR THROW ;
: WRITE-THROW { value fdc -- } value RECEIVED ! RESULT-BYTES 7 fdc FDC-PUBLISH-RESULT CALLBACK-ERROR THROW ;
: TEST-CALLBACK-THROWS ( -- )
 FDC-A FDC-INIT ['] SIMPLE-DONE FDC-CMD-SEEK FDC-A FDC-HANDLER! $0F FDC-A SEND
 FDC-A FDC-PHASE@ FDC-PHASE-COMMAND S" real backend can finish a no-result frontend command" CHECK
 FDC-A FDC-MSR@ $81 S" normal DONE retains explicit unit busy state" CHECK
 FDC-A FDC-INIT ['] PUBLISH-THROW FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
 ['] SEND-READ CATCH CALLBACK-ERROR S" command callback original error propagates" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-RESULT S" publish then throw keeps committed result phase" CHECK
 FDC-A FDC-RESULT-REMAINING 7 S" publish then throw keeps result bytes" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" command callback guard cleared on throw" CHECK
 7 0 DO FDC-A FDC-DATA@ I S" committed result still drains after callback error" CHECK LOOP
 FDC-A FDC-INIT ['] DONE-THROW FDC-CMD-SEEK FDC-A FDC-HANDLER!
 ['] SEND-SEEK CATCH CALLBACK-ERROR S" no-result callback error propagates" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-COMMAND S" DONE then throw keeps committed command phase" CHECK
 FDC-A FDC-MSR@ $83 S" DONE preserves explicitly set busy backend state" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" no-result callback guard cleared" CHECK
 FDC-A FDC-INIT ['] FAIL-BACKEND FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
 ['] SEND-READ CATCH CALLBACK-ERROR S" throwing before publish keeps backend pending" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-EXECUTION S" no automatic rollback into partial command" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" pending callback guard cleared" CHECK
 FDC-A FDC-INIT ['] BAD-RESULT FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
 ['] SEND-READ CATCH FDC-ARGUMENT-ERROR S" invalid backend publication propagates exact size error" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-EXECUTION S" invalid publish cannot enter partial result phase" CHECK
 FDC-A FDC-RESULT-REMAINING 0 S" invalid publish leaves no partial result bytes" CHECK
 FDC-A FDC-MSR@ $14 S" backend side effect preceding failed publication remains committed" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" rejected backend publication clears guard" CHECK
 0 EXEC 1 TRUE TRUE FDC-A FDC-TRANSFER! ['] READ-THROW 0 FDC-A FDC-TRANSFER-HANDLERS!
 ['] READ-A CATCH CALLBACK-ERROR S" byte-read callback propagates error after commit" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-RESULT S" byte-read callback publication retained" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" byte-read callback guard cleared" CHECK
 0 EXEC 0 TRUE TRUE FDC-A FDC-TRANSFER! 0 ['] WRITE-THROW FDC-A FDC-TRANSFER-HANDLERS!
 ['] WRITE-A CATCH CALLBACK-ERROR S" byte-write callback propagates error after commit" CHECK
 RECEIVED @ 255 S" byte-write external side effect kept" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-RESULT S" byte-write publication retained" CHECK
 FDC-A FDC>EXECUTING + @ 0 S" byte-write callback guard cleared" CHECK ;
: REINIT ( fdc -- ) FDC-INIT ;
: RERESET ( fdc -- ) FDC-FRONTEND-RESET ;
: REREAD ( fdc -- ) FDC-DATA@ DROP ;
: REWRITE ( fdc -- ) 0 SWAP FDC-DATA! ;
: REBIND ( fdc -- ) 0 FDC-CMD-READ-DATA ROT FDC-HANDLER! ;
CREATE REENTRIES ' REINIT , ' RERESET , ' REREAD , ' REWRITE , ' REBIND ,
: OTHER-CONTEXT ( fdc -- ) DROP FDC-B FDC-INIT 0 FDC-B FDC-DATA! ;
: READONLY { fdc -- }
 fdc FDC-MSR@ $10 S" readonly getter allowed inside callback" CHECK
 fdc FDC-COMMAND@ NIP 9 S" readonly complete command visible inside callback" CHECK ;
: TEST-REENTRY ( -- )
 5 0 DO
  FDC-A FDC-INIT REENTRIES I CELLS + @ FDC-CMD-READ-DATA FDC-A FDC-HANDLER!
  ['] SEND-READ CATCH FDC-REENTRY-ERROR S" callback cannot INIT RESET DATA or change own handler" CHECK
  FDC-A FDC>EXECUTING + @ 0 S" failed reentry always clears outer guard" CHECK
  FDC-A FDC-COMMAND@ NIP 9 S" reentry cannot erase complete source command" CHECK
  FDC-A FDC-FRONTEND-RESET FDC-A FDC-MSR@ $80 S" reset works after guarded callback failure" CHECK
 LOOP
 FDC-A FDC-INIT ['] OTHER-CONTEXT FDC-CMD-READ-DATA FDC-A FDC-HANDLER! $46 FDC-A SEND
 FDC-B FDC-PHASE@ FDC-PHASE-RESULT S" callback can operate an independent context" CHECK
 FDC-B FDC-DATA@ $80 S" independent context generated only its real invalid status" CHECK
 FDC-A FDC-PHASE@ FDC-PHASE-EXECUTION S" other context leaves source execution pending" CHECK
 FDC-A FDC-INIT ['] READONLY FDC-CMD-READ-DATA FDC-A FDC-HANDLER! $46 FDC-A SEND ;
: BAD-TRANSFER ( -- ) BAD-DIRECTION @ TRUE TRUE FDC-A FDC-TRANSFER! ;
: BAD-DRIVE ( -- ) BAD-BUSY @ FDC-A FDC-DRIVE-BUSY! ;
: BIND-BUILTIN ( -- ) 0 FDC-CMD-SPECIFY FDC-A FDC-HANDLER! ;
: TEST-SETTER-ERRORS ( -- )
 0 EXEC SNAPSHOT 2 BAD-DIRECTION ! ['] BAD-TRANSFER CATCH FDC-ARGUMENT-ERROR S" invalid direction rejected before flag commit" CHECK UNCHANGED
 16 BAD-BUSY ! ['] BAD-DRIVE CATCH FDC-ARGUMENT-ERROR S" drive busy field has exactly four logical unit bits" CHECK UNCHANGED
 -1 BAD-BUSY ! ['] BAD-DRIVE CATCH FDC-ARGUMENT-ERROR S" backend busy is not hardware byte normalization" CHECK UNCHANGED
 ['] BIND-BUILTIN CATCH FDC-ARGUMENT-ERROR S" Specify cannot be replaced by fake handler" CHECK UNCHANGED
 FDC-A FDC-FRONTEND-RESET SNAPSHOT 0 BAD-DIRECTION !
 ['] BAD-TRANSFER CATCH FDC-PHASE-ERROR S" byte transfer request only belongs to execution" CHECK UNCHANGED
 GUARDED @ $1234 S" leading context guard" CHECK GUARDED CELL+ /FDC + @ $5678 S" trailing context guard" CHECK ;
TEST-MATRIX TEST-PHASE-MSR TEST-TRANSFER TEST-MISSING TEST-CALLBACK-THROWS TEST-REENTRY TEST-SETTER-ERRORS
TEST-END BYE
