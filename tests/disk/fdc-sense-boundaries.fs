\ Integrated synthetic tests: no ROM, actual seek, disk image or native backend.
INCLUDE ./../../src/fdc-sense.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SENSE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT CREATE CORE2 /FDC ALLOT
CREATE IRQ /FDC-IRQ ALLOT CREATE IRQ2 /FDC-IRQ ALLOT
CREATE SENSE /FDC-SENSE ALLOT CREATE SENSE2 /FDC-SENSE ALLOT
CREATE SAVED /FDC-SENSE ALLOT CREATE SAVED-CORE /FDC ALLOT CREATE SAVED-IRQ /FDC-IRQ ALLOT
CREATE RESULT7 10 C, 11 C, 12 C, 13 C, 14 C, 15 C, 16 C,
CREATE EDGE-VALUES 8 CELLS ALLOT CREATE EDGE-TIMES 8 CELLS ALLOT
VARIABLE ACTION VARIABLE CALLS VARIABLE READS VARIABLE WRITES VARIABLE CAPTURED
VARIABLE CFG-DIR VARIABLE CFG-ND VARIABLE CFG-ACTIVE VARIABLE CFG-REQUEST VARIABLE CFG-KEEP
-7744 CONSTANT OBSERVER-ERROR -7745 CONSTANT BACKEND-ERROR
: FRESH ( -- )
 CORE FDC-INIT CORE2 FDC-INIT CORE IRQ FDC-IRQ-INIT CORE2 IRQ2 FDC-IRQ-INIT
 IRQ SENSE FDC-SENSE-INIT IRQ2 SENSE2 FDC-SENSE-INIT SENSE FDC-SENSE-BIND SENSE2 FDC-SENSE-BIND
 0 CALLS ! 0 READS ! 0 WRITES ! ;
: WRITE ( byte -- ) 0 SENSE FDC-SENSE-DATA! ;
: READ ( -- byte ) 0 SENSE FDC-SENSE-DATA@ ;
: POST-MASK { pending kinds -- }
 4 0 DO pending 1 I LSHIFT AND IF
  kinds 1 I LSHIFT AND IF $20 ELSE $C0 THEN I OR
  70 I + kinds 1 I LSHIFT AND 0<> 1 AND I 0 IRQ FDC-IRQ-POST!
 THEN LOOP ;
: LOWEST { mask | unit -- unit }
 0 TO unit BEGIN unit 4 < WHILE mask 1 unit LSHIFT AND IF unit EXIT THEN unit 1+ TO unit REPEAT unit ;
: TEST-SIS-MATRIX { | pending kinds busy unit expected line -- }
 16 0 DO 16 0 DO 16 0 DO
  I TO busy J TO kinds K TO pending FRESH pending kinds POST-MASK busy CORE FDC-DRIVE-BUSY!
  8 WRITE IRQ FDC-IRQ-LEVEL@ 0 S" full SIS write clears prior service" CHECK
  pending 0= IF
   READ $80 S" zero pending always yields only invalid80" CHECK
   CORE FDC>DRIVE-BUSY + @ busy S" one-byte invalid result preserves every busy mask" CHECK
  ELSE
   pending LOWEST TO unit pending 1 unit LSHIFT INVERT AND TO expected
   IRQ FDC-IRQ-PENDING@ expected S" SIS consumes exactly independent lowest bit" CHECK
   READ kinds 1 unit LSHIFT AND IF $20 ELSE $C0 THEN unit OR S" selected status follows reason kind" CHECK
   CORE FDC>DRIVE-BUSY + @ 0 S" two-byte first read clears all unrelated busy bits" CHECK
   IRQ FDC-IRQ-LEVEL@ 0 S" first byte does not reassert" CHECK
   READ 70 unit + S" final PCN copied from selected unit" CHECK
   expected kinds AND 0<> 1 AND TO line IRQ FDC-IRQ-LEVEL@ line S" only remaining SEEK kinds reassert" CHECK
   IRQ FDC-IRQ-PENDING@ expected S" result drain never consumes second unit" CHECK
  THEN
  CORE FDC-PHASE@ FDC-PHASE-COMMAND S" complete result returns command" CHECK
 LOOP LOOP LOOP ;
: RESULT-BACKEND { core -- } RESULT7 7 core FDC-PUBLISH-RESULT ;
: TEST-SEVEN-MATRIX { | pending kinds busy -- }
 16 0 DO 16 0 DO 16 0 DO
  I TO busy J TO kinds K TO pending FRESH pending kinds POST-MASK busy CORE FDC-DRIVE-BUSY!
  ['] RESULT-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE 0 WRITE
  IRQ FDC-IRQ-LEVEL@ 0 S" seven-byte result entered after service clear" CHECK
  3 0 DO READ 10 I + S" seven-byte first data group" CHECK CORE FDC>DRIVE-BUSY + @ busy S" first data group does not clear busy" CHECK LOOP
  TRUE 0 IRQ FDC-IRQ-SERVICE! $123 WRITE
  CORE FDC-RESULT-REMAINING 4 S" ignored result write does not consume result" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" ignored result write clears service" CHECK
  2 0 DO READ 13 I + S" seven-byte middle group" CHECK CORE FDC>DRIVE-BUSY + @ busy S" middle group keeps busy" CHECK LOOP
  READ 15 S" sixth data byte" CHECK CORE FDC>DRIVE-BUSY + @ 0 S" all busy cleared only at remaining1" CHECK
  READ 16 S" seventh data byte" CHECK IRQ FDC-IRQ-PENDING@ pending S" data result never consumes SIS reasons" CHECK
  IRQ FDC-IRQ-LEVEL@ pending kinds AND 0<> 1 AND S" data result final reassert is same independent SEEK predicate" CHECK
 LOOP LOOP LOOP ;
: BYTE-READ { core -- byte }
 1 READS +! CFG-DIR @ CFG-ACTIVE @ CFG-KEEP @ core FDC-TRANSFER! $1A5 ;
: BYTE-WRITE { byte core -- }
 1 WRITES +! byte CAPTURED ! CFG-DIR @ CFG-ACTIVE @ CFG-KEEP @ core FDC-TRANSFER! ;
: BYTE-BACKEND { core -- }
 ['] BYTE-READ ['] BYTE-WRITE core FDC-TRANSFER-HANDLERS!
 CFG-DIR @ CFG-ACTIVE @ CFG-REQUEST @ core FDC-TRANSFER! ;
: CONFIGURE ( -- )
 3 WRITE 0 WRITE CFG-ND @ WRITE ['] BYTE-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE 0 WRITE ;
: CHECK-TRANSFER { write? nd active request direction keep | expected -- }
 FRESH nd CFG-ND ! active CFG-ACTIVE ! request CFG-REQUEST ! direction CFG-DIR ! keep CFG-KEEP ! CONFIGURE
 nd request AND IRQ FDC-IRQ-LEVEL@ SWAP S" backend request initial line" CHECK
 TRUE 0 IRQ FDC-IRQ-SERVICE!
 write? IF -1 WRITE ELSE READ request IF $A5 ELSE 255 THEN S" data read request or FF independent of DIO" CHECK THEN
 request IF nd keep AND ELSE 0 THEN TO expected
 IRQ FDC-IRQ-LEVEL@ expected S" successful wrapper sync follows ND request alone" CHECK
 READS @ request write? 0= AND S" read callback only on requested reads" CHECK
 WRITES @ request write? AND S" write callback only on requested writes" CHECK
 write? request AND IF CAPTURED @ 255 S" write byte normalizes before callback" CHECK THEN ;
: TEST-TRANSFER-MATRIX ( -- )
 64 0 DO I 1 AND I 1 RSHIFT 1 AND I 2 RSHIFT 1 AND I 3 RSHIFT 1 AND
  I 4 RSHIFT 1 AND I 5 RSHIFT 1 AND CHECK-TRANSFER LOOP ;
: SNAP ( -- ) SENSE SAVED /FDC-SENSE MOVE CORE SAVED-CORE /FDC MOVE IRQ SAVED-IRQ /FDC-IRQ MOVE ;
: SAME ( -- )
 SENSE /FDC-SENSE SAVED /FDC-SENSE COMPARE 0 S" Sense snapshot unchanged" CHECK
 CORE /FDC SAVED-CORE /FDC COMPARE 0 S" core snapshot unchanged" CHECK
 IRQ /FDC-IRQ SAVED-IRQ /FDC-IRQ COMPARE 0 S" IRQ snapshot unchanged" CHECK ;
: MUTATE ( -- ) ACTION @ CASE
 0 OF IRQ SENSE FDC-SENSE-INIT ENDOF
 1 OF SENSE FDC-SENSE-BIND ENDOF
 2 OF TRUE TRUE TRUE TRUE 0 SENSE FDC-SENSE-DRIVE! ENDOF
 3 OF READ DROP ENDOF
 4 OF 8 WRITE ENDOF
 ENDCASE ;
: MUTATE-OBSERVER ( level ns irq -- ) DROP 2DROP MUTATE ;
: DO-SIS ( -- ) 8 WRITE ;
: DO-READ ( -- ) READ DROP ;
: DO-WRITE ( -- ) 17 WRITE ;
: TEST-REENTRY ( -- )
 5 0 DO FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! I ACTION ! ['] MUTATE-OBSERVER IRQ FDC-IRQ-OBSERVE!
  ['] DO-SIS CATCH I 0= IF FDC-IRQ-REENTRY-ERROR ELSE FDC-SENSE-REENTRY-ERROR THEN
  S" all public Sense mutators reject observer reentry" CHECK
  SENSE FSENSE>GUARD + @ 0 S" all reentry failures clean outer scope" CHECK IRQ FIRQ>GUARD + @ 0 S" all observer guards cleaned" CHECK
  CORE FDC>COMMAND-POS + @ 0 S" original FIFO command not collected after entry failure" CHECK
  0 IRQ FDC-IRQ-OBSERVE! 8 WRITE READ $80 S" fresh explicit operation after diagnosed entry failure" CHECK
 LOOP
 5 0 DO FRESH I ACTION ! 2 SENSE FSENSE>GUARD + ! SNAP
  ['] MUTATE CATCH FDC-SENSE-REENTRY-ERROR S" internal guard phase never permits public mutation" CHECK SAME
  0 SENSE FSENSE>GUARD + !
 LOOP ;
: OTHER-CONTEXT { level ns irq -- }
 8 ns SENSE2 FDC-SENSE-DATA! ns SENSE2 FDC-SENSE-DATA@ $80 S" different owner callable in observer" CHECK ;
: TEST-TWO-CONTEXTS ( -- )
 FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! ['] OTHER-CONTEXT IRQ FDC-IRQ-OBSERVE!
 0 FDC-REASON-SEEK POST-MASK \ mask0: no event or reason invented
 8 WRITE READ $80 S" outer owner remains independent" CHECK
 CORE2 FDC-PHASE@ FDC-PHASE-COMMAND S" other owner fully drained" CHECK
 SENSE2 FSENSE>GUARD + @ 0 S" nested other scope cleaned" CHECK
 IRQ2 FDC-IRQ-PENDING@ 0 S" other IRQ no fabricated pending" CHECK ;
: FAIL-OBSERVER ( level ns irq -- ) DROP 2DROP 1 CALLS +! OBSERVER-ERROR THROW ;
: FAIL-BACKEND ( core -- ) DROP BACKEND-ERROR THROW ;
: PUBLISH-THROW { core -- } RESULT7 7 core FDC-PUBLISH-RESULT BACKEND-ERROR THROW ;
: READ-THROW { core -- byte } CFG-DIR @ TRUE FALSE core FDC-TRANSFER! BACKEND-ERROR THROW ;
: WRITE-THROW { byte core -- } byte CAPTURED ! CFG-DIR @ TRUE FALSE core FDC-TRANSFER! BACKEND-ERROR THROW ;
: DO-PARAM ( -- ) 0 WRITE ;
: TEST-ERROR-PRIORITY ( -- )
 2 0 DO
  FRESH 1 CFG-ND ! 1 CFG-ACTIVE ! 1 CFG-REQUEST ! 1 CFG-DIR ! 0 CFG-KEEP ! CONFIGURE
  ['] READ-THROW ['] WRITE-THROW CORE FDC-TRANSFER-HANDLERS! ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
  I IF ['] DO-WRITE ELSE ['] DO-READ THEN CATCH BACKEND-ERROR S" backend error kept even if a finally observer would throw" CHECK
  CALLS @ 0 S" automatic finally SYNC not invoked" CHECK CORE FDC>TRANSFER-REQUEST + @ 0 S" request-clear committed before error" CHECK
  IRQ FDC-IRQ-LEVEL@ 1 S" cache remains diagnostic high until explicit sync" CHECK SENSE FSENSE>GUARD + @ 0 S" backend failure guard cleaned" CHECK
  0 IRQ FDC-IRQ-OBSERVE! IRQ FDC-IRQ-SYNC IRQ FDC-IRQ-LEVEL@ 0 S" explicit caller sync updates line" CHECK
 LOOP
 2 0 DO FRESH 1 CORE FDC>SPECIFY + !
  I IF ['] PUBLISH-THROW ELSE ['] FAIL-BACKEND THEN FDC-CMD-READ-ID CORE FDC-HANDLER!
  1 CORE FDC>TRANSFER-ACTIVE + ! 1 CORE FDC>TRANSFER-REQUEST + ! $A WRITE
  IRQ FDC-IRQ-LEVEL@ 1 S" diagnostic partial command retains old ND request" CHECK
  ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE! ['] DO-PARAM CATCH BACKEND-ERROR S" full command backend error retained" CHECK
  CALLS @ 0 S" full command failure no implicit extra callback" CHECK CORE FDC>TRANSFER-REQUEST + @ 0 S" complete command cleared request before failed backend" CHECK
  IRQ FDC-IRQ-LEVEL@ 1 S" full command failure preserves old IRQ cache" CHECK
  CORE FDC-RESULT-REMAINING I IF 7 ELSE 0 THEN S" result publication retained exactly when backend published" CHECK
  SENSE FSENSE>GUARD + @ 0 S" full command failure cleanup" CHECK
 LOOP ;
: LOG-OBSERVER { level ns irq -- }
 CALLS @ 8 < IF level EDGE-VALUES CALLS @ CELLS + ! ns EDGE-TIMES CALLS @ CELLS + ! THEN 1 CALLS +! ;
: TEST-SAME-TIME ( -- )
 FRESH TRUE 0 IRQ FDC-IRQ-RESET! FALSE 0 IRQ FDC-IRQ-RESET!
 1 100000 IRQ FDC-IRQ-READY! 8 100000 SENSE FDC-SENSE-DATA!
 100000 SENSE FDC-SENSE-DATA@ $80 S" setting pins at first poll uses old low sample for FIFO SIS" CHECK
 ['] LOG-OBSERVER IRQ FDC-IRQ-OBSERVE! 8 1124000 SENSE FDC-SENSE-DATA!
 CALLS @ 2 S" due poll high then FIFO-clear low at same timestamp" CHECK
 EDGE-VALUES @ 1 S" poll high first" CHECK EDGE-VALUES CELL+ @ 0 S" FIFO clear low second" CHECK
 EDGE-TIMES @ 1124000 S" poll exact time" CHECK EDGE-TIMES CELL+ @ 1124000 S" FIFO clear exact same time" CHECK
 1124000 SENSE FDC-SENSE-DATA@ $C0 S" sampled READY reason consumed by same-time command" CHECK
 1124000 SENSE FDC-SENSE-DATA@ 0 S" same-time PCN" CHECK
 CALLS @ 2 S" repeat same time reads do not repoll" CHECK ;
: OTHER-HANDLER ( core -- ) DROP ;
: FUTURE-FIFO ( -- ) 8 5000000 SENSE FDC-SENSE-DATA! ;
: ARM ( -- ) TRUE 0 IRQ FDC-IRQ-RESET! FALSE 0 IRQ FDC-IRQ-RESET! 1 0 IRQ FDC-IRQ-READY! ;
: TEST-STALE ( -- )
 4 0 DO FRESH ARM
  I CASE
   0 OF 0 CORE FDC>OWNER + ! ENDOF
   1 OF SENSE2 CORE FDC>OWNER + ! ENDOF
   2 OF ['] OTHER-HANDLER FDC-CMD-SENSE-INTERRUPT CORE FDC-HANDLER! ENDOF
   3 OF ['] OTHER-HANDLER FDC-CMD-SENSE-DRIVE CORE FDC-HANDLER! ENDOF
  ENDCASE SNAP
  ['] FUTURE-FIFO CATCH FDC-SENSE-OWNER-ERROR S" stale ownership rejected before due polls or FIFO clear" CHECK SAME
 LOOP
 FRESH CORE2 IRQ FDC-IRQ-INIT SNAP
 ['] FUTURE-FIFO CATCH FDC-SENSE-STATE-ERROR S" borrowed IRQ rebound to other core detected" CHECK SAME
 FRESH ARM 99 CORE FDC>PHASE + ! SNAP
 ['] FUTURE-FIFO CATCH FDC-STATE-ERROR S" invalid core phase rejected before time advances" CHECK SAME ;
: TEST-MAX-TIME ( -- )
 FRESH ARM 8 FDC-IRQ-TIME-MAX SENSE FDC-SENSE-DATA!
 FDC-IRQ-TIME-MAX SENSE FDC-SENSE-DATA@ $C0 S" huge jump FIFO consumes real first READY sample" CHECK
 FDC-IRQ-TIME-MAX SENSE FDC-SENSE-DATA@ 0 S" maximum time SIS PCN" CHECK
 IRQ FDC-IRQ-NEXT@ -1 S" maximum timestamp keeps overflow cursor disarmed" CHECK
 8 FDC-IRQ-TIME-MAX SENSE FDC-SENSE-DATA! FDC-IRQ-TIME-MAX SENSE FDC-SENSE-DATA@ $80 S" repeated maximum time creates no new reason" CHECK ;
: START-SEVEN ( -- ) ['] RESULT-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE 0 WRITE ;
: TEST-RESULT-ENTRY-THROW ( -- )
 2 0 DO FRESH 15 CORE FDC-DRIVE-BUSY! START-SEVEN
  TRUE 0 IRQ FDC-IRQ-SERVICE! ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
  I IF ['] DO-WRITE ELSE ['] DO-READ THEN CATCH OBSERVER-ERROR S" result FIFO entry throw occurs before native read or write" CHECK
  CORE FDC-RESULT-REMAINING 7 S" result entry failure consumes no byte" CHECK CORE FDC>DRIVE-BUSY + @ 15 S" result entry failure does not clear busy" CHECK
  IRQ FDC-IRQ-LEVEL@ 0 S" entry service clear already committed" CHECK SENSE FSENSE>GUARD + @ 0 S" result entry failure cleanup" CHECK
 LOOP ;
: TEST-LAST-THROW ( -- )
 3 0 DO FRESH 15 CORE FDC-DRIVE-BUSY!
  I 1 = IF 3 ELSE 1 THEN 15 POST-MASK
  I CASE
   0 OF 4 WRITE 0 WRITE ENDOF
   1 OF 8 WRITE READ DROP ENDOF
   2 OF START-SEVEN 6 0 DO READ DROP LOOP ENDOF
  ENDCASE
  CORE FDC-RESULT-REMAINING 1 S" final throw fixture has one result byte" CHECK
  ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE! ['] DO-READ CATCH OBSERVER-ERROR S" last byte reassert throws after consuming byte" CHECK
  CORE FDC-RESULT-REMAINING 0 S" final throw retains complete result drain" CHECK CORE FDC-PHASE@ FDC-PHASE-COMMAND S" final throw retains command phase" CHECK
  CORE FDC>DRIVE-BUSY + @ I 0= IF 15 ELSE 0 THEN S" busy follows one versus multi-byte result rule even on final exception" CHECK
  IRQ FDC-IRQ-PENDING@ I 1 = IF 2 ELSE 1 THEN S" pending reasons survive final observer error" CHECK
  IRQ FDC-IRQ-LEVEL@ 1 S" reasserted level committed despite throw" CHECK SENSE FSENSE>GUARD + @ 0 S" all result lengths cleanup on final throw" CHECK
 LOOP ;
: TEST-SYNC-THROW ( -- )
 2 0 DO
  FRESH 1 CFG-ND ! 1 CFG-ACTIVE ! 1 CFG-REQUEST ! 0 CFG-DIR ! 0 CFG-KEEP ! CONFIGURE
  ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
  I IF ['] DO-WRITE ELSE ['] DO-READ THEN CATCH OBSERVER-ERROR S" normal byte callback followed by sync observer throw" CHECK
  READS @ WRITES @ + 1 S" byte callback already executed exactly once" CHECK CORE FDC>TRANSFER-REQUEST + @ 0 S" byte callback request clear retained" CHECK
  IRQ FDC-IRQ-LEVEL@ 0 S" successful sync committed low before observer error" CHECK
  SENSE FSENSE>GUARD + @ 0 S" final sync error cleans wrapper guard" CHECK CORE FDC>EXECUTING + @ 0 S" final sync error leaves core guard idle" CHECK
 LOOP ;
: FUTURE-READ ( -- ) 5000000 SENSE FDC-SENSE-DATA@ DROP ;
: TEST-OLD-POLL-THROW ( -- )
 FRESH ARM ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
 ['] FUTURE-READ CATCH OBSERVER-ERROR S" old poll observer fails before FIFO read" CHECK
 IRQ FDC-IRQ-NOW@ 100000 S" only first poll timestamp committed" CHECK IRQ FDC-IRQ-NEXT@ 1124000 S" throwing poll cursor already advanced" CHECK
 CORE FDC-PHASE@ FDC-PHASE-COMMAND S" no native FIFO access after old poll failure" CHECK
 IRQ FDC-IRQ-LEVEL@ 1 S" failed poll notification retains raised IRQ" CHECK SENSE FSENSE>GUARD + @ 0 S" old poll read failure guard cleanup" CHECK ;
TEST-SIS-MATRIX TEST-SEVEN-MATRIX TEST-TRANSFER-MATRIX TEST-REENTRY TEST-TWO-CONTEXTS TEST-ERROR-PRIORITY TEST-SAME-TIME TEST-STALE TEST-MAX-TIME
TEST-RESULT-ENTRY-THROW TEST-LAST-THROW TEST-SYNC-THROW TEST-OLD-POLL-THROW
TEST-END
PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
