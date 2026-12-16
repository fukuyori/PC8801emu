\ Artificial seek/IRQ integration only: no media, timer or ROM.
INCLUDE ./../../src/fdc-seek.fs
INCLUDE ./../../src/fdc-sense.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SEEK ALSO PC88-FDC-SENSE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT
CREATE CORE2 /FDC ALLOT
CREATE IRQ /FDC-IRQ ALLOT
CREATE SENSE /FDC-SENSE ALLOT
-9230 CONSTANT OBSERVER-ERROR
VARIABLE OLD-TOKEN
VARIABLE NEW-TOKEN
: THROW-OBSERVER ( level now irq -- ) DROP 2DROP OBSERVER-ERROR THROW ;

: FRESH ( -- )
 CORE FDC-INIT CORE2 FDC-INIT CORE IRQ FDC-IRQ-INIT IRQ SENSE FDC-SENSE-INIT
 CORE FDC-SEEK-BIND SENSE FDC-SENSE-BIND ;
: SEEK { opcode unit target -- }
 opcode CORE FDC-DATA! unit CORE FDC-DATA! target CORE FDC-DATA! ;
: RECAL { unit -- } $07 CORE FDC-DATA! unit CORE FDC-DATA! ;
: CHECK-BUSY { mask -- } CORE FDC>DRIVE-BUSY + @ mask S" seek busy mask is per unit" CHECK ;
: GET-GENERATION ( unit -- generation ) CORE FDC-SEEK-GENERATION@ ;
: COMPLETE { cylinder unit generation now -- }
 cylinder unit generation now IRQ CORE FDC-SEEK-COMPLETE! ;

: TEST-SEEK-ASYNC ( -- )
 FRESH $0F 5 37 SEEK
 CORE FDC-PHASE@ FDC-PHASE-COMMAND S" seek accepts without immediate result bytes" CHECK
 2 CHECK-BUSY
 1 CORE FDC-CYLINDER@ 0 S" PCN stays at physical start until completion" CHECK
 1 CORE FDC-SEEK-START-PCN@ 0 S" start PCN captured" CHECK
 1 CORE FDC-SEEK-TARGET@ 37 S" requested NCN retained" CHECK
 37 1 DUP GET-GENERATION 100 COMPLETE
 1 CORE FDC-CYLINDER@ 37 S" completion commits unit PCN" CHECK
 1 IRQ FDC-IRQ-PCN@ 37 S" seek completion posts current PCN to IRQ state" CHECK
 1 IRQ FDC-IRQ-REASON@ TRUE S" seek completion fills SIS reason" CHECK DROP DROP DROP
 8 CORE FDC-DATA! CORE FDC-PHASE@ FDC-PHASE-RESULT S" SIS accepts completion reason" CHECK
 CORE FDC-DATA@ $25 S" seek ST0 preserves selected head and unit" CHECK
 CORE FDC-DATA@ 37 S" SIS returns the completed PCN" CHECK
 0 CHECK-BUSY
 FDC-PHASE-COMMAND CORE FDC-PHASE@ S" completion does not invent a result phase" CHECK ;

: TEST-DRIVES-INDEPENDENT ( -- )
 FRESH $0F 0 12 SEEK 12 0 DUP GET-GENERATION 100 COMPLETE
 $0F 3 91 SEEK
 8 CHECK-BUSY
 3 CORE FDC-SEEK-START-PCN@ 0 S" another drive starts from its own PCN" CHECK
 3 CORE FDC-SEEK-TARGET@ 91 S" unit 3 is not aliased to physical unit 1" CHECK
 0 CORE FDC-CYLINDER@ 12 S" unit 0 cylinder remains independent" CHECK
 91 3 DUP GET-GENERATION 200 COMPLETE 3 CORE FDC-CYLINDER@ 91 S" unit 3 completion commits independently" CHECK
 0 CHECK-BUSY ;

: TEST-RECALIBRATE ( -- )
 FRESH $0F 2 48 SEEK 48 2 DUP GET-GENERATION 100 COMPLETE
 6 RECAL
 4 CHECK-BUSY
 2 CORE FDC-SEEK-START-PCN@ 48 S" recalibration records starting PCN" CHECK
 2 CORE FDC-SEEK-TARGET@ 0 S" recalibration targets cylinder zero" CHECK
 2 CORE FDC-CYLINDER@ 48 S" recalibration is asynchronous" CHECK
 0 2 DUP GET-GENERATION 200 COMPLETE
 2 CORE FDC-CYLINDER@ 0 S" recalibration completion reaches track zero" CHECK
 0 CHECK-BUSY ;

: OLD-COMPLETE ( -- ) 99 1 OLD-TOKEN @ 70 IRQ CORE FDC-SEEK-COMPLETE! ;
: START-ONE ( -- ) $0F CORE FDC-DATA! 1 CORE FDC-DATA! 22 CORE FDC-DATA! ;
: ASSERT-RESET ( -- ) TRUE 50 IRQ FDC-IRQ-RESET! ;
: TEST-RESET-INVALIDATES ( -- )
 FRESH $0F 1 33 SEEK 1 GET-GENERATION OLD-TOKEN !
 TRUE 50 IRQ FDC-IRQ-RESET!
 0 CHECK-BUSY 1 CORE FDC-SEEK-TARGET@ 0 S" reset clears pending seek target" CHECK
 ['] OLD-COMPLETE CATCH FDC-SEEK-STATE-ERROR S" reset rejects completion while unit is idle" CHECK
 FALSE 60 IRQ FDC-IRQ-RESET!
 $0F 1 44 SEEK 1 GET-GENERATION NEW-TOKEN !
 ['] OLD-COMPLETE CATCH FDC-SEEK-STATE-ERROR S" pre-reset completion rejected after a new seek starts" CHECK
 NEW-TOKEN @ OLD-TOKEN @ <> TRUE S" reseek receives a distinct generation token" CHECK
 2 CHECK-BUSY 1 CORE FDC-CYLINDER@ 0 S" stale completion leaves new seek state unchanged" CHECK
 44 1 NEW-TOKEN @ 80 COMPLETE
 1 CORE FDC-CYLINDER@ 44 S" current post-reset token completes normally" CHECK ;

: TEST-GENERATION-LIMIT ( -- )
 FRESH FDC-SEEK-GENERATION-MAX 1 CELLS CORE FDC>SEEK-GENERATIONS + + !
 ['] START-ONE CATCH FDC-SEEK-STATE-ERROR S" token increment rejects signed cell overflow" CHECK
 1 CORE FDC-SEEK-GENERATION@ FDC-SEEK-GENERATION-MAX S" overflow leaves generation unchanged" CHECK
 0 CHECK-BUSY
 ['] ASSERT-RESET CATCH FDC-IRQ-RESET-ERROR S" reset refuses generation alias at signed limit before mutation" CHECK
 CORE FDC-PHASE@ FDC-PHASE-EXECUTION S" rejected reset preserves in-flight command phase" CHECK ;

: DO-COMPLETE ( -- ) 55 1 1 CORE FDC-SEEK-GENERATION@ 100 IRQ CORE FDC-SEEK-COMPLETE! ;
: TEST-POSTCOMMIT-ERROR ( -- )
 FRESH $0F 1 55 SEEK
 ['] THROW-OBSERVER IRQ FDC-IRQ-OBSERVE!
 ['] DO-COMPLETE CATCH OBSERVER-ERROR
 S" IRQ observer error propagates after completion commit" CHECK
 0 CHECK-BUSY 1 CORE FDC-CYLINDER@ 55 S" completion state remains committed after observer error" CHECK
 IRQ FDC-IRQ-PENDING@ 2 S" seek reason remains committed after observer error" CHECK ;

TEST-SEEK-ASYNC TEST-DRIVES-INDEPENDENT TEST-RECALIBRATE TEST-RESET-INVALIDATES TEST-GENERATION-LIMIT TEST-POSTCOMMIT-ERROR
TEST-END
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
