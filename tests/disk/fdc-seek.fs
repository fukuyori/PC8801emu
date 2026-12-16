\ Artificial seek mechanics only: no media, timer, IRQ or ROM.
INCLUDE ./../../src/fdc-seek.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-FDC-SEEK ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT
CREATE CORE2 /FDC ALLOT

: FRESH ( -- ) CORE FDC-INIT CORE2 FDC-INIT CORE FDC-SEEK-BIND ;
: SEEK { opcode unit target -- }
 opcode CORE FDC-DATA! unit CORE FDC-DATA! target CORE FDC-DATA! ;
: RECAL { unit -- } $07 CORE FDC-DATA! unit CORE FDC-DATA! ;
: CHECK-BUSY { mask -- } CORE FDC>DRIVE-BUSY + @ mask S" seek busy mask is per unit" CHECK ;

: TEST-SEEK-ASYNC ( -- )
 FRESH $0F 1 37 SEEK
 CORE FDC-PHASE@ FDC-PHASE-COMMAND S" seek accepts without immediate result bytes" CHECK
 2 CHECK-BUSY
 1 CORE FDC-CYLINDER@ 0 S" PCN stays at physical start until completion" CHECK
 1 CORE FDC-SEEK-START-PCN@ 0 S" start PCN captured" CHECK
 1 CORE FDC-SEEK-TARGET@ 37 S" requested NCN retained" CHECK
 37 1 CORE FDC-SEEK-COMPLETE! 37 1 CORE FDC-CYLINDER@ 37 S" completion commits unit PCN" CHECK
 0 CHECK-BUSY
 FDC-PHASE-COMMAND CORE FDC-PHASE@ S" completion does not invent a result phase" CHECK ;

: TEST-DRIVES-INDEPENDENT ( -- )
 FRESH $0F 0 12 SEEK 12 0 CORE FDC-SEEK-COMPLETE!
 $0F 3 91 SEEK
 8 CHECK-BUSY
 3 CORE FDC-SEEK-START-PCN@ 0 S" another drive starts from its own PCN" CHECK
 3 CORE FDC-SEEK-TARGET@ 91 S" unit 3 is not aliased to physical unit 1" CHECK
 0 CORE FDC-CYLINDER@ 12 S" unit 0 cylinder remains independent" CHECK
 91 3 CORE FDC-SEEK-COMPLETE! 91 3 CORE FDC-CYLINDER@ 91 S" unit 3 completion commits independently" CHECK
 0 CHECK-BUSY ;

: TEST-RECALIBRATE ( -- )
 FRESH $0F 2 48 SEEK 48 2 CORE FDC-SEEK-COMPLETE!
 6 RECAL
 4 CHECK-BUSY
 2 CORE FDC-SEEK-START-PCN@ 48 S" recalibration records starting PCN" CHECK
 2 CORE FDC-SEEK-TARGET@ 0 S" recalibration targets cylinder zero" CHECK
 2 CORE FDC-CYLINDER@ 48 S" recalibration is asynchronous" CHECK
 0 2 CORE FDC-SEEK-COMPLETE!
 2 CORE FDC-CYLINDER@ 0 S" recalibration completion reaches track zero" CHECK
 0 CHECK-BUSY ;

TEST-SEEK-ASYNC TEST-DRIVES-INDEPENDENT TEST-RECALIBRATE
." FDC seek backend tests passed" CR
