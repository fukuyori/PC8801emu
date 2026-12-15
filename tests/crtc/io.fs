INCLUDE ./../../src/video-io.fs
INCLUDE ./../../src/system.fs
INCLUDE ./../support/assert.fs
ONLY FORTH
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-IO ALSO PC88-TIME
ALSO PC88-SYSTEM ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-VIDEO-IO ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CRT /CRTC ALLOT CREATE DMAC /DMA ALLOT CREATE CRT-B /CRTC ALLOT CREATE DMA-B /DMA ALLOT
CREATE COLD /DMA ALLOT COLD /DMA ERASE
CREATE OLD-CRT /CRTC ALLOT CREATE OLD-DMA /DMA ALLOT
CREATE OLD-SUB /CPU ALLOT CREATE OLD-SUB-RAM 65536 ALLOT
VARIABLE HOOK-COUNT VARIABLE HOOK-VALUE VARIABLE HOOK-PORT VARIABLE HOOK-TIME
VARIABLE OLD-LATCH VARIABLE OLD-COUNT
: OBSERVE { value port now -- }
 value HOOK-VALUE ! port HOOK-PORT ! now HOOK-TIME ! 1 HOOK-COUNT +! ;
: FRESH ( -- )
 ROM-RESET ROM-COUNT 0 DO TRUE I ROM-READY-ADDR ! LOOP ROM-MODE-V2 ROM-MODE!
 MAIN-MEMORY-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH SYSTEM-DEFAULTS SYSTEM-ATTACH
 CRT CRTC-INIT DMAC DMA-INIT CRT-B CRTC-INIT DMA-B DMA-INIT
 MAIN-VIDEO-PORTS-RESET CRT DMAC MAIN-VIDEO-ATTACH
 0 HOOK-COUNT ! ['] OBSERVE IS MAIN-VIDEO-WRITE-HOOK ;
: V-OUT ( value port -- ) MAIN-PORT-OUT ;
: V-IN ( port -- value ) MAIN-PORT-IN ;
: TEST-PORT30 ( -- )
 FRESH MAIN-VIDEO-COLUMNS@ 40 S" software default forty columns" CHECK
 MAIN-VIDEO-MONO? FALSE S" software default color selection" CHECK
 $30 V-IN SYSTEM-DSW1@ S" attach preserves SYSTEM IN30" CHECK
 $31 V-IN SYSTEM-DSW2@ S" attach preserves SYSTEM IN31" CHECK
 256 0 DO I $30 V-OUT
  MAIN-PORT30-LATCH @ I S" entire OUT30 byte retained" CHECK
  MAIN-VIDEO-COLUMNS@ I 1 AND IF 80 ELSE 40 THEN S" width bit0" CHECK
  MAIN-VIDEO-MONO? I 2 AND 0<> S" inverted color bit1" CHECK
 LOOP
 $30 V-IN SYSTEM-DSW1@ S" output latch does not replace DIP input" CHECK
 $37 $31 V-OUT GFX-CONTROL @ $37 S" video attach preserves OUT31 memory control" CHECK
 MAIN-OUT-HANDLERS $31 CELLS + @ ['] OUT-GFX = TRUE S" OUT31 handler identity preserved" CHECK
 HOOK-COUNT @ 256 S" memory port does not invoke video observer" CHECK ;
: VIDEO-FORMAT ( -- )
 0 $51 V-OUT $CE $50 V-OUT 19 $50 V-OUT $69 $50 V-OUT $58 $50 V-OUT $41 $50 V-OUT ;
: TEST-CRTC ( -- )
 FRESH VIDEO-FORMAT
 CRT CRTC-COLUMNS 80 S" OUT50 programs CRTC columns" CHECK
 CRT CRTC-ROWS 20 S" OUT50 programs rows" CHECK
 CRT CRTC-SCANLINES 10 S" OUT50 programs scanlines" CHECK
 CRT CRTC-CURSOR-MODE 3 S" CRTC cursor mode retained" CHECK
 $21 $51 V-OUT CRT CRTC>REVERSE + @ TRUE S" OUT51 start reverse flag" CHECK
 $0F CRT CRTC-STATUS-SET $AB51 V-IN $9F S" aliased IN51 returns status before clear" CHECK
 CRT CRTC-STATUS-PEEK $90 S" status input clears only lower four" CHECK
 $50 V-IN 0 S" lightpen data remains unimplemented zero" CHECK
 CRT CRTC-STATUS-PEEK $90 S" IN50 does not clear status" CHECK
 $81 $51 V-OUT 79 $50 V-OUT 24 $50 V-OUT
 CRT CRTC>CURSOR-ON + @ TRUE S" cursor enabled through main ports" CHECK
 CRT CRTC>CURSOR-X + @ 79 S" cursor x parameter" CHECK
 CRT CRTC>CURSOR-Y + @ 24 S" cursor y parameter" CHECK
 0 $51 V-OUT CRT CRTC-STATUS-PEEK CRTC-VE AND 0 S" reset command stops display" CHECK
 CRT CRTC>EXPECTED + @ 5 S" reset command restarts parameter parser" CHECK ;
: TEST-DMA ( -- )
 FRESH 0 $68 V-OUT
 8 0 DO I $10 + I $60 + V-OUT I $80 + I $60 + V-OUT LOOP
 8 0 DO
  I DMAC DMA-REGISTER @ I $80 + 8 LSHIFT I $10 + OR S" all eight DMA registers low high bytes" CHECK
  I $60 + V-IN I $10 + S" DMA register low byte through V-IN" CHECK
  I $60 + V-IN I $80 + S" DMA register high byte through V-IN" CHECK
 LOOP
 DMAC DMA>FLIP + @ 0 S" register reads share flipflop" CHECK
 0 $68 V-OUT $34 $60 V-OUT $12 $61 V-OUT
 0 DMAC DMA-ADDRESS@ $8034 S" shared phase writes low address" CHECK
 0 DMAC DMA-COUNT-WORD@ $1211 S" next port write is high byte of different register" CHECK
 $62 V-IN $12 S" shared phase read low different channel" CHECK
 $60 V-IN $80 S" next read high original channel" CHECK
 DMAC DMA>FLIP + @ 0 S" crossport reads complete shared phase pair" CHECK
 $1F DMAC DMA>STATUS + ! 1 DMAC DMA>FLIP + !
 $68 V-IN $1F S" mode port reads DMA status" CHECK
 DMAC DMA-STATUS-PEEK $10 S" status read clears TC while preserving UPDATE" CHECK
 DMAC DMA>FLIP + @ 1 S" status read leaves byte phase" CHECK
 $04 $68 V-OUT DMAC DMA>FLIP + @ 0 S" mode write resets byte phase" CHECK
 DMAC DMA-STATUS-PEEK 0 S" disabling autoload clears UPDATE" CHECK ;
: RUN-OUT { value port -- }
 MAIN-CPU CPU-SELECT $9000 R.PC ! value R.A ! CPU-FLUSH
 $D3 MAIN-RAM $9000 + C! port MAIN-RAM $9001 + C!
 CYCLES @ 1+ MAIN-CPU CPU-RUN ;
: RUN-IN { port -- }
 MAIN-CPU CPU-SELECT $9000 R.PC ! $AB R.A ! CPU-FLUSH
 $DB MAIN-RAM $9000 + C! port MAIN-RAM $9001 + C!
 CYCLES @ 1+ MAIN-CPU CPU-RUN ;
: TEST-CPU ( -- )
 FRESH TRUE IO-TRACE! MAIN-CPU CPU-SELECT 777 IO-CYCLE ! CPU-FLUSH
 $81 $51 RUN-OUT
 HOOK-TIME @ 7 MAIN-HZ T>NS S" V-OUT hook uses I/O marker not instruction endpoint" CHECK
 HOOK-PORT @ $51 S" output observer receives low port" CHECK
 0 IO-TRACE@ TRACE-PORT + @ $8151 S" real V-OUT high byte preserved in dispatcher trace" CHECK
 CYCLES @ 11 S" V-OUT completes eleven T" CHECK IO-CYCLE @ 777 S" port marker does not reuse IO-CYCLE" CHECK
 79 $50 RUN-OUT 24 $50 RUN-OUT
 CRT CRTC>CURSOR-X + @ 79 S" real OUT50 first parameter" CHECK
 CRT CRTC>CURSOR-Y + @ 24 S" real OUT50 second parameter" CHECK
 CRTC-U CRT CRTC-STATUS-SET $51 RUN-IN
 R.A @ CRTC-U S" real IN51 returns status" CHECK
 CRT CRTC-STATUS-PEEK CRTC-U AND 0 S" real IN51 destructive status read" CHECK
 3 IO-TRACE@ TRACE-CYCLES + @ 40 S" fourth port instruction marker" CHECK
 $68 $68 RUN-OUT $68 RUN-IN
 R.A @ 0 S" real DMA status V-IN" CHECK
 $80 $60 RUN-OUT $12 $60 RUN-OUT
 0 DMAC DMA-ADDRESS@ $1280 S" real DMA V-OUT pair" CHECK
 $60 RUN-IN R.A @ $80 S" real DMA V-IN low" CHECK
 $60 RUN-IN R.A @ $12 S" real DMA V-IN high" CHECK
 1 $30 RUN-OUT MAIN-VIDEO-COLUMNS@ 80 S" real OUT30 changes width" CHECK
 $30 RUN-IN R.A @ SYSTEM-DSW1@ S" real IN30 still SYSTEM DIP" CHECK ;
: TEST-CPU-ALL-PORTS ( -- )
 FRESH 0 $68 RUN-OUT
 8 0 DO I $30 + I $60 + RUN-OUT I $90 + I $60 + RUN-OUT LOOP
 8 0 DO
  I $60 + RUN-IN R.A @ I $30 + S" every DMA port real V-IN low" CHECK
  I $60 + RUN-IN R.A @ I $90 + S" every DMA port real V-IN high" CHECK
 LOOP
 $50 RUN-IN R.A @ 0 S" real IN50 reaches CRTC data" CHECK
 $31 RUN-IN R.A @ SYSTEM-DSW2@ S" real IN31 remains SYSTEM" CHECK
 $37 $31 RUN-OUT GFX-CONTROL @ $37 S" real OUT31 remains memory control" CHECK
 HOOK-PORT @ $67 S" final DMA write observer decodes correct port" CHECK
 HOOK-TIME @ 183 MAIN-HZ T>NS S" seventeenth real V-OUT observer uses its marker183" CHECK ;
: REMEMBER ( -- )
 CRT OLD-CRT /CRTC MOVE DMAC OLD-DMA /DMA MOVE
 MAIN-PORT30-LATCH @ OLD-LATCH ! HOOK-COUNT @ OLD-COUNT ! ;
: UNCHANGED ( -- )
 CRT /CRTC OLD-CRT /CRTC COMPARE 0 S" rejected operation preserves CRTC" CHECK
 DMAC /DMA OLD-DMA /DMA COMPARE 0 S" rejected operation preserves DMA" CHECK
 MAIN-PORT30-LATCH @ OLD-LATCH @ S" rejected operation preserves OUT30" CHECK
 HOOK-COUNT @ OLD-COUNT @ S" rejected operation does not call hook" CHECK ;
: BAD-ATTACH ( -- ) CRT-B COLD MAIN-VIDEO-ATTACH ;
: NULL-ATTACH ( -- ) 0 DMAC MAIN-VIDEO-ATTACH ;
: COMMAND ( -- ) 0 $51 V-OUT ;
: DATA ( -- ) $CE $50 V-OUT ;
: LATCH ( -- ) 3 $30 V-OUT ;
: DMA-OUT ( -- ) $34 $60 V-OUT ;
: STATUS ( -- ) $51 V-IN DROP ;
: DMA-IN ( -- ) $60 V-IN DROP ;
: UNDER-SUB { xt | error -- error }
 SUB-CPU CPU-SELECT TRUE CPU-RUNNING ! xt CATCH TO error FALSE CPU-RUNNING ! error ;
-7777 CONSTANT HOOK-FAILURE
: FAIL-HOOK ( value port ns -- ) 2DROP DROP HOOK-FAILURE THROW ;
: TEST-ERRORS ( -- )
 FRESH REMEMBER
 ['] NULL-ATTACH CATCH CRTC-STATE-ERROR S" null first binding rejected" CHECK UNCHANGED
 ['] BAD-ATTACH CATCH DMA-STATE-ERROR S" cold second binding rejected atomically" CHECK UNCHANGED
 MAIN-VIDEO-CRTC-BORROWED @ CRT S" bad second binding keeps old CRTC association" CHECK
 MAIN-VIDEO-DMA-BORROWED @ DMAC S" bad second binding keeps old DMA association" CHECK
 MAIN-OUT-HANDLERS $51 CELLS + @ ['] MAIN-VIDEO-OUT51 S" bad binding keeps command table registration" CHECK
 MAIN-IN-HANDLERS $60 CELLS + @ ['] MAIN-VIDEO-DMA-IN S" bad binding keeps DMA table registration" CHECK
 MAIN-CPU CPU-SELECT -1 CYCLES ! CPU-FLUSH
 ['] COMMAND CATCH TIME-RANGE-ERROR S" invalid time rejected before CRTC command" CHECK UNCHANGED
 ['] STATUS CATCH TIME-RANGE-ERROR S" invalid time rejected before status clear" CHECK UNCHANGED
 ['] DMA-OUT CATCH TIME-RANGE-ERROR S" invalid time rejected before DMA phase change" CHECK UNCHANGED
 ['] DMA-IN CATCH TIME-RANGE-ERROR S" invalid time rejected before DMA read phase" CHECK UNCHANGED
 ['] LATCH CATCH TIME-RANGE-ERROR S" invalid time rejected before latch write" CHECK UNCHANGED
 TIME-MAX CYCLES ! CPU-FLUSH
 ['] COMMAND CATCH TIME-RANGE-ERROR S" ns conversion overflow rejected before write" CHECK UNCHANGED
 0 CYCLES ! CPU-FLUSH ['] FAIL-HOOK IS MAIN-VIDEO-WRITE-HOOK
 ['] LATCH CATCH HOOK-FAILURE S" observer exception propagates" CHECK
 MAIN-PORT30-LATCH @ 3 S" observer failure does not roll back completed write" CHECK ;
: TEST-SUB-RESET ( -- )
 FRESH VIDEO-FORMAT REMEMBER SUB-CPU CPU-SELECT CPU-FLUSH
 SUB-CPU OLD-SUB /CPU MOVE SUB-RAM OLD-SUB-RAM 65536 MOVE
 ['] COMMAND UNDER-SUB -8803 S" running SUB cannot command MAIN CRTC" CHECK UNCHANGED
 ['] DATA UNDER-SUB -8803 S" running SUB cannot send CRTC data" CHECK UNCHANGED
 ['] DMA-OUT UNDER-SUB -8803 S" running SUB cannot write MAIN DMA" CHECK UNCHANGED
 ['] DMA-IN UNDER-SUB -8803 S" running SUB cannot read MAIN DMA" CHECK UNCHANGED
 ['] STATUS UNDER-SUB -8803 S" running SUB cannot clear MAIN status" CHECK UNCHANGED
 ['] LATCH UNDER-SUB -8803 S" running SUB cannot write MAIN latch" CHECK UNCHANGED
 ['] MAIN-VIDEO-RESET UNDER-SUB -8803 S" running reset rejected" CHECK UNCHANGED
 ['] MAIN-VIDEO-PORTS-RESET UNDER-SUB -8803 S" running glue reset rejected" CHECK UNCHANGED
 ['] BAD-ATTACH UNDER-SUB -8803 S" running attach rejected before context checks" CHECK UNCHANGED
 CPU-FLUSH SUB-CPU /CPU OLD-SUB /CPU COMPARE 0 S" rejected accesses keep SUB context" CHECK
 SUB-RAM 65536 OLD-SUB-RAM 65536 COMPARE 0 S" rejected accesses keep SUB RAM" CHECK
 0 $51 SUB-PORT-OUT $AA $60 SUB-PORT-OUT
 $51 SUB-PORT-IN 255 S" ordinary SUB IN51 stays unmapped" CHECK
 $60 SUB-PORT-IN 255 S" ordinary SUB IN60 stays unmapped" CHECK UNCHANGED
 3 $30 V-OUT REMEMBER IO-RESET CRT DMAC MAIN-VIDEO-ATTACH UNCHANGED
 MAIN-VIDEO-COLUMNS@ 80 S" reattach preserves latch" CHECK
 MAIN-VIDEO-RESET CRT CRTC-STATUS-PEEK 0 S" explicit video reset clears CRTC" CHECK
 DMAC DMA-MODE@ 0 S" explicit video reset clears DMA" CHECK
 MAIN-PORT30-LATCH @ 0 S" explicit video reset clears latch" CHECK
 ['] MAIN-VIDEO-WRITE-HOOK DEFER@ ['] OBSERVE = TRUE S" explicit device reset preserves observer" CHECK
 VIDEO-FORMAT REMEMBER MAIN-VIDEO-PORTS-RESET
 CRT /CRTC OLD-CRT /CRTC COMPARE 0 S" glue reset preserves borrowed CRTC" CHECK
 DMAC /DMA OLD-DMA /DMA COMPARE 0 S" glue reset preserves borrowed DMA" CHECK
 ['] STATUS CATCH MAIN-VIDEO-STATE-ERROR S" unbound handler refuses access" CHECK
 CRT-B DMA-B MAIN-VIDEO-ATTACH
 CRTC-U CRT-B CRTC-STATUS-SET $51 V-IN CRTC-U S" rebind uses new borrowed CRTC" CHECK
 CRT CRTC-STATUS-PEEK OLD-CRT CRTC-STATUS-PEEK S" rebind keeps old device untouched" CHECK ;
TEST-PORT30 TEST-CRTC TEST-DMA TEST-CPU TEST-CPU-ALL-PORTS TEST-ERRORS TEST-SUB-RESET TEST-END BYE
