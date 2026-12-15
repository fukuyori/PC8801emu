INCLUDE ./../../src/z80/trace-loader.fs
INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL
6 CELLS CONSTANT /OBSERVATION
CREATE LOG 256 /OBSERVATION * ALLOT VARIABLE COUNT-OBS VARIABLE FAIL-OBS VARIABLE REENTER
VARIABLE MMIO-READS VARIABLE MMIO-WRITES VARIABLE MMIO-MARKER
CREATE EXPECT-KIND 0 , 1 , 1 , 1 , 0 , 1 , 1 , 2 ,
CREATE EXPECT-ADDRESS 0 , 1 , 2 , $C000 , 3 , 4 , 5 , $C001 ,
CREATE EXPECT-START 0 , 4 , 7 , 10 , 13 , 17 , 20 , 23 ,
CREATE EXPECT-END 4 , 7 , 10 , 13 , 17 , 20 , 23 , 26 ,
CREATE SAVED-CPU /CPU ALLOT CREATE SAVED-RAM 65536 ALLOT
: ENTRY ( index -- addr ) /OBSERVATION * LOG + ;
: OBS-FIELD ( index field -- value ) CELLS SWAP ENTRY + @ ;
: OBSERVE { kind address base-t start-t end-t | record -- }
 COUNT-OBS @ ENTRY TO record kind record ! address record CELL+ ! base-t record 2 CELLS + !
 start-t record 3 CELLS + ! end-t record 4 CELLS + ! ACTIVE-CPU @ record 5 CELLS + ! 1 COUNT-OBS +!
 CYCLES @ end-t S" END observer sees completion time" CHECK
 REENTER @ IF $C000 RD DROP THEN FAIL-OBS @ IF -7775 THROW THEN ;
: FRESH ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT MAIN-CPU CPU-SELECT
 0 COUNT-OBS ! FALSE FAIL-OBS ! FALSE REENTER ! 0 MMIO-READS ! 0 MMIO-WRITES !
 ['] OBSERVE IS Z80-BUS-OBSERVER ;
: PROGRAM ( -- )
 $3A MAIN-RAM C! 0 MAIN-RAM 1+ C! $C0 MAIN-RAM 2 + C!
 $32 MAIN-RAM 3 + C! 1 MAIN-RAM 4 + C! $C0 MAIN-RAM 5 + C! $66 MAIN-RAM $C000 + C! ;
: STEP-MAIN ( -- ) MAIN-CPU CPU-SELECT CYCLES @ 1+ MAIN-CPU CPU-RUN ;
: TEST-DIRECT ( -- )
 FRESH PROGRAM -99 IO-CYCLE ! STEP-MAIN STEP-MAIN
 COUNT-OBS @ 8 S" two actual LD instructions report all fetch operand read write cycles" CHECK
 8 0 DO I 0 OBS-FIELD EXPECT-KIND I CELLS + @ S" generated cycle kind exact" CHECK
  I 1 OBS-FIELD EXPECT-ADDRESS I CELLS + @ S" address independent expectation" CHECK
  I 3 OBS-FIELD EXPECT-START I CELLS + @ S" bus origin before own waits" CHECK
  I 4 OBS-FIELD EXPECT-END I CELLS + @ S" direct-page completion time" CHECK
  I 5 OBS-FIELD MAIN-CPU S" main identity queried by observer" CHECK LOOP
 R.A @ $66 S" direct read result preserved" CHECK MAIN-RAM $C001 + C@ $66 S" direct write committed" CHECK
 CYCLES @ 26 S" tracing adds no emulated cycles" CHECK IO-CYCLE @ -99 S" direct pages leave IO marker untouched" CHECK
 /CPU 4664 S" context ABI unchanged" CHECK CPU-LAYOUT? TRUE S" contiguous scalar layout unchanged" CHECK ;
: MMIO-READ ( address -- byte ) DROP 1 MMIO-READS +! IO-CYCLE @ MMIO-MARKER ! 2 CYCLES +! $5A ;
: MMIO-WRITE ( byte address -- ) 2DROP 1 MMIO-WRITES +! IO-CYCLE @ MMIO-MARKER ! 3 CYCLES +! ;
: TEST-MMIO ( -- )
 FRESH PROGRAM $C0 1 MAP-IO ['] MMIO-READ IO-READ-XT ! ['] MMIO-WRITE IO-WRITE-XT ! CPU-FLUSH
 STEP-MAIN 3 0 OBS-FIELD Z80-BUS-RD S" mapped IO read is still RD not inferred fetch" CHECK
 3 3 OBS-FIELD 10 S" read starts before callback delay" CHECK 3 4 OBS-FIELD 15 S" read completion includes callback delay" CHECK
 MMIO-MARKER @ 11 S" IO-CYCLE remains second T before callback extra delay" CHECK
 STEP-MAIN 7 0 OBS-FIELD Z80-BUS-WR S" mapped IO write explicit kind" CHECK
 7 3 OBS-FIELD 25 S" previous callback waits contribute to next bus origin" CHECK
 7 4 OBS-FIELD 31 S" write callback extra delay observed" CHECK MMIO-MARKER @ 26 S" write IO marker independent of END" CHECK
 MMIO-READS @ 1 S" observer does not duplicate MMIO reads" CHECK MMIO-WRITES @ 1 S" observer does not duplicate MMIO writes" CHECK ;
: WAIT2 ( address -- ) DROP 2 CYCLES +! ;
: TEST-CONTEND-AND-IDLE ( -- )
 FRESH PROGRAM CONTEND-PAGES 256 1 FILL ['] WAIT2 CONTEND-XT ! CPU-FLUSH STEP-MAIN
 0 3 OBS-FIELD 0 S" M1 origin before CONTEND" CHECK 0 4 OBS-FIELD 6 S" M1 includes existing two T contention" CHECK
 CYCLES @ 21 S" instruction retains all four existing waits" CHECK
 FRESH $09 MAIN-RAM C! 1 R.BC ! 2 R.HL ! CPU-FLUSH STEP-MAIN
 COUNT-OBS @ 8 S" ADD HL includes M1 and seven logical idle T states" CHECK
 7 0 DO I 1+ 0 OBS-FIELD Z80-BUS-IDLE S" idle has separate type from RD and M1" CHECK
  I 1+ 2 OBS-FIELD 1 S" idle baseline is one T" CHECK LOOP
 CYCLES @ 11 S" debug idle preserves instruction total" CHECK R.HL @ 3 S" debug idle preserves operation result" CHECK ;
: TEST-HALT-SUB ( -- )
 FRESH $76 MAIN-RAM C! STEP-MAIN 0 COUNT-OBS !
 16 MAIN-CPU CPU-RUN COUNT-OBS @ 3 S" HALT logical progress reported in four T units" CHECK
 3 0 DO I 0 OBS-FIELD Z80-BUS-HALT S" HALT separate type" CHECK I 2 OBS-FIELD 4 S" HALT base four" CHECK LOOP
 R.PC @ 1 S" debug HALT preserves post-HALT PC" CHECK R.R @ 4 S" HALT advances refresh count" CHECK
 FRESH SUB-CPU CPU-SELECT CPU-FLUSH 1 SUB-CPU CPU-RUN
 0 5 OBS-FIELD SUB-CPU S" observer distinguishes SUB via current active context" CHECK
 SUB-CPU CTX-BUS + @ 4 S" SUB NOP timing unchanged" CHECK MAIN-CPU CTX-BUS + @ 0 S" MAIN state independent" CHECK ;
: TEST-CALL ( -- )
 FRESH $CD MAIN-RAM C! $34 MAIN-RAM 1+ C! $12 MAIN-RAM 2 + C!
 $1000 R.SP ! CPU-FLUSH STEP-MAIN COUNT-OBS @ 6 S" CALL reports fetch operands idle and both stack writes" CHECK
 3 0 OBS-FIELD Z80-BUS-IDLE S" CALL internal T classified as idle" CHECK
 3 1 OBS-FIELD 2 S" CALL idle holds last operand address" CHECK
 4 0 OBS-FIELD Z80-BUS-WR S" first CALL stack access is write" CHECK 4 1 OBS-FIELD $0FFF S" CALL high return byte address" CHECK
 5 0 OBS-FIELD Z80-BUS-WR S" second CALL stack access is write" CHECK 5 1 OBS-FIELD $0FFE S" CALL low return byte address" CHECK
 CYCLES @ 17 S" CALL timing unchanged" CHECK R.PC @ $1234 S" CALL target unchanged" CHECK
 MAIN-RAM $0FFE + C@ 3 S" CALL return low byte committed" CHECK ;
: FAIL-MMIO ( address -- byte ) DROP -7776 THROW ;
: FAIL-CONTEND ( address -- ) DROP -7777 THROW ;
: TEST-ERRORS ( -- )
 FRESH PROGRAM TRUE FAIL-OBS ! ['] STEP-MAIN CATCH -7775 S" observer original exception propagated" CHECK
 CPU-RUNNING @ FALSE S" CPU execution guard cleared after observer failure" CHECK
 Z80-TRACE-BUSY @ FALSE S" observer guard cleared after throw" CHECK
 R.PC @ 1 S" observer throws after fetch committed" CHECK CYCLES @ 4 S" observer failure retains committed fetch time" CHECK
 FRESH PROGRAM $C0 1 MAP-IO ['] FAIL-MMIO IO-READ-XT ! CPU-FLUSH
 ['] STEP-MAIN CATCH -7776 S" old MMIO error preserved" CHECK COUNT-OBS @ 3 S" incomplete failing RD emits no fake END; successful prefix only" CHECK
 CPU-RUNNING @ FALSE S" old callback error clears CPU guard" CHECK
 FRESH PROGRAM CONTEND-PAGES 256 1 FILL ['] FAIL-CONTEND CONTEND-XT ! CPU-FLUSH
 ['] STEP-MAIN CATCH -7777 S" old CONTEND exception preserved" CHECK
 COUNT-OBS @ 0 S" uncompleted M1 emits no fake END" CHECK CPU-RUNNING @ FALSE S" CONTEND throw clears CPU guard" CHECK
 FRESH TRUE REENTER ! ['] STEP-MAIN CATCH Z80-TRACE-STATE-ERROR S" observer bus reentry rejected" CHECK
 CPU-RUNNING @ FALSE S" bus reentry clears CPU guard" CHECK Z80-TRACE-BUSY @ FALSE S" bus reentry clears observer guard" CHECK ;
: TEST-NONINTERFERENCE ( -- )
 FRESH PROGRAM ['] (NO-Z80-BUS-OBSERVER) IS Z80-BUS-OBSERVER STEP-MAIN STEP-MAIN
 CPU-FLUSH MAIN-CPU SAVED-CPU /CPU MOVE MAIN-RAM SAVED-RAM 65536 MOVE
 FRESH PROGRAM STEP-MAIN STEP-MAIN CPU-FLUSH
 MAIN-CPU /CPU SAVED-CPU /CPU COMPARE 0 S" recorded and no-op observer runs preserve whole CPU state including cycles and maps" CHECK
 MAIN-RAM 65536 SAVED-RAM 65536 COMPARE 0 S" recorded and no-op observer runs preserve all RAM bytes" CHECK ;
TEST-DIRECT TEST-MMIO TEST-CONTEND-AND-IDLE TEST-HALT-SUB TEST-CALL TEST-ERRORS TEST-NONINTERFERENCE
TEST-END BYE
