INCLUDE ./../../src/audio/opn-main.fs
INCLUDE ./../support/assert.fs
ONLY FORTH
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-FM ALSO PC88-OPN ALSO PC88-OPN-MAIN ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FM-A /FM ALLOT CREATE OPN-A /OPN ALLOT
CREATE FM-B /FM ALLOT CREATE OPN-B /OPN ALLOT
CREATE ZERO-OPN /OPN ALLOT ZERO-OPN /OPN ERASE
CREATE SAVED-OPN /OPN ALLOT CREATE SAVED-FM /FM ALLOT
CREATE SAVED-SUB /CPU ALLOT CREATE SAVED-SUB-RAM 65536 ALLOT
CREATE SAVED-OTHER-OPN /OPN ALLOT CREATE SAVED-OTHER-FM /FM ALLOT
VARIABLE RAW-PINS VARIABLE INPUT-NOW VARIABLE PIN6 VARIABLE PIN7 VARIABLE OUTPUT-NOW VARIABLE OUTPUT-COUNT
: CONTROLLER-IN ( now -- byte ) INPUT-NOW ! RAW-PINS @ ;
: PINS ( pin6 pin7 now -- ) OUTPUT-NOW ! PIN7 ! PIN6 ! 1 OUTPUT-COUNT +! ;
: THROW-INPUT ( now -- byte ) DROP -7778 THROW ;
: THROW-PINS ( pin6 pin7 now -- ) 2DROP DROP -7779 THROW ;
: FRESH ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 $6A FILL
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 FM-A FM-RESET FM-A OPN-A OPN-INIT FM-B FM-RESET FM-B OPN-B OPN-INIT
 MAIN-OPN-PORTS-RESET OPN-A MAIN-OPN-ATTACH 0 OUTPUT-COUNT ! ;
: AT-CYCLE ( clocks -- ) MAIN-CPU CPU-SELECT CYCLES ! CPU-FLUSH ;
: SELECT-REG ( reg -- ) $44 MAIN-PORT-OUT ;
: WRITE-REG ( value reg -- ) SELECT-REG $45 MAIN-PORT-OUT ;
: SNAPSHOT ( -- ) OPN-A SAVED-OPN /OPN MOVE FM-A SAVED-FM /FM MOVE ;
: UNCHANGED ( -- )
 OPN-A /OPN SAVED-OPN /OPN COMPARE 0 S" rejected operation preserves full OPN" CHECK
 FM-A /FM SAVED-FM /FM COMPARE 0 S" rejected operation preserves full FM" CHECK ;
: TEST-DEFAULT ( -- )
 FRESH $44 MAIN-PORT-IN 0 S" cold MAIN status has no real timer flags" CHECK
 $E SELECT-REG $45 MAIN-PORT-IN $FF S" unconnected standard PA input high" CHECK
 $F SELECT-REG $45 MAIN-PORT-IN $FF S" unconnected standard PB input high" CHECK
 OUTPUT-COUNT @ 0 S" attach and cold inputs do not emit pin writes" CHECK
 ['] CONTROLLER-IN IS MAIN-OPN-EXTERNAL-IN ['] PINS IS MAIN-OPN-PINS-OUT
 256 0 DO
  I RAW-PINS ! $E SELECT-REG $45 MAIN-PORT-IN I 15 AND $F0 OR S" PA controller bits0to3 with high nibble pullups" CHECK
  $F SELECT-REG $45 MAIN-PORT-IN I 4 RSHIFT 3 AND $FC OR S" PB controller bits4to5 with high6bits" CHECK
 LOOP
 256 0 DO
  I 8 LSHIFT $44 OR 0 SWAP MAIN-PORT-OUT
  I 8 LSHIFT $45 OR MAIN-PORT-IN 0 S" full16bit data port alias" CHECK
 LOOP ;
: TEST-GPIO ( -- )
 FRESH ['] PINS IS MAIN-OPN-PINS-OUT $C0 7 WRITE-REG
 OUTPUT-COUNT @ 0 S" direction-only change does not drive pins" CHECK
 4 0 DO
  I $F WRITE-REG
  PIN6 @ I 1 AND S" PB bit0 to pin6" CHECK
  PIN7 @ I 1 RSHIFT 1 AND S" PB bit1 to pin7" CHECK
 LOOP
 $AA $E WRITE-REG OUTPUT-COUNT @ 4 S" PA output is not wired to controller pins" CHECK
 100 AT-CYCLE 3 $F WRITE-REG
 OUTPUT-NOW @ 100 S" pin observer receives chipclocks" CHECK
 OPN-A OPN>NOW + @ 100 S" observer follows committed chip time" CHECK
 OPN-A OPN>BUSY-END + @ 292 S" observer follows committed BUSY" CHECK
 $2F SELECT-REG $FFFFFFFF FM-A FM-EG-COUNTER + !
 MAIN-OPN-WARM-RESET
 OPN-A OPN-ADDRESS@ $2F S" MAIN warm keeps selected register" CHECK
 OPN-A OPN-PRESCALE@ 2 S" MAIN warm keeps prescale" CHECK
 OPN-A OPN>NOW + @ 100 S" MAIN warm keeps last chip time" CHECK
 OPN-A OPN>BUSY-END + @ 292 S" MAIN warm keeps previous deadline" CHECK
 7 OPN-A OPN-SSG-REG@ 0 S" warm reset restores both input directions" CHECK
 FM-A FM-EG-COUNTER + @ $FFFFFFFF S" warm reset retains EG counter" CHECK
 OUTPUT-COUNT @ 5 S" warm reset does not invent pin callbacks" CHECK
 PIN6 @ 1 S" external diagnostic pin6 observation remains after reset" CHECK
 PIN7 @ 1 S" external diagnostic pin7 observation remains after reset" CHECK ;
: TEST-CPU ( -- )
 FRESH MAIN-CPU CPU-SELECT $8000 R.PC ! $30 R.A ! 777 IO-CYCLE ! CPU-FLUSH
 $D3 MAIN-RAM $8000 + C! $44 MAIN-RAM $8001 + C!
 $D3 MAIN-RAM $8002 + C! $45 MAIN-RAM $8003 + C!
 $DB MAIN-RAM $8004 + C! $44 MAIN-RAM $8005 + C!
 TRUE IO-TRACE! 1 MAIN-CPU CPU-RUN
 OPN-A OPN>NOW + @ 7 S" real address output at I/O start T7" CHECK
 OPN-A OPN>BUSY-END + @ 0 S" real address write does not start BUSY" CHECK
 12 MAIN-CPU CPU-RUN
 OPN-A OPN>NOW + @ 18 S" real data output at I/O start T18" CHECK
 OPN-A OPN>BUSY-END + @ 210 S" BUSY deadline from port start not instruction end" CHECK
 23 MAIN-CPU CPU-RUN R.A @ $80 S" real IN sees BUSY" CHECK
 2 IO-TRACE@ TRACE-CYCLES + @ 29 S" status input trace marks same chipclock" CHECK
 IO-CYCLE @ 777 S" MAIN OPN does not use stale memory IO-CYCLE" CHECK
 209 AT-CYCLE $44 MAIN-PORT-IN $80 S" MAIN BUSY before deadline" CHECK
 210 AT-CYCLE $44 MAIN-PORT-IN 0 S" MAIN BUSY boundary exclusive" CHECK
 $2F SELECT-REG $55 $30 WRITE-REG
 OPN-A OPN>BUSY-END + @ 274 S" prescale2 alters BUSY metadata" CHECK
 274 AT-CYCLE $44 MAIN-PORT-IN 0 S" prescale2 deadline exclusive" CHECK ;
: TEST-CPU-GPIO ( -- )
 FRESH $A5 RAW-PINS ! ['] CONTROLLER-IN IS MAIN-OPN-EXTERNAL-IN
 MAIN-CPU CPU-SELECT $8000 R.PC ! $E R.A ! CPU-FLUSH
 $D3 MAIN-RAM $8000 + C! $44 MAIN-RAM $8001 + C!
 $DB MAIN-RAM $8002 + C! $45 MAIN-RAM $8003 + C!
 1 MAIN-CPU CPU-RUN 12 MAIN-CPU CPU-RUN
 R.A @ $F5 S" real IN45 reads standard PA wiring" CHECK
 INPUT-NOW @ 18 S" real GPIO input callback gets port-start chipclock" CHECK
 OPN-A OPN>NOW + @ 18 S" real GPIO input commits requested clock" CHECK ;
: READ45 ( -- ) $45 MAIN-PORT-IN DROP ;
: READ44 ( -- ) $44 MAIN-PORT-IN DROP ;
: WRITE44 ( -- ) $30 $44 MAIN-PORT-OUT ;
: WRITE45 ( -- ) $66 $45 MAIN-PORT-OUT ;
: NULL-ATTACH ( -- ) 0 MAIN-OPN-ATTACH ;
: COLD-ATTACH ( -- ) ZERO-OPN MAIN-OPN-ATTACH ;
: TEST-ERRORS ( -- )
 FRESH SNAPSHOT
 ['] NULL-ATTACH CATCH OPN-STATE-ERROR S" null attach rejected before dereference" CHECK UNCHANGED
 ['] COLD-ATTACH CATCH OPN-STATE-ERROR S" uninitialized attach rejected" CHECK UNCHANGED
 MAIN-OPN@ OPN-A S" failed attach keeps old borrow" CHECK
 MAIN-IN-HANDLERS $44 CELLS + @ ['] MAIN-OPN-IN44 S" failed attach keeps I/O table" CHECK
 100 AT-CYCLE $E SELECT-REG SNAPSHOT
 99 AT-CYCLE ['] READ44 CATCH OPN-TIME-ERROR S" past MAIN status rejected" CHECK UNCHANGED
 ['] READ45 CATCH OPN-TIME-ERROR S" past MAIN data read rejected" CHECK UNCHANGED
 ['] WRITE44 CATCH OPN-TIME-ERROR S" past MAIN address rejected" CHECK UNCHANGED
 ['] WRITE45 CATCH OPN-TIME-ERROR S" past MAIN data write rejected" CHECK UNCHANGED
 101 AT-CYCLE ['] THROW-INPUT IS MAIN-OPN-EXTERNAL-IN
 ['] READ45 CATCH -7778 S" MAIN input callback exception propagates" CHECK UNCHANGED
 ['] (OPN-NO-CONTROLLER) IS MAIN-OPN-EXTERNAL-IN
 101 AT-CYCLE $80 7 WRITE-REG $F SELECT-REG ['] THROW-PINS IS MAIN-OPN-PINS-OUT
 ['] WRITE45 CATCH -7779 S" MAIN pin observer exception follows commit" CHECK
 $F OPN-A OPN-SSG-REG@ $66 S" failed observer keeps new PB latch" CHECK
 OPN-A OPN>NOW + @ 101 S" failed observer keeps new time" CHECK
 OPN-A OPN>BUSY-END + @ 293 S" failed observer keeps BUSY" CHECK ;
: UNDER-SUB { xt | error -- error }
 SUB-CPU CPU-SELECT TRUE CPU-RUNNING ! xt CATCH TO error FALSE CPU-RUNNING ! error ;
: TEST-SUB-RESET ( -- )
 FRESH OPN-B SAVED-OTHER-OPN /OPN MOVE FM-B SAVED-OTHER-FM /FM MOVE
 SUB-CPU CPU-SELECT 77777 CYCLES ! CPU-FLUSH
 SUB-CPU SAVED-SUB /CPU MOVE SUB-RAM SAVED-SUB-RAM 65536 MOVE SNAPSHOT
 ['] WRITE44 UNDER-SUB -8803 S" running SUB cannot select MAIN OPN register" CHECK UNCHANGED
 ['] WRITE45 UNDER-SUB -8803 S" running SUB cannot write MAIN OPN" CHECK UNCHANGED
 ['] READ44 UNDER-SUB -8803 S" running SUB cannot read MAIN status" CHECK UNCHANGED
 ['] READ45 UNDER-SUB -8803 S" running SUB cannot read MAIN data" CHECK UNCHANGED
 ['] MAIN-OPN-WARM-RESET UNDER-SUB -8803 S" running SUB cannot warm reset MAIN OPN" CHECK UNCHANGED
 CPU-FLUSH SUB-CPU /CPU SAVED-SUB /CPU COMPARE 0 S" rejected calls preserve whole SUB context" CHECK
 SUB-RAM 65536 SAVED-SUB-RAM 65536 COMPARE 0 S" rejected calls preserve whole SUB RAM" CHECK
 100 AT-CYCLE SUB-CPU CPU-SELECT 123456 CYCLES ! CPU-FLUSH $44 MAIN-PORT-IN DROP
 OPN-A OPN>NOW + @ 100 S" idle direct MAIN access selects MAIN clock" CHECK
 ['] PINS IS MAIN-OPN-PINS-OUT $80 7 WRITE-REG 3 $F WRITE-REG SNAPSHOT
 IO-RESET OPN-A MAIN-OPN-ATTACH UNCHANGED
 OUTPUT-COUNT @ 1 S" reattach does not emit pin changes" CHECK
 PIN6 @ 1 S" reattach retains external pin6 observation" CHECK
 PIN7 @ 1 S" reattach retains external pin7 observation" CHECK
 OPN-B /OPN SAVED-OTHER-OPN /OPN COMPARE 0 S" other OPN stays independent of MAIN glue" CHECK
 FM-B /FM SAVED-OTHER-FM /FM COMPARE 0 S" other FM stays independent of MAIN glue" CHECK
 $44 SUB-PORT-IN $FF S" SUB status unmapped" CHECK $45 SUB-PORT-IN $FF S" SUB data unmapped" CHECK
 MAIN-RAM MAIN-CPU CPU-INIT MAIN-IO-ATTACH
 FM-A FM-RESET FM-A OPN-A OPN-INIT OPN-A MAIN-OPN-ATTACH
 0 AT-CYCLE $44 MAIN-PORT-IN 0 S" machine reset explicitly rebuilds chip time" CHECK ;
TEST-DEFAULT TEST-GPIO TEST-CPU TEST-CPU-GPIO TEST-ERRORS TEST-SUB-RESET TEST-END BYE
