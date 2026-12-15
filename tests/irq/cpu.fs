INCLUDE ./../../src/irq-cpu.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-IRQ ALSO PC88-IRQ-CPU ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE SUB-SNAPSHOT /CPU ALLOT CREATE SUB-MEMORY-SNAPSHOT 65536 ALLOT
CREATE IRQ-SNAPSHOT /IRQ ALLOT
VARIABLE BAD-IRQ-XT
: PREPARE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 $6A FILL
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH MAIN-IRQ-INIT
 MAIN-CPU CPU-SELECT $8000 R.PC ! $E000 R.SP ! $90 R.I ! 2 R.IM !
 $FB MAIN-RAM $8000 + C! $76 MAIN-RAM $8001 + C! $76 MAIN-RAM $8002 + C!
 CPU-FLUSH ;
: STEP ( -- ) MAIN-CPU CPU-SELECT CYCLES @ 1+ MAIN-CPU CPU-RUN ;
: VECTOR! { source address -- }
 address 255 AND MAIN-RAM $9000 + source 2* + C!
 address 8 RSHIFT MAIN-RAM $9001 + source 2* + C! ;
: PORT-SETUP ( -- ) 3 $E4 MAIN-PORT-OUT 7 $E6 MAIN-PORT-OUT ;
: HALT-MAIN ( -- ) STEP STEP HALTED @ 1 S" real EI then HALT" CHECK CYCLES @ 8 S" EI HALT timing" CHECK ;
: TEST-HALT ( -- )
 PREPARE PORT-SETUP IRQ-CLOCK $A000 VECTOR!
 HALT-MAIN IRQ-CLOCK MAIN-IRQ-EVENT
 INT-FROM @ 8 S" line begins at actual CPU boundary" CHECK
 STEP
 CYCLES @ 27 S" IM2 acknowledgement takes nineteen T states" CHECK
 R.PC @ $A000 S" dynamic vector selects clock ISR" CHECK
 R.SP @ $DFFE S" IM2 pushes return address" CHECK
 MAIN-RAM $DFFE + C@ 2 S" HALT return PC low" CHECK
 MAIN-RAM $DFFF + C@ $80 S" HALT return PC high" CHECK
 HALTED @ 0 S" interrupt leaves HALT" CHECK
 IFF1 @ 0 S" interrupt clears IFF1" CHECK
 BUS-BYTE @ 4 S" acknowledge supplies source vector" CHECK
 MAIN-IRQ IRQ-LINE? FALSE S" sole request clears at acknowledge" CHECK
 INT-FROM @ NEVER S" CPU line removed at acknowledge" CHECK ;
: TEST-MASKED ( -- )
 PREPARE 3 $E4 MAIN-PORT-OUT IRQ-VRTC $A100 VECTOR!
 HALT-MAIN IRQ-VRTC MAIN-IRQ-EVENT STEP
 CYCLES @ 12 S" masked event leaves CPU halted with progress" CHECK
 HALTED @ 1 S" masked event does not release HALT" CHECK
 MAIN-IRQ IRQ>PENDING + @ 2 S" masked VRTC pending" CHECK
 2 $E6 MAIN-PORT-OUT STEP
 R.PC @ $A100 S" unmask routes preserved event to IM2" CHECK
 CYCLES @ 31 S" unmask acknowledge after prior halt progress" CHECK
 MAIN-IRQ IRQ>PENDING + @ 0 S" unmask consumes pending edge" CHECK ;
: TEST-EI-DELAY ( -- )
 PREPARE PORT-SETUP IRQ-CLOCK $A000 VECTOR! IRQ-CLOCK MAIN-IRQ-EVENT
 STEP R.PC @ $8001 S" EI executes while IRQ held" CHECK
 STEP R.PC @ $8002 S" one full HALT instruction after EI before IRQ" CHECK
 HALTED @ 1 S" EI delay permits HALT" CHECK
 STEP R.PC @ $A000 S" accepted after EI delay" CHECK ;
: TEST-CLEAR-BEFORE-ACCEPT ( -- )
 PREPARE 8 $E4 MAIN-PORT-OUT IRQ-OPN $A000 VECTOR! HALT-MAIN
 TRUE IRQ-OPN MAIN-IRQ-RAW! FALSE IRQ-OPN MAIN-IRQ-RAW! STEP
 HALTED @ 1 S" cleared raw request does not release HALT" CHECK
 INT-FROM @ NEVER S" raw deassert clears CPU line start" CHECK
 INT-UNTIL @ NEVER S" raw deassert clears CPU line end" CHECK
 R.SP @ $E000 S" raw deassert before acceptance leaves stack unchanged" CHECK ;
CREATE FIRST-ISR
 $3E C, $11 C, $32 C, 0 C, $40 C, $3E C, 3 C, $D3 C, $E4 C, $FB C, $ED C, $4D C,
CREATE SECOND-ISR
 $3E C, $22 C, $32 C, 1 C, $40 C, $FB C, $ED C, $4D C,
ALIGN
: TEST-COMPETITION ( -- )
 PREPARE IRQ-RXRDY $A100 VECTOR! IRQ-CLOCK $A200 VECTOR!
 FIRST-ISR MAIN-RAM $A100 + 12 MOVE SECOND-ISR MAIN-RAM $A200 + 8 MOVE
 0 $E4 MAIN-PORT-OUT 7 $E6 MAIN-PORT-OUT
 IRQ-CLOCK MAIN-IRQ-EVENT IRQ-RXRDY MAIN-IRQ-EVENT
 HALT-MAIN MAIN-IRQ IRQ-LINE? FALSE S" threshold suppresses both requests" CHECK
 3 $E4 MAIN-PORT-OUT STEP
 R.PC @ $A100 S" competing requests select RXRDY first" CHECK
 MAIN-IRQ IRQ>REQUESTS + @ 4 S" lower priority clock remains requested" CHECK
 MAIN-IRQ IRQ>LATCH + @ IRQ-RXRDY S" held selection remains until ISR E4" CHECK
 MAIN-IRQ IRQ-LINE? TRUE S" lower pending request keeps line held" CHECK
 STEP STEP STEP STEP
 MAIN-IRQ IRQ>LATCH + @ IRQ-CLOCK S" real OUT E4 in ISR rearms clock" CHECK
 20 0 DO STEP LOOP
 MAIN-RAM $4000 + C@ $11 S" first real ISR executed" CHECK
 MAIN-RAM $4001 + C@ $22 S" second real ISR executed" CHECK
 HALTED @ 1 S" returns from both ISR and reaches next HALT" CHECK
 R.PC @ $8003 S" final HALT PC" CHECK
 R.SP @ $E000 S" both RETI restore stack" CHECK
 MAIN-IRQ IRQ-LINE? FALSE S" both requests consumed" CHECK ;
: SUB-ACK ( -- byte ) $CF ;
: TEST-ISOLATION ( -- )
 PREPARE SUB-CPU CPU-SELECT ['] SUB-ACK INT-ACK-XT ! 81 CYCLES ! CPU-FLUSH
 SUB-CPU SUB-SNAPSHOT /CPU MOVE SUB-RAM SUB-MEMORY-SNAPSHOT 65536 MOVE
 MAIN-IRQ-ATTACH PORT-SETUP IRQ-CLOCK MAIN-IRQ-EVENT
 SUB-CPU /CPU SUB-SNAPSHOT /CPU COMPARE 0 S" main attach and assertion preserve full sub CPU" CHECK
 SUB-RAM 65536 SUB-MEMORY-SNAPSHOT 65536 COMPARE 0 S" main IRQ preserves full sub RAM" CHECK
 SUB-CPU CPU-SELECT INT-ACK-XT @ ['] SUB-ACK S" independent sub response hook" CHECK
 $E6 SUB-PORT-IN $FF S" main IRQ ports not registered on sub CPU" CHECK
 IRQ-CLOCK $A000 VECTOR! $3C MAIN-RAM $A000 + C! $76 MAIN-RAM $A001 + C!
 5 0 DO STEP LOOP R.PC @ $A002 S" main acknowledges and executes real ISR" CHECK
 SUB-CPU /CPU SUB-SNAPSHOT /CPU COMPARE 0 S" full sub context unchanged after main ACK and ISR" CHECK
 SUB-RAM 65536 SUB-MEMORY-SNAPSHOT 65536 COMPARE 0 S" full sub RAM unchanged after main ACK and ISR" CHECK
 MAIN-RAM MAIN-CPU CPU-INIT INT-ACK-XT @ 0 S" CPU reinit removes IRQ hook" CHECK
 MAIN-IRQ-ATTACH INT-ACK-XT @ ['] MAIN-IRQ-ACK S" explicit reattachment restores hook" CHECK ;
: BAD-EVENT ( -- ) IRQ-CLOCK MAIN-IRQ-EVENT ;
: BAD-RAW ( -- ) TRUE IRQ-OPN MAIN-IRQ-RAW! ;
: BAD-LEVEL ( -- ) 3 $E4 MAIN-IRQ-LEVEL-OUT ;
: BAD-MASK ( -- ) 7 $E6 MAIN-IRQ-MASK-OUT ;
: BAD-INIT ( -- ) MAIN-IRQ-INIT ;
: BAD-ACK ( -- ) MAIN-IRQ-ACK DROP ;
CREATE BAD-IRQ-OPERATIONS
 ' BAD-EVENT , ' BAD-RAW , ' BAD-LEVEL , ' BAD-MASK , ' BAD-INIT , ' BAD-ACK ,
 ' MAIN-IRQ-ATTACH , ' MAIN-IRQ-SYNC ,
: SUB-BAD-PORT ( port -- value ) DROP BAD-IRQ-XT @ EXECUTE 0 ;
: RUN-BAD-SUB ( -- ) 1 SUB-CPU CPU-RUN ;
: TEST-CROSS-RUN ( -- )
 8 0 DO
 PREPARE PORT-SETUP MAIN-IRQ IRQ-SNAPSHOT /IRQ MOVE
 I CELLS BAD-IRQ-OPERATIONS + @ BAD-IRQ-XT !
 SUB-CPU CPU-SELECT 0 R.PC ! $DB SUB-RAM C! 0 SUB-RAM 1+ C!
 ['] SUB-BAD-PORT PORT-IN-XT ! CPU-FLUSH
 ['] RUN-BAD-SUB CATCH -8803 S" sub callback must queue main IRQ rather than cross CPU directly" CHECK
 MAIN-IRQ /IRQ IRQ-SNAPSHOT /IRQ COMPARE 0 S" rejected cross-CPU update preserves IRQ state" CHECK
 CPU-RUNNING @ 0 S" cross-CPU rejection clears execution guard" CHECK
 LOOP ;
TEST-HALT TEST-MASKED TEST-EI-DELAY TEST-CLEAR-BEFORE-ACCEPT TEST-COMPETITION TEST-ISOLATION TEST-CROSS-RUN TEST-END BYE
