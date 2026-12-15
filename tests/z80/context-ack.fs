INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL
VARIABLE ACKS VARIABLE ACK-BYTE VARIABLE ACK-CYCLES VARIABLE ACK-REFRESH
VARIABLE ACK-IFF1 VARIABLE ACK-IFF2 VARIABLE ACK-HALTED
VARIABLE MAIN-ACKS VARIABLE SUB-ACKS
: RECORD-ACK ( -- )
 1 ACKS +! CYCLES @ ACK-CYCLES ! R.R @ ACK-REFRESH !
 IFF1 @ ACK-IFF1 ! IFF2 @ ACK-IFF2 ! HALTED @ ACK-HALTED ! ;
: ACKNOWLEDGE ( -- byte ) RECORD-ACK ACK-BYTE @ ;
: MAIN-ACK ( -- byte ) 1 MAIN-ACKS +! 0 ;
: SUB-ACK ( -- byte ) 1 SUB-ACKS +! $CF ;
: THROW-ACK ( -- byte ) RECORD-ACK -8901 THROW ;
: FRESH ( -- )
 MAIN-RAM 65536 ERASE MAIN-RAM MAIN-CPU CPU-INIT
 $8000 R.PC ! $9000 R.SP ! $BEEF R.WZ ! 10 R.R !
 1 IFF1 ! 1 IFF2 ! 0 100 INT-SET
 0 ACKS ! ['] ACKNOWLEDGE INT-ACK-XT ! ;
: RUN-MAIN ( -- ) 1 MAIN-CPU CPU-RUN ;
: CHECK-ACK ( -- )
 ACKS @ 1 S" one callback per accepted interrupt" CHECK
 ACK-CYCLES @ 0 S" callback before interrupt cycles" CHECK
 ACK-REFRESH @ 11 S" refresh updated before callback" CHECK
 ACK-IFF1 @ 0 S" IFF1 clear before callback" CHECK
 ACK-IFF2 @ 0 S" IFF2 clear before callback" CHECK ;
: TEST-MODES ( -- )
 FRESH $100 ACK-BYTE ! RUN-MAIN CHECK-ACK
 BUS-BYTE @ 0 S" callback byte normalized" CHECK
 CYCLES @ 6 S" callback IM0 NOP timing" CHECK
 R.PC @ $8000 S" callback NOP preserves PC" CHECK
 R.SP @ $9000 S" callback NOP preserves stack" CHECK
 R.WZ @ $BEEF S" callback NOP preserves WZ" CHECK
 FRESH $1CF ACK-BYTE ! RUN-MAIN CHECK-ACK
 BUS-BYTE @ $CF S" callback RST byte normalized" CHECK
 R.PC @ 8 S" callback chooses IM0 RST" CHECK
 CYCLES @ 13 S" callback IM0 RST timing" CHECK
 FRESH 1 R.IM ! $177 ACK-BYTE ! RUN-MAIN CHECK-ACK
 BUS-BYTE @ $77 S" IM1 still acknowledges bus byte" CHECK
 R.PC @ $38 S" IM1 retains fixed handler" CHECK
 CYCLES @ 13 S" callback IM1 timing" CHECK
 FRESH 2 R.IM ! $90 R.I ! $123 ACK-BYTE !
 $34 MAIN-RAM $9023 + C! $A0 MAIN-RAM $9024 + C!
 RUN-MAIN CHECK-ACK
 BUS-BYTE @ $23 S" IM2 callback byte" CHECK
 R.PC @ $A034 S" IM2 selects callback vector table entry" CHECK
 R.SP @ $8FFE S" IM2 pushes return address" CHECK
 CYCLES @ 19 S" callback IM2 timing" CHECK ;
: TEST-LEGACY ( -- )
 FRESH 0 INT-ACK-XT ! $CF BUS-BYTE ! RUN-MAIN
 ACKS @ 0 S" zero hook does not call" CHECK
 R.PC @ 8 S" fixed BUS-BYTE IM0 remains supported" CHECK
 CYCLES @ 13 S" legacy RST timing unchanged" CHECK
 FRESH 1 R.IM ! 0 INT-ACK-XT ! RUN-MAIN
 R.PC @ $38 S" zero hook IM1 legacy handler" CHECK
 FRESH ['] ACKNOWLEDGE INT-ACK-XT ! POWER-ON
 INT-ACK-XT @ 0 S" power-on clears callback" CHECK
 ['] ACKNOWLEDGE INT-ACK-XT ! MAIN-RAM MAIN-CPU CPU-INIT
 INT-ACK-XT @ 0 S" CPU init clears callback" CHECK ;
: TEST-EI-HALT ( -- )
 FRESH 1 R.IM ! $CF ACK-BYTE ! 0 IFF1 ! 0 IFF2 !
 $FB MAIN-RAM $8000 + C! $76 MAIN-RAM $8001 + C!
 4 MAIN-CPU CPU-RUN
 ACKS @ 0 S" EI itself does not acknowledge" CHECK
 5 MAIN-CPU CPU-RUN
 ACKS @ 0 S" one instruction after EI suppresses acknowledge" CHECK
 HALTED @ 0<> TRUE S" following HALT executed before interrupt" CHECK
 9 MAIN-CPU CPU-RUN
 ACKS @ 1 S" pending interrupt acknowledged after EI delay" CHECK
 ACK-HALTED @ 0<> TRUE S" callback runs before HALT released" CHECK
 HALTED @ 0 S" accepted interrupt wakes HALT" CHECK
 R.PC @ $38 S" HALT wake reaches IM1 handler" CHECK
 MAIN-RAM $8FFE + C@ 2 S" HALT wake pushes post-HALT PC" CHECK
 FRESH 0 IFF1 ! 0 IFF2 ! 1 MAIN-CPU CPU-RUN
 ACKS @ 0 S" disabled interrupt never calls callback" CHECK
 FRESH 0 NMI-SET 1 MAIN-CPU CPU-RUN
 ACKS @ 0 S" NMI does not call INT callback" CHECK
 R.PC @ $66 S" NMI retains independent handler" CHECK ;
: TEST-INSTANCES ( -- )
 0 MAIN-ACKS ! 0 SUB-ACKS !
 MAIN-RAM MAIN-CPU CPU-INIT
 ['] MAIN-ACK INT-ACK-XT ! 1 IFF1 ! 0 100 INT-SET
 SUB-RAM SUB-CPU CPU-INIT
 ['] SUB-ACK INT-ACK-XT ! 1 IFF1 ! 0 100 INT-SET
 1 MAIN-CPU CPU-RUN 1 SUB-CPU CPU-RUN
 MAIN-ACKS @ 1 S" main callback called once" CHECK
 SUB-ACKS @ 1 S" sub callback called once" CHECK
 MAIN-CPU CTX-ACK + @ ['] MAIN-ACK S" main callback saved in appended cell" CHECK
 SUB-CPU CTX-ACK + @ ['] SUB-ACK S" sub callback saved in appended cell" CHECK
 MAIN-CPU CPU-SELECT INT-ACK-XT @ ['] MAIN-ACK S" main callback restored" CHECK
 BUS-BYTE @ 0 S" main bus byte isolated" CHECK
 SUB-CPU CPU-SELECT INT-ACK-XT @ ['] SUB-ACK S" sub callback restored" CHECK
 BUS-BYTE @ $CF S" sub bus byte isolated" CHECK
 SUB-RAM SUB-CPU CPU-INIT INT-ACK-XT @ 0 S" sub reset removes only sub hook" CHECK
 MAIN-CPU CPU-SELECT INT-ACK-XT @ ['] MAIN-ACK S" main hook survives sub reset" CHECK ;
: TEST-THROW ( -- )
 FRESH ['] THROW-ACK INT-ACK-XT !
 ['] RUN-MAIN CATCH -8901 S" callback exception propagated" CHECK
 CPU-RUNNING @ 0 S" callback exception releases execution guard" CHECK
 CHECK-ACK
 MAIN-CPU CTX-ACK + @ ['] THROW-ACK S" throwing hook saved" CHECK
 SUB-RAM SUB-CPU CPU-INIT MAIN-CPU CPU-SELECT
 CYCLES @ 0 S" exception before interrupt timing saved" CHECK
 R.R @ 11 S" exception refresh state saved" CHECK
 IFF1 @ 0 S" exception IFF1 state saved" CHECK
 IFF2 @ 0 S" exception IFF2 state saved" CHECK
 R.PC @ $8000 S" exception precedes jump" CHECK
 R.SP @ $9000 S" exception precedes push" CHECK
 BUS-BYTE @ $FF S" throwing callback publishes no new byte" CHECK
 INT-ACK-XT @ ['] THROW-ACK S" throwing callback restored" CHECK ;
TEST-MODES TEST-LEGACY TEST-EI-HALT TEST-INSTANCES TEST-THROW
TEST-END BYE
