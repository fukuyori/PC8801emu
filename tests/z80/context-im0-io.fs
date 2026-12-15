INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL

: FRESH ( -- )
 MAIN-RAM 65536 ERASE MAIN-RAM MAIN-CPU CPU-INIT
 $8000 R.PC ! $9000 R.SP ! $BEEF R.WZ !
 0 R.IM ! 0 BUS-BYTE ! 1 IFF1 ! 1 IFF2 ! 0 100 INT-SET ;
: TEST-NOP ( -- )
 FRESH $A5 R.F ! $FF R-REG! 1 RUN
 CYCLES @ 6 S" IM0 NOP takes 6 T" CHECK
 R.PC @ $8000 S" NOP keeps PC" CHECK R.SP @ $9000 S" NOP keeps SP" CHECK
 R.WZ @ $BEEF S" NOP keeps WZ" CHECK R.F @ $A5 S" NOP keeps flags" CHECK
 R-REG $80 S" NOP refresh increments with bit7 kept" CHECK
 IFF1 @ 0 S" NOP clears IFF1" CHECK IFF2 @ 0 S" NOP clears IFF2" CHECK
 MAIN-RAM $8FFE + C@ 0 S" NOP does not push" CHECK
 FRESH 1 HALTED ! $8001 R.PC ! 1 RUN
 HALTED @ 0 S" NOP wakes HALT" CHECK R.PC @ $8001 S" HALT next PC kept" CHECK
 FRESH 4 R.F ! R.R @ P-AT ! 1 RUN R.F @ 4 AND 0 S" NOP ACK keeps LD A,I PV quirk" CHECK ;
: TEST-RSTS ( -- )
 8 0 DO
  FRESH $C7 I 8 * + BUS-BYTE ! 1 RUN
  CYCLES @ 13 S" IM0 RST takes 13 T" CHECK
  R.PC @ I 8 * S" IM0 RST vector" CHECK R.SP @ $8FFE S" RST pushes PC" CHECK
  MAIN-RAM $8FFE + C@ 0 S" RST return low" CHECK
  MAIN-RAM $8FFF + C@ $80 S" RST return high" CHECK
 LOOP ;

VARIABLE MAIN-OUT VARIABLE SUB-OUT
: MAIN-IN ( port -- byte ) DROP $11 ;
: SUB-IN ( port -- byte ) DROP $22 ;
: MAIN-OUTPUT ( byte port -- ) DROP MAIN-OUT ! ;
: SUB-OUTPUT ( byte port -- ) DROP SUB-OUT ! ;
: MAIN-WAIT ( address -- ) DROP 2 CYCLES +! ;
: SUB-WAIT ( address -- ) DROP 3 CYCLES +! ;
: STEP-CPU ( context -- ) CPU-SELECT CYCLES @ 1+ RUN ;
: PROGRAM ( ram -- )
 DUP 65536 ERASE DUP $8000 + >R
 $DB R@ C! $7F R@ 1+ C! $D3 R@ 2 + C! $7F R> 3 + C! DROP ;
: TEST-PORTS ( -- )
 MAIN-RAM PROGRAM SUB-RAM PROGRAM
 MAIN-RAM MAIN-CPU CPU-INIT $8000 R.PC !
 ['] MAIN-IN PORT-IN-XT ! ['] MAIN-OUTPUT PORT-OUT-XT !
 ['] MAIN-WAIT CONTEND-XT ! CONTEND-PAGES 256 1 FILL
 SUB-RAM SUB-CPU CPU-INIT $8000 R.PC !
 ['] SUB-IN PORT-IN-XT ! ['] SUB-OUTPUT PORT-OUT-XT !
 ['] SUB-WAIT CONTEND-XT ! CONTEND-PAGES 256 1 FILL
 MAIN-CPU STEP-CPU SUB-CPU STEP-CPU
 MAIN-CPU STEP-CPU SUB-CPU STEP-CPU
 MAIN-OUT @ $11 S" main port callback" CHECK SUB-OUT @ $22 S" sub port callback" CHECK
 MAIN-CPU CPU-SELECT R.A @ $11 S" main input" CHECK CYCLES @ 30 S" main wait states" CHECK
 SUB-CPU CPU-SELECT R.A @ $22 S" sub input" CHECK CYCLES @ 34 S" sub wait states" CHECK
 SUB-RAM SUB-CPU CPU-INIT CYCLES @ 0 S" sub reset cycles" CHECK
 PORT-IN-XT @ ['] NO-PORT-IN S" sub reset port callback" CHECK
 MAIN-CPU CPU-SELECT CYCLES @ 30 S" main cycles survive sub reset" CHECK
 PORT-IN-XT @ ['] MAIN-IN S" main callback survives sub reset" CHECK ;

TEST-NOP TEST-RSTS TEST-PORTS TEST-END BYE
