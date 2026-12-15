\ Synthetic pin/time tests only. No media, ROM, CPU or fake command success.
INCLUDE ./../../src/fdc-irq.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE A /FDC ALLOT CREATE SECOND-CORE /FDC ALLOT
CREATE X /FDC-IRQ ALLOT CREATE Y /FDC-IRQ ALLOT
CREATE SAVED /FDC-IRQ ALLOT CREATE CORE-SAVED /FDC ALLOT
CREATE ARENA /FDC /FDC-IRQ + ALLOT
VARIABLE IRQ-ACTION VARIABLE CALLS VARIABLE IRQ-WHEN
CREATE EDGE-LEVELS 4 CELLS ALLOT CREATE EDGE-TIMES 4 CELLS ALLOT
-7766 CONSTANT OBSERVER-ERROR
: FRESH ( -- ) A FDC-INIT SECOND-CORE FDC-INIT A X FDC-IRQ-INIT SECOND-CORE Y FDC-IRQ-INIT ;
: ARM { irq -- } TRUE 0 irq FDC-IRQ-RESET! FALSE 0 irq FDC-IRQ-RESET! ;
: SNAP ( -- ) X SAVED /FDC-IRQ MOVE A CORE-SAVED /FDC MOVE ;
: SAME ( -- ) X /FDC-IRQ SAVED /FDC-IRQ COMPARE 0 S" IRQ unchanged" CHECK A /FDC CORE-SAVED /FDC COMPARE 0 S" core unchanged" CHECK ;
: TEST-MASKS { | expected st0 pcn kind filled -- }
 16 0 DO 16 0 DO
  FRESH X ARM I 0 X FDC-IRQ-READY!
  99999 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 0 S" all masks before first poll" CHECK
  100000 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ I S" initial READY mask" CHECK
  J 100000 X FDC-IRQ-READY! FALSE 100000 X FDC-IRQ-SERVICE!
  1123999 X FDC-IRQ-ADVANCE X FIRQ>LAST + @ I S" second poll before boundary" CHECK
  1124000 X FDC-IRQ-ADVANCE I J OR TO expected
  X FDC-IRQ-PENDING@ expected S" old pending retained and new units added" CHECK
  X FIRQ>LAST + @ J S" lastReady follows all transitions including pending units" CHECK
  X FDC-IRQ-LEVEL@ J I INVERT AND 0<> 1 AND S" only previously unfilled new units reassert" CHECK
  4 0 DO
   I X FDC-IRQ-REASON@ TO filled TO kind TO pcn TO st0
   filled expected 1 I LSHIFT AND 0<> S" independent filled mask" CHECK
   filled IF st0 $C0 I OR S" pending ready status never overwritten by not-ready" CHECK
    pcn 0 S" ready PCN retained" CHECK kind FDC-REASON-READY S" ready kind" CHECK THEN
  LOOP
  4 0 DO $20 I OR 90 I + FDC-REASON-SEEK I 1124000 X FDC-IRQ-POST! LOOP
  X FDC-IRQ-PENDING@ 15 S" seek fills or replaces all units" CHECK
  4 0 DO I X FDC-IRQ-REASON@ TRUE S" seek filled" CHECK FDC-REASON-SEEK S" seek replacement kind" CHECK
   90 I + S" seek PCN" CHECK $20 I OR S" seek status" CHECK LOOP
 LOOP LOOP ;
: WAIT-BACKEND ( fdc -- ) DROP ;
: PHASE! { choice core -- }
 choice CASE
  0 OF ENDOF
  1 OF 3 core FDC-DATA! ENDOF
  2 OF ['] WAIT-BACKEND FDC-CMD-READ-ID core FDC-HANDLER! $A core FDC-DATA! 0 core FDC-DATA! ENDOF
  3 OF $10 core FDC-DATA! ENDOF
 ENDCASE ;
: CONTEXTS-EQUAL ( -- )
 X CELL+ CELL+ /FDC-IRQ 2 CELLS - Y CELL+ CELL+ /FDC-IRQ 2 CELLS - COMPARE 0 S" analytic advance equals repeated individual polls" CHECK
 A /FDC SECOND-CORE /FDC COMPARE 0 S" core states equal after time advancement" CHECK ;
: TEST-SPLIT { | now -- }
 4 0 DO 16 0 DO
  FRESH X ARM Y ARM I 0 X FDC-IRQ-READY! I 0 Y FDC-IRQ-READY! J A PHASE! J SECOND-CORE PHASE!
  40000000 X FDC-IRQ-ADVANCE
  \ Small independent event enumeration: 39 successive scheduled polls.
  100000 TO now BEGIN now 40000000 <= WHILE now Y FDC-IRQ-ADVANCE now 1024000 + TO now REPEAT
  40000000 Y FDC-IRQ-ADVANCE CONTEXTS-EQUAL
  X FDC-IRQ-PENDING@ J 0= IF I ELSE 0 THEN S" only idle empty collector samples" CHECK
  J 0<> IF A FDC-FRONTEND-RESET SECOND-CORE FDC-FRONTEND-RESET THEN
  X FDC-IRQ-NEXT@ 1- X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ J 0= IF I ELSE 0 THEN S" no deferred catchup before next poll" CHECK
  X FDC-IRQ-NEXT@ X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ I S" idle resumes at future poll" CHECK
 LOOP LOOP
 FRESH X ARM TRUE 0 X FDC-IRQ-RESET! 15 0 X FDC-IRQ-READY!
 40000000 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 0 S" held never samples READY" CHECK X FIRQ>LAST + @ 0 S" held lastReady unchanged" CHECK
 FALSE 40000000 X FDC-IRQ-RESET! 40099999 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 0 S" held release restarts full100us" CHECK
 40100000 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 15 S" all four ready after held release" CHECK ;
: TEST-HUGE { | target expected -- }
 FRESH X ARM 15 0 X FDC-IRQ-READY!
 1000000000000000000 TO target target 100000 - 1024000 MOD target SWAP - 1024000 + TO expected
 target X FDC-IRQ-ADVANCE X FDC-IRQ-NEXT@ expected S" huge advance exact integer phase" CHECK
 X FDC-IRQ-NOW@ target S" huge advance reaches target" CHECK X FDC-IRQ-PENDING@ 15 S" huge advance samples first event" CHECK
 FDC-IRQ-TIME-MAX X FDC-IRQ-ADVANCE X FDC-IRQ-NEXT@ -1 S" next period beyond integer maximum disarms" CHECK
 FDC-IRQ-TIME-MAX X FDC-IRQ-ADVANCE X FDC-IRQ-NOW@ FDC-IRQ-TIME-MAX S" repeated max time stable" CHECK
 FRESH TRUE 0 X FDC-IRQ-RESET!
 FALSE FDC-IRQ-TIME-MAX 100000 - X FDC-IRQ-RESET! X FDC-IRQ-NEXT@ FDC-IRQ-TIME-MAX S" release exactly100us before max" CHECK
 15 FDC-IRQ-TIME-MAX 100000 - X FDC-IRQ-READY!
 FDC-IRQ-TIME-MAX 1- X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 0 S" last representable poll before boundary" CHECK
 FDC-IRQ-TIME-MAX X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 15 S" last representable poll at max" CHECK X FDC-IRQ-NEXT@ -1 S" final poll disarms successor" CHECK
 FRESH TRUE 0 X FDC-IRQ-RESET! FALSE FDC-IRQ-TIME-MAX 99999 - X FDC-IRQ-RESET!
 X FDC-IRQ-NEXT@ -1 S" first poll beyond maximum disarms" CHECK
 15 FDC-IRQ-TIME-MAX 99999 - X FDC-IRQ-READY! FDC-IRQ-TIME-MAX X FDC-IRQ-ADVANCE
 X FDC-IRQ-PENDING@ 0 S" disarmed overflow creates no phantom reason" CHECK ;
: MUTATOR ( -- ) IRQ-ACTION @ CASE
 0 OF A X FDC-IRQ-INIT ENDOF
 1 OF TRUE 0 X FDC-IRQ-RESET! ENDOF
 2 OF 0 X FDC-IRQ-ADVANCE ENDOF
 3 OF 0 0 X FDC-IRQ-READY! ENDOF
 4 OF $20 0 FDC-REASON-SEEK 0 0 X FDC-IRQ-POST! ENDOF
 5 OF FALSE 0 X FDC-IRQ-SERVICE! ENDOF
 6 OF X FDC-IRQ-SYNC ENDOF
 7 OF 0 X FDC-IRQ-OBSERVE! ENDOF
 ENDCASE ;
: REENTER ( level now irq -- ) DROP 2DROP MUTATOR ;
: RAISE ( -- ) TRUE 0 X FDC-IRQ-SERVICE! ;
: FAIL-OBSERVER { level now irq -- } 1 CALLS +! now IRQ-WHEN ! OBSERVER-ERROR THROW ;
: TEST-REENTRY ( -- )
 8 0 DO FRESH I IRQ-ACTION ! ['] REENTER X FDC-IRQ-OBSERVE!
  ['] RAISE CATCH FDC-IRQ-REENTRY-ERROR S" every public mutator rejects own callback reentry" CHECK
  X FDC-IRQ-LEVEL@ 1 S" reentry failure leaves committed level" CHECK
  X FIRQ>GUARD + @ 0 S" every mutator failure cleans callback guard" CHECK
  0 X FDC-IRQ-OBSERVE! FALSE 0 X FDC-IRQ-SERVICE! X FDC-IRQ-LEVEL@ 0 S" object reusable after reentry" CHECK
 LOOP ;
: FAIL-READY ( -- ) 0 5000000 X FDC-IRQ-READY! ;
: FAIL-RESET ( -- ) TRUE 5000000 X FDC-IRQ-RESET! ;
: FAIL-SERVICE ( -- ) FALSE 5000000 X FDC-IRQ-SERVICE! ;
: FAIL-POST ( -- ) $21 77 FDC-REASON-SEEK 1 5000000 X FDC-IRQ-POST! ;
: OLD-POLL ( -- ) FRESH X ARM 1 0 X FDC-IRQ-READY! 0 CALLS ! ['] FAIL-OBSERVER X FDC-IRQ-OBSERVE! ;
: CHECK-OLD-POLL ( -- )
 X FDC-IRQ-NOW@ 100000 S" composite failure stops at old poll" CHECK
 X FDC-IRQ-NEXT@ 1124000 S" poll cursor committed before callback" CHECK
 X FDC-IRQ-PENDING@ 1 S" old poll reason committed" CHECK
 X FIRQ>READY + @ 1 S" subsequent READY update not performed" CHECK
 A FDC-PHASE@ FDC-PHASE-COMMAND S" subsequent RESET not performed" CHECK
 X FIRQ>HELD + @ 0 S" subsequent held change not performed" CHECK
 X FIRQ>GUARD + @ 0 S" composite observer cleanup" CHECK
 CALLS @ 1 S" only one notification" CHECK IRQ-WHEN @ 100000 S" callback gets occurrence not target time" CHECK ;
: TEST-COMPOSITES ( -- )
 OLD-POLL ['] FAIL-READY CATCH OBSERVER-ERROR S" old poll blocks ready update" CHECK CHECK-OLD-POLL
 OLD-POLL ['] FAIL-RESET CATCH OBSERVER-ERROR S" old poll blocks reset" CHECK CHECK-OLD-POLL
 OLD-POLL ['] FAIL-SERVICE CATCH OBSERVER-ERROR S" old poll blocks service clear" CHECK CHECK-OLD-POLL
 OLD-POLL ['] FAIL-POST CATCH OBSERVER-ERROR S" old poll blocks later backend post" CHECK CHECK-OLD-POLL ;
: INVALID-ARG ( -- ) IRQ-ACTION @ CASE
 0 OF -1 100 X FDC-IRQ-READY! ENDOF
 1 OF 16 100 X FDC-IRQ-READY! ENDOF
 2 OF -1 0 1 0 100 X FDC-IRQ-POST! ENDOF
 3 OF 256 0 1 0 100 X FDC-IRQ-POST! ENDOF
 4 OF $20 -1 1 0 100 X FDC-IRQ-POST! ENDOF
 5 OF $20 256 1 0 100 X FDC-IRQ-POST! ENDOF
 6 OF $20 0 -1 0 100 X FDC-IRQ-POST! ENDOF
 7 OF $20 0 2 0 100 X FDC-IRQ-POST! ENDOF
 8 OF $20 0 1 -1 100 X FDC-IRQ-POST! ENDOF
 9 OF $20 0 1 4 100 X FDC-IRQ-POST! ENDOF
 10 OF $21 0 1 0 100 X FDC-IRQ-POST! ENDOF
 11 OF -1 X FDC-IRQ-PCN@ DROP ENDOF
 12 OF 4 X FDC-IRQ-REASON@ 2DROP 2DROP ENDOF
 ENDCASE ;
: PAST-ARG ( -- ) IRQ-ACTION @ CASE
 0 OF 9 X FDC-IRQ-ADVANCE ENDOF
 1 OF 1 9 X FDC-IRQ-READY! ENDOF
 2 OF TRUE 9 X FDC-IRQ-SERVICE! ENDOF
 3 OF TRUE 9 X FDC-IRQ-RESET! ENDOF
 4 OF $20 0 1 0 9 X FDC-IRQ-POST! ENDOF
 ENDCASE ;
: TEST-INVALID ( -- )
 FRESH SNAP 13 0 DO I IRQ-ACTION ! ['] INVALID-ARG CATCH FDC-IRQ-ARGUMENT-ERROR S" public invalid ranges rejected before advance" CHECK SAME LOOP
 10 X FDC-IRQ-ADVANCE SNAP
 5 0 DO I IRQ-ACTION ! ['] PAST-ARG CATCH FDC-IRQ-TIME-ERROR S" every timestamp mutator rejects past" CHECK SAME LOOP ;
: POST-THROW ( -- ) $22 77 FDC-REASON-SEEK 2 50 X FDC-IRQ-POST! ;
: ASSERT-THROW ( -- ) TRUE 100 X FDC-IRQ-RESET! ;
: SYNC-THROW ( -- ) X FDC-IRQ-SYNC ;
: TEST-COMMIT ( -- )
 FRESH ['] FAIL-OBSERVER X FDC-IRQ-OBSERVE!
 ['] POST-THROW CATCH OBSERVER-ERROR S" post callback failure" CHECK
 X FDC-IRQ-PENDING@ 4 S" failed post retains pending" CHECK 2 X FDC-IRQ-PCN@ 77 S" failed post retains PCN" CHECK
 X FDC-IRQ-NOW@ 50 S" failed post retains time" CHECK X FIRQ>GUARD + @ 0 S" post guard cleanup" CHECK
 ['] ASSERT-THROW CATCH OBSERVER-ERROR S" reset low transition callback failure" CHECK
 A FDC-PHASE@ FDC-PHASE-RESET S" failed reset observer keeps held core" CHECK X FIRQ>HELD + @ 1 S" held state committed" CHECK
 X FDC-IRQ-LEVEL@ 0 S" low level committed" CHECK X FDC-IRQ-PENDING@ 0 S" reasons already cleared" CHECK
 2 X FDC-IRQ-PCN@ 77 S" reset keeps PCN after exception" CHECK X FDC-IRQ-NOW@ 100 S" reset time committed" CHECK
 FRESH 1 A FDC>SPECIFY + ! 1 A FDC>TRANSFER-REQUEST + ! ['] FAIL-OBSERVER X FDC-IRQ-OBSERVE!
 ['] SYNC-THROW CATCH OBSERVER-ERROR S" sync callback failure" CHECK X FDC-IRQ-LEVEL@ 1 S" sync commits line" CHECK
 X FIRQ>GUARD + @ 0 S" sync cleans guard" CHECK ;
: TEST-ADJACENT ( -- )
 ARENA FDC-INIT ARENA ARENA /FDC + FDC-IRQ-INIT
 ARENA /FDC + FDC-IRQ-CHECK DROP 1 1 S" adjacent IRQ after core accepted" CHECK
 ARENA /FDC-IRQ + FDC-INIT ARENA /FDC-IRQ + ARENA FDC-IRQ-INIT
 ARENA FDC-IRQ-CHECK DROP 1 1 S" adjacent core after IRQ accepted" CHECK ;
: LOG-EDGE { level now irq -- }
 CALLS @ 4 < IF level EDGE-LEVELS CALLS @ CELLS + ! now EDGE-TIMES CALLS @ CELLS + ! THEN 1 CALLS +! ;
: TEST-TIES ( -- )
 FRESH X ARM 15 100000 X FDC-IRQ-READY!
 X FDC-IRQ-PENDING@ 0 S" input set at poll sees old low pins first" CHECK
 X FIRQ>LAST + @ 0 S" same-time old sample retained" CHECK
 100000 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 0 S" repeated timestamp does not sample new pins" CHECK
 1124000 X FDC-IRQ-ADVANCE X FDC-IRQ-PENDING@ 15 S" new pins sampled next period" CHECK
 FRESH X ARM 15 0 X FDC-IRQ-READY! 0 CALLS ! ['] LOG-EDGE X FDC-IRQ-OBSERVE!
 TRUE 100000 X FDC-IRQ-RESET!
 CALLS @ 2 S" poll then reset produces two ordered edges" CHECK
 EDGE-LEVELS @ 1 S" poll high precedes reset" CHECK EDGE-LEVELS CELL+ @ 0 S" reset low follows poll" CHECK
 EDGE-TIMES @ 100000 S" high edge poll timestamp" CHECK EDGE-TIMES CELL+ @ 100000 S" low edge same timestamp" CHECK
 X FDC-IRQ-PENDING@ 0 S" reset consumed no phantom SIS but cleared all reasons" CHECK ;
: TEST-LINE-MATRIX ( -- )
 2 0 DO 2 0 DO 2 0 DO
  FRESH J A FDC>SPECIFY + ! I A FDC>TRANSFER-REQUEST + !
  K 0 X FDC-IRQ-SERVICE! X FDC-IRQ-SYNC
  X FDC-IRQ-LEVEL@ K J I AND OR S" service OR ND request independent factors" CHECK
  TRUE 0 X FDC-IRQ-RESET! K 0 X FDC-IRQ-SERVICE!
  X FDC-IRQ-LEVEL@ 0 S" reset gate wins over service" CHECK
 LOOP LOOP LOOP ;
TEST-MASKS TEST-SPLIT TEST-HUGE TEST-REENTRY TEST-COMPOSITES TEST-INVALID TEST-COMMIT TEST-ADJACENT TEST-TIES TEST-LINE-MATRIX
TEST-END
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
