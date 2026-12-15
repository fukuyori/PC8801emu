INCLUDE ./../../src/fdc-sense.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SENSE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT CREATE IRQ /FDC-IRQ ALLOT CREATE SENSE /FDC-SENSE ALLOT
CREATE RESULT-BYTES 0 C, 1 C, 2 C, 3 C, 4 C, 5 C, 6 C,
CREATE SAVED /FDC-SENSE ALLOT CREATE SAVED-CORE /FDC ALLOT CREATE SAVED-IRQ /FDC-IRQ ALLOT
VARIABLE CALLS VARIABLE EVENT-TIME VARIABLE READS VARIABLE WRITES VARIABLE CAPTURED
-7755 CONSTANT OBSERVER-ERROR -7756 CONSTANT BACKEND-ERROR
: FRESH ( -- ) CORE FDC-INIT CORE IRQ FDC-IRQ-INIT IRQ SENSE FDC-SENSE-INIT SENSE FDC-SENSE-BIND 0 CALLS ! ;
: WRITE ( byte -- ) 0 SENSE FDC-SENSE-DATA! ;
: READ ( -- byte ) 0 SENSE FDC-SENSE-DATA@ ;
: SNAP ( -- ) SENSE SAVED /FDC-SENSE MOVE CORE SAVED-CORE /FDC MOVE IRQ SAVED-IRQ /FDC-IRQ MOVE ;
: SAME ( -- )
 SENSE /FDC-SENSE SAVED /FDC-SENSE COMPARE 0 S" sense unchanged" CHECK
 CORE /FDC SAVED-CORE /FDC COMPARE 0 S" core unchanged" CHECK
 IRQ /FDC-IRQ SAVED-IRQ /FDC-IRQ COMPARE 0 S" irq unchanged" CHECK ;
: POST { unit kind -- } $20 unit OR 60 unit + kind unit 0 IRQ FDC-IRQ-POST! ;
: TEST-SIS ( -- )
 16 0 DO
  FRESH 0 FDC-REASON-SEEK POST 2 FDC-REASON-SEEK POST I CORE FDC-DRIVE-BUSY!
  8 WRITE IRQ FDC-IRQ-LEVEL@ 0 S" SIS command clears service before handler" CHECK
  IRQ FDC-IRQ-PENDING@ 4 S" SIS consumed lowest only" CHECK
  READ $20 S" first SIS status" CHECK CORE FDC>DRIVE-BUSY + @ 0 S" first SIS read clears entire busy mask" CHECK
  IRQ FDC-IRQ-LEVEL@ 0 S" first result does not reassert" CHECK
  READ 60 S" second SIS PCN" CHECK IRQ FDC-IRQ-LEVEL@ 1 S" final result reasserts remaining SEEK" CHECK
  8 WRITE READ $22 S" next pending unit" CHECK READ 62 S" next PCN" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" no more pending line low" CHECK
 LOOP
 FRESH 0 FDC-REASON-SEEK POST 2 FDC-REASON-READY POST 8 WRITE READ DROP READ DROP
 IRQ FDC-IRQ-PENDING@ 4 S" ready pending remains" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" remaining READY alone not reasserted" CHECK
 8 WRITE READ $22 S" READY reason can still be consumed" CHECK READ 62 S" READY PCN" CHECK ;
: PUBLISH7 ( core -- ) RESULT-BYTES 7 ROT FDC-PUBLISH-RESULT ;
: COMMAND7 ( -- ) ['] PUBLISH7 FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE 0 WRITE ;
: TEST-RESULTS ( -- )
 16 0 DO
  FRESH I CORE FDC-DRIVE-BUSY! $10 WRITE READ $80 S" invalid one-byte result" CHECK
  CORE FDC>DRIVE-BUSY + @ I S" one-byte result never enters remaining1 transition" CHECK
  4 WRITE 0 WRITE CORE FDC-RESULT-REMAINING 1 S" SDS one byte" CHECK READ 0 S" SDS no invented drive flags" CHECK
  CORE FDC>DRIVE-BUSY + @ I S" SDS one byte does not clear busy" CHECK
  COMMAND7
  5 0 DO READ I S" data result bytes first five" CHECK CORE FDC>DRIVE-BUSY + @ J S" busy unchanged before remaining1" CHECK LOOP
  READ 5 S" sixth data byte" CHECK CORE FDC>DRIVE-BUSY + @ 0 S" arbitrary seven-byte result clears all busy at remaining1" CHECK
  READ 6 S" seventh data byte" CHECK CORE FDC-PHASE@ FDC-PHASE-COMMAND S" result finished" CHECK
 LOOP ;
: TEST-ENTRY ( -- )
 FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! READ 255 S" empty command read FF" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" even empty read clears service" CHECK
 3 WRITE TRUE 0 IRQ FDC-IRQ-SERVICE! READ 255 S" partial command read injects FF" CHECK
 CORE FDC>COMMAND-POS + @ 2 S" partial read actually appended one parameter" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" partial read clears service" CHECK
 0 WRITE $10 WRITE TRUE 0 IRQ FDC-IRQ-SERVICE! 99 WRITE
 CORE FDC-RESULT-REMAINING 1 S" result write ignored" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" ignored result write clears service" CHECK READ DROP
 TRUE 0 IRQ FDC-IRQ-RESET! TRUE 0 IRQ FDC-IRQ-SERVICE! READ 255 S" held read FF" CHECK
 8 WRITE CORE FDC-PHASE@ FDC-PHASE-RESET S" held write does not execute SIS" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" held line remains low" CHECK ;
: TRANSFER-READ { core -- byte }
 1 READS +! 1 TRUE FALSE core FDC-TRANSFER! $1AB ;
: TRANSFER-WRITE { byte core -- }
 1 WRITES +! byte CAPTURED ! 0 TRUE FALSE core FDC-TRANSFER! ;
: TRANSFER-BACKEND { core -- }
 ['] TRANSFER-READ ['] TRANSFER-WRITE core FDC-TRANSFER-HANDLERS!
 1 TRUE TRUE core FDC-TRANSFER! ;
: EXEC ( -- ) 3 WRITE 0 WRITE 1 WRITE ['] TRANSFER-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE 0 WRITE ;
: TEST-TRANSFER ( -- )
 FRESH 0 READS ! 0 WRITES ! EXEC IRQ FDC-IRQ-LEVEL@ 1 S" backend ND request synchronized after command" CHECK
 FALSE 0 IRQ FDC-IRQ-SERVICE! IRQ FDC-IRQ-LEVEL@ 1 S" ND request survives service clear" CHECK
 READ $AB S" byte callback normalized" CHECK READS @ 1 S" read once" CHECK IRQ FDC-IRQ-LEVEL@ 0 S" successful read synchronizes request clear" CHECK
 1 TRUE TRUE CORE FDC-TRANSFER! IRQ FDC-IRQ-SYNC -1 WRITE
 CAPTURED @ 255 S" wrong direction write forwarded normalized" CHECK WRITES @ 1 S" wrong direction callback once" CHECK
 IRQ FDC-IRQ-LEVEL@ 0 S" write cleared byte request and synchronized" CHECK
 READ 255 S" no request reads FF" CHECK 1 WRITE WRITES @ 1 S" no request write ignored" CHECK ;
: FAIL-OBSERVER { level ns irq -- } 1 CALLS +! ns EVENT-TIME ! OBSERVER-ERROR THROW ;
: BAD-READ ( -- ) 9 SENSE FDC-SENSE-DATA@ DROP ;
: BAD-WRITE ( -- ) 8 9 SENSE FDC-SENSE-DATA! ;
: DO-READ ( -- ) READ DROP ;
: DO-SIS ( -- ) 8 WRITE ;
: DO-PARAMETER ( -- ) 0 WRITE ;
: DO-FUTURE ( -- ) 8 5000000 SENSE FDC-SENSE-DATA! ;
: PUBLISH-THROW { core -- } RESULT-BYTES 7 core FDC-PUBLISH-RESULT BACKEND-ERROR THROW ;
: READ-THROW { core -- byte } 1 TRUE FALSE core FDC-TRANSFER! BACKEND-ERROR THROW ;
: REENTER-READ ( level ns irq -- ) DROP 2DROP READ DROP ;
: REENTER-RAW-SIS ( level ns irq -- ) DROP 2DROP 8 CORE FDC-DATA! ;
: DIRECT-HANDLER ( -- ) CORE (FDC-SENSE-INTERRUPT) ;
: CHECK-CLEAR { core -- }
 core FDC>TRANSFER-REQUEST + @ 0 S" complete command clears old request before backend" CHECK
 core FDC>TRANSFER-ACTIVE + @ 0 S" complete command clears old active before backend" CHECK
 core PUBLISH7 ;
: TEST-COMPLETE-GUARD ( -- )
 FRESH ['] CHECK-CLEAR FDC-CMD-READ-ID CORE FDC-HANDLER!
 1 CORE FDC>TRANSFER-REQUEST + ! 1 CORE FDC>TRANSFER-ACTIVE + !
 $A WRITE
 CORE FDC>COMMAND-POS + @ 1 S" partial command still collecting" CHECK
 CORE FDC>TRANSFER-REQUEST + @ 1 S" partial command did not clear request" CHECK
 CORE FDC>TRANSFER-ACTIVE + @ 1 S" partial command did not clear active" CHECK 0 WRITE
 FRESH FDC-PHASE-EXECUTION CORE FDC>PHASE + ! FDC-CMD-SENSE-INTERRUPT CORE FDC>ID + !
 2 SENSE FSENSE>GUARD + ! ['] DIRECT-HANDLER CATCH FDC-SENSE-REENTRY-ERROR S" internal phase2 alone cannot impersonate core callback" CHECK
 CORE FDC-RESULT-REMAINING 0 S" invalid phase2 cannot publish" CHECK 0 SENSE FSENSE>GUARD + ! ;
: TEST-ERRORS ( -- )
 FRESH 10 IRQ FDC-IRQ-ADVANCE SNAP ['] BAD-READ CATCH FDC-IRQ-TIME-ERROR S" past read preflight" CHECK SAME
 ['] BAD-WRITE CATCH FDC-IRQ-TIME-ERROR S" past write preflight" CHECK SAME
 FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
 ['] DO-SIS CATCH OBSERVER-ERROR S" FIFO entry clear callback throws" CHECK
 CORE FDC>COMMAND-POS + @ 0 S" failed clear did not collect command" CHECK CORE FDC-PHASE@ FDC-PHASE-COMMAND S" entry failure leaves command phase" CHECK
 IRQ FDC-IRQ-LEVEL@ 0 S" entry clear committed" CHECK SENSE FSENSE>GUARD + @ 0 S" entry failure guard cleanup" CHECK
 FRESH TRUE 0 IRQ FDC-IRQ-RESET! FALSE 0 IRQ FDC-IRQ-RESET! 1 0 IRQ FDC-IRQ-READY!
 ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE! ['] DO-FUTURE CATCH OBSERVER-ERROR S" old poll fails before FIFO" CHECK
 CORE FDC>COMMAND-POS + @ 0 S" old poll failure no byte collection" CHECK IRQ FDC-IRQ-NOW@ 100000 S" only old poll time committed" CHECK
 SENSE FSENSE>GUARD + @ 0 S" old poll failure cleanup" CHECK
 FRESH ['] PUBLISH-THROW FDC-CMD-READ-ID CORE FDC-HANDLER! $A WRITE
 ['] DO-PARAMETER CATCH BACKEND-ERROR S" backend original throw kept" CHECK
 CORE FDC-RESULT-REMAINING 7 S" published result kept after backend throw" CHECK SENSE FSENSE>GUARD + @ 0 S" backend failure scope cleanup" CHECK
 FRESH EXEC ['] READ-THROW ['] TRANSFER-WRITE CORE FDC-TRANSFER-HANDLERS!
 ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE! ['] DO-READ CATCH BACKEND-ERROR S" no finally SYNC replaces backend error" CHECK
 CORE FDC>TRANSFER-REQUEST + @ 0 S" backend request clear already committed" CHECK
 IRQ FDC-IRQ-LEVEL@ 1 S" line intentionally stale until explicit recovery sync" CHECK
 SENSE FSENSE>GUARD + @ 0 S" transfer throw cleanup" CHECK
 0 IRQ FDC-IRQ-OBSERVE! IRQ FDC-IRQ-SYNC IRQ FDC-IRQ-LEVEL@ 0 S" caller explicit sync recovers diagnostic line" CHECK
 FRESH 0 FDC-REASON-SEEK POST 2 FDC-REASON-SEEK POST 8 WRITE READ DROP ['] FAIL-OBSERVER IRQ FDC-IRQ-OBSERVE!
 ['] DO-READ CATCH OBSERVER-ERROR S" final result reassert callback fails after byte consumed" CHECK
 CORE FDC-RESULT-REMAINING 0 S" final result consumption retained" CHECK CORE FDC-PHASE@ FDC-PHASE-COMMAND S" final result already returned to command" CHECK
 IRQ FDC-IRQ-PENDING@ 4 S" other seek reason retained" CHECK IRQ FDC-IRQ-LEVEL@ 1 S" reasserted line retained" CHECK SENSE FSENSE>GUARD + @ 0 S" final result failure cleanup" CHECK
 FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! ['] REENTER-READ IRQ FDC-IRQ-OBSERVE!
 ['] DO-SIS CATCH FDC-SENSE-REENTRY-ERROR S" wrapper callback cannot reenter public read" CHECK SENSE FSENSE>GUARD + @ 0 S" public reentry cleanup" CHECK
 FRESH TRUE 0 IRQ FDC-IRQ-SERVICE! ['] REENTER-RAW-SIS IRQ FDC-IRQ-OBSERVE!
 ['] DO-SIS CATCH FDC-SENSE-REENTRY-ERROR S" wrapper phase1 refuses raw SIS before publish" CHECK
 CORE FDC-RESULT-REMAINING 0 S" raw SIS bypass does not publish" CHECK SENSE FSENSE>GUARD + @ 0 S" raw bypass guard cleanup" CHECK ;
TEST-SIS TEST-RESULTS TEST-ENTRY TEST-TRANSFER TEST-COMPLETE-GUARD TEST-ERRORS
TEST-END
PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
