\ Local-only command0/FDC initialization diagnostic, independently authored Forth.
\ Protocol facts: fixed MAME PC80S31 flags and RPi_PC-80S31 0751dd0f.
\ No ROM bytes, disassembly, or source implementation is copied into fixtures.
INCLUDE ./../support/assert.fs
INCLUDE ./../../src/disk-ppi-main.fs
INCLUDE ./../../src/sub-memory.fs
INCLUDE ./../../src/fdc-seek.fs
INCLUDE ./../../src/fdc-sub.fs
INCLUDE ./../../src/fdc-board.fs
ALSO PC88-TEST DEFINITIONS
ALSO Z80 ALSO PC88-TIME
: SUB-CURRENT-NS CYCLES @ SUB-HZ T>NS ;
PREVIOUS PREVIOUS
ALSO PC88-ROMS
ALSO PC88-SUB-MEMORY
CREATE ORIGINAL SUB-ROM-BYTES ALLOT
: LOAD-TEST-ROM ( -- ) S" roms" ROM-SUB ROM-LOAD-ONE ROM-SUB ROM-BUFFER ORIGINAL SUB-ROM-BYTES MOVE ;
: ROM-UNCHANGED? ( -- flag ) ROM-SUB ROM-BUFFER SUB-ROM-BYTES ORIGINAL SUB-ROM-BYTES COMPARE 0= ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
ALSO PC88-TEST DEFINITIONS
ALSO PC88-FDC CREATE CORE /FDC ALLOT PREVIOUS
ALSO PC88-FDC-BOARD
: BOARD-INIT FDC-BOARD-INIT ;
: BOARD-BIND CORE FDC-BOARD-FDC! ;
: BOARD-ATTACH FDC-BOARD-ATTACH ;
: BOARD-MOTOR@ FDC-BOARD-MOTOR@ ;
: BOARD-TC-EVENT@ FDC-BOARD-TC-EVENT@ ;
PREVIOUS
PREVIOUS
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-PPI ALSO PC88-IO ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-DISK-PPI-IO ALSO PC88-SUB-MEMORY ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SEEK ALSO PC88-FDC-SENSE ALSO PC88-FDC-SUB ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT CREATE LINK /DISK-PPI-LINK ALLOT
CREATE IRQ /FDC-IRQ ALLOT
CREATE SENSE /FDC-SENSE ALLOT
VARIABLE PPI-READS VARIABLE PPI-WRITES VARIABLE STEPS
VARIABLE HOST-STAGE VARIABLE HOST-DATA-WRITES VARIABLE SUB-DATA-READS
VARIABLE SUB-LAST-DATA VARIABLE HOST-DONE-T VARIABLE HOST-IDLE-SEEN
CREATE SUB-WRITE-SEQUENCE $91 , 11 , 10 , 13 , 12 ,
CREATE LAST-READ 8 CELLS ALLOT
: IO-LOG { value port direction side | reg -- }
 port 255 AND $FC - TO reg
 direction IO-OUT = IF TRUE ELSE
  LAST-READ side 4 * reg + CELLS + @ value <>
 THEN IF
  ." private-IO side " side . ." direction " direction . ." port " port 255 AND .
  ." value " value . ." PC " R.PC @ . ." T " CYCLES @ . CR
 THEN
 direction IO-IN = IF value LAST-READ side 4 * reg + CELLS + ! THEN ;
VARIABLE EMIT-POS
: EMIT8 ( byte -- ) MAIN-RAM EMIT-POS @ + C! 1 EMIT-POS +! ;
: EMIT-JR { opcode target -- } opcode EMIT8 target EMIT-POS @ 1+ - 255 AND EMIT8 ;
: HOST-PROGRAM { | idle rfd dac-high dac-low -- }
 0 EMIT-POS !
 $3E EMIT8 $91 EMIT8 $D3 EMIT8 $FF EMIT8
 EMIT-POS @ TO idle $DB EMIT8 $FE EMIT8 $E6 EMIT8 7 EMIT8 $20 idle EMIT-JR
 $3E EMIT8 15 EMIT8 $D3 EMIT8 $FF EMIT8
 EMIT-POS @ TO rfd $DB EMIT8 $FE EMIT8 $E6 EMIT8 2 EMIT8 $28 rfd EMIT-JR
 $3E EMIT8 14 EMIT8 $D3 EMIT8 $FF EMIT8
 $3E EMIT8 0 EMIT8 $D3 EMIT8 $FD EMIT8
 $3E EMIT8 9 EMIT8 $D3 EMIT8 $FF EMIT8
 EMIT-POS @ TO dac-high $DB EMIT8 $FE EMIT8 $E6 EMIT8 4 EMIT8 $28 dac-high EMIT-JR
 $3E EMIT8 8 EMIT8 $D3 EMIT8 $FF EMIT8
 EMIT-POS @ TO dac-low $DB EMIT8 $FE EMIT8 $E6 EMIT8 4 EMIT8 $20 dac-low EMIT-JR
 $76 EMIT8 ;
: PPI-IN { port | value -- byte }
 1 PPI-READS +! port SUB-DISK-PPI-IN TO value
 port 255 AND $FC = IF 1 SUB-DATA-READS +! value SUB-LAST-DATA ! THEN
 value port IO-IN 1 IO-LOG value ;
: PPI-OUT { value port -- }
 PPI-WRITES @ 5 < TRUE S" observed SUB initialization handshake has five control writes" CHECK
 PPI-WRITES @ 5 >= IF -7798 THROW THEN
 port 255 AND $FF S" SUB handshake uses control/BSR port" CHECK
 value SUB-WRITE-SEQUENCE PPI-WRITES @ CELLS + @ S" SUB mode RFD DAC sequence matches observed handshake" CHECK
 1 PPI-WRITES +! value port IO-OUT 1 IO-LOG value port SUB-DISK-PPI-OUT ;
: HOST-IN { port | value -- byte }
 port MAIN-DISK-PPI-IN TO value value port IO-IN 0 IO-LOG
 HOST-STAGE @ 0= value 7 AND 0= AND IF TRUE HOST-IDLE-SEEN ! THEN
 HOST-STAGE @ 1 = value 2 AND 0<> AND IF 2 HOST-STAGE ! THEN
 HOST-STAGE @ 5 = value 4 AND 0<> AND IF 6 HOST-STAGE ! THEN
 HOST-STAGE @ 7 = value 4 AND 0= AND IF 8 HOST-STAGE ! CYCLES @ HOST-DONE-T ! THEN value ;
: HOST-OUT { value port -- }
 port 255 AND $FD = IF
  HOST-STAGE @ 3 S" data follows RFD acknowledgment and ATN release" CHECK
  value 0 S" artificial host sends initialization command byte only" CHECK
  1 HOST-DATA-WRITES +! 4 HOST-STAGE !
 THEN
 port 255 AND $FF = IF
  value CASE
   15 OF HOST-STAGE @ 0 S" ATN starts after initial idle barrier" CHECK
    HOST-IDLE-SEEN @ TRUE S" initial tri FF was not mistaken for ready or accepted" CHECK 1 HOST-STAGE ! ENDOF
   14 OF HOST-STAGE @ 2 S" ATN released only after peer RFD" CHECK 3 HOST-STAGE ! ENDOF
   9 OF HOST-STAGE @ 4 S" DAV follows command byte" CHECK 5 HOST-STAGE ! ENDOF
   8 OF HOST-STAGE @ 6 S" DAV released only after peer DAC" CHECK 7 HOST-STAGE ! ENDOF
  ENDCASE
 THEN
 value port IO-OUT 0 IO-LOG value port MAIN-DISK-PPI-OUT ;
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE
 HOST-PROGRAM
 MAIN-RAM MAIN-CPU CPU-INIT SUB-MEMORY-INIT
 SUB-CPU CPU-SELECT ['] SUB-FIXED-ACK INT-ACK-XT ! CPU-FLUSH IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 BOARD-INIT CORE FDC-INIT CORE IRQ FDC-IRQ-INIT CORE FDC-SEEK-BIND IRQ SENSE FDC-SENSE-INIT
 SENSE FDC-SENSE-BIND BOARD-BIND
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH
 4 0 DO ['] PPI-IN $FC I + SUB-IN! ['] PPI-OUT $FC I + SUB-OUT! LOOP
 4 0 DO ['] HOST-IN $FC I + MAIN-IN! ['] HOST-OUT $FC I + MAIN-OUT! LOOP
 0 PPI-READS ! 0 PPI-WRITES ! 0 STEPS !
 0 HOST-STAGE ! 0 HOST-DATA-WRITES ! 0 SUB-DATA-READS ! -1 SUB-LAST-DATA ! -1 HOST-DONE-T ! 0 HOST-IDLE-SEEN !
 8 0 DO -1 LAST-READ I CELLS + ! LOOP TRUE IO-TRACE! ;
: PRIVATE-SAMPLE { step | previous -- }
 ACTIVE-CPU @ TO previous SUB-CPU CPU-SELECT
 ." private-sample step " step . ." pc " R.PC @ . ." t " CYCLES @ .
 ." A " R.A @ . ." F " R.F @ . ." BC " R.BC @ . ." DE " R.DE @ . ." HL " R.HL @ .
 ." IX " R.IX @ . ." IY " R.IY @ . ." SP " R.SP @ .
 ." IM " R.IM @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ .
 ." ppi-pins " 0 SUB-PPI PPI-INPUT@ . 1 SUB-PPI PPI-INPUT@ . 2 SUB-PPI PPI-INPUT@ .
 ." mailbox-C mask/value " 2 0 LINK DISK-PPI-MAILBOX@ . . CR
 previous CPU-SELECT ;
: PROBE ( -- )
 BEGIN STEPS @ 3000000 < WHILE
  SCHED-STEP 1 STEPS +!
  STEPS @ 10000 MOD 0= IF STEPS @ PRIVATE-SAMPLE THEN
 REPEAT ;
: COMPLETE-RECALIBRATE ( -- )
 0 0 0 CORE FDC-SEEK-GENERATION@ SUB-CURRENT-NS IRQ CORE FDC-SEEK-COMPLETE! ;
: COMPLETE-SEEK-TEN ( -- )
 10 0 0 CORE FDC-SEEK-GENERATION@ SUB-CURRENT-NS IRQ CORE FDC-SEEK-COMPLETE! ;
: COMPLETE-DRIVE1-RECALIBRATE ( -- )
 0 1 1 CORE FDC-SEEK-GENERATION@ SUB-CURRENT-NS IRQ CORE FDC-SEEK-COMPLETE! ;
: COMPLETE-DRIVE1-SEEK-TEN ( -- )
 10 1 1 CORE FDC-SEEK-GENERATION@ SUB-CURRENT-NS IRQ CORE FDC-SEEK-COMPLETE! ;
: IRQ-PROBE ( -- )
 100000 0 DO SCHED-STEP 1 STEPS +! LOOP ;
: PRINT-FDC-TRACE { | entry port -- }
 IO-TRACE-COUNT @ 0 DO
  I IO-TRACE@ TO entry
  entry TRACE-PORT + @ TO port port 255 AND DUP $FA = SWAP $FB = OR IF
   ." private-FDC PC " entry TRACE-PC + @ . ." T " entry TRACE-CYCLES + @ .
   ." port " port . ." dir " entry TRACE-DIRECTION + @ .
   ." value " entry TRACE-VALUE + @ . ." handled " entry TRACE-HANDLED + @ . CR
  THEN
 LOOP ;
: FDC-TRACE-MATCH? { ordinal wanted-port wanted-direction wanted-value | entry port -- flag }
 IO-TRACE-COUNT @ 0 DO
  I IO-TRACE@ TO entry entry TRACE-PORT + @ TO port
  port 255 AND DUP $FA = SWAP $FB = OR IF
   ordinal 0= IF
    port 255 AND wanted-port = entry TRACE-DIRECTION + @ wanted-direction = AND
    entry TRACE-VALUE + @ wanted-value = AND UNLOOP EXIT
   THEN ordinal 1- TO ordinal
  THEN
 LOOP FALSE ;
: FDC-TRACE-COUNT { | entry port count -- count }
 0 TO count
 IO-TRACE-COUNT @ 0 DO
  I IO-TRACE@ TO entry entry TRACE-PORT + @ TO port
  port 255 AND DUP $FA = SWAP $FB = OR IF 1 count + TO count THEN
 LOOP count ;
: REPORT ( error -- )
 ." diagnostic-error " . ." steps " STEPS @ . CR
 SUB-CPU CPU-SELECT
 ." SUB pc " R.PC @ . ." cycles " CYCLES @ . ." IM " R.IM @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
 ." interrupt range " INT-FROM @ . ." until " INT-UNTIL @ .
 ." PPI reads " PPI-READS @ . ." writes " PPI-WRITES @ . ." control " SUB-PPI PPI-CONTROL@ . CR
 ." MAIN PPI control " MAIN-PPI PPI-CONTROL@ . ." C latch " 2 MAIN-PPI PPI-OUTPUT@ .
 ." mailbox mask/value " 2 0 LINK DISK-PPI-MAILBOX@ . . CR
 ." F8 motor latch " BOARD-MOTOR@ . ." TC high " CORE FDC-TC-HIGH? . CR
 ." FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." MSR " CORE FDC-MSR@ . CR
 MAIN-CPU CPU-SELECT ." MAIN pc " R.PC @ . ." cycles " CYCLES @ . CR
 ." guards CPU " CPU-RUNNING @ . ." scheduler " SCHED-RUNNING @ . ." origin " LINK DPL>ORIGIN + @ . CR
 PRINT-FDC-TRACE ;
." command probe start" CR
LOAD-TEST-ROM
' MACHINE SCHED-RESET
SENSE SUB-FDC-ATTACH BOARD-ATTACH
' PROBE CATCH DUP REPORT 0 S" bounded run through the real FDC SUB adapter completes without an exception" CHECK
ROM-UNCHANGED? TRUE S" local ROM buffer remains byte-exact and unpatched" CHECK
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" first real FDC status read returns command-ready MSR 80" CHECK
1 $FB IO-OUT 3 FDC-TRACE-MATCH? TRUE S" ROM sends SPECIFY after the first status response" CHECK
2 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" SPECIFY parameter handshake receives execution-ready status" CHECK
3 $FB IO-OUT $DA FDC-TRACE-MATCH? TRUE S" ROM sends first SPECIFY parameter DA" CHECK
4 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" second SPECIFY parameter handshake is accepted" CHECK
5 $FB IO-OUT $19 FDC-TRACE-MATCH? TRUE S" ROM sends second SPECIFY parameter 19" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" command interface returns to ready after SPECIFY" CHECK
7 $FB IO-OUT 7 FDC-TRACE-MATCH? TRUE S" ROM issues RECALIBRATE" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" controller requests the RECALIBRATE unit parameter" CHECK
9 $FB IO-OUT 0 FDC-TRACE-MATCH? TRUE S" ROM selects drive 0 for RECALIBRATE" CHECK
FDC-TRACE-COUNT 10 S" exactly ten FDC status/data port accesses occur in the bounded run" CHECK
BOARD-MOTOR@ 3 S" ROM motor writes latch both drive motors before FDC status" CHECK
CORE FDC-TC-HIGH? FALSE S" FDC TC remains low during initialization commands" CHECK
BOARD-TC-EVENT@ 0 S" initialization commands do not leave a TC pulse scheduled" CHECK
HOST-STAGE @ 8 S" host observed DAC release, completing transfer handshake" CHECK
HOST-DATA-WRITES @ 1 S" exactly one command byte sent before FDC boundary" CHECK
SUB-DATA-READS @ 1 S" real ROM consumed exactly one PA byte before FDC boundary" CHECK
SUB-LAST-DATA @ 0 S" real ROM consumed command0" CHECK
HOST-DONE-T @ 0> TRUE S" host ending handshake timestamp captured" CHECK
HOST-DONE-T @ 0> TRUE S" host handshake completes before FDC status access" CHECK
MAIN-CPU CPU-SELECT HALTED @ 1 S" artificial MAIN sender completed and HALTed" CHECK
SUB-CPU CPU-SELECT R.IM @ 0 S" observed SUB remains in IM0" CHECK
IFF1 @ 1 S" SUB enables maskable interrupts after FDC setup" CHECK IFF2 @ 1 S" SUB preserves IFF2 after FDC setup" CHECK
STEPS @ 3000000 S" bounded run reaches its reproducible three-million-step limit" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB reaches the observed initialization HALT loop" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" FDC is back in command phase after the ROM setup sequence" CHECK
CORE FDC-COMMAND-ID@ FDC-CMD-INVALID S" no FDC command remains active after setup" CHECK
CORE FDC>DRIVE-BUSY + @ 1 S" drive 0 remains busy until asynchronous RECALIBRATE completion" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" no completion IRQ is pending before seek completion" CHECK
CORE FDC-MSR@ $81 S" FDC MSR reports command ready and drive 0 busy" CHECK
PPI-READS @ 7 S" bounded probe retains the observed SUB PPI read count" CHECK
PPI-WRITES @ 5 S" bounded probe retains the observed SUB PPI write count" CHECK
SUB-PPI PPI-CONTROL@ $91 S" SUB retains standard PPI mode 91 after initialization" CHECK
CPU-RUNNING @ 0 S" bounded run releases CPU guard" CHECK
SCHED-RUNNING @ 0 S" bounded run releases scheduler guard" CHECK
LINK DPL>ORIGIN + @ 0 S" bounded run releases source scope" CHECK
IO-TRACE-CLEAR
COMPLETE-RECALIBRATE
." synthetic recalibrate completion pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . ." SUB int-from " INT-FROM @ . ." int-until " INT-UNTIL @ . CR
' IRQ-PROBE CATCH DUP REPORT 0 S" SUB runs after a synthetic recalibrate completion" CHECK
." post-completion FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." busy " CORE FDC>DRIVE-BUSY + @ . ." IRQ pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . CR
." post-completion SUB pc " SUB-CPU CPU-SELECT R.PC @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
PRINT-FDC-TRACE
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" completed recalibrate raises a fresh SUB status read" CHECK
1 $FB IO-OUT 8 FDC-TRACE-MATCH? TRUE S" ROM issues SENSE INTERRUPT STATUS after the completion IRQ" CHECK
2 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" SIS enters its result phase" CHECK
3 $FB IO-IN $20 FDC-TRACE-MATCH? TRUE S" SIS returns the recalibrate completion ST0" CHECK
4 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" SIS keeps result phase for PCN" CHECK
5 $FB IO-IN 0 FDC-TRACE-MATCH? TRUE S" SIS returns recalibrated PCN zero" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" FDC returns to command-ready after SIS drain" CHECK
7 $FB IO-OUT $0F FDC-TRACE-MATCH? TRUE S" ROM starts SEEK after recalibrate status is consumed" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" SEEK requests its unit parameter" CHECK
9 $FB IO-OUT 0 FDC-TRACE-MATCH? TRUE S" ROM selects drive zero for SEEK" CHECK
10 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" SEEK requests its target cylinder" CHECK
11 $FB IO-OUT 10 FDC-TRACE-MATCH? TRUE S" ROM seeks to cylinder ten after recalibration" CHECK
FDC-TRACE-COUNT 12 S" trace contains the completion response and next SEEK sequence" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" next asynchronous SEEK returns FDC to command phase" CHECK
CORE FDC>DRIVE-BUSY + @ 1 S" next SEEK remains busy pending its own completion" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" SIS consumed the recalibrate IRQ reason" CHECK
IRQ FDC-IRQ-LEVEL@ FALSE S" completion IRQ line is deasserted after SIS" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB returns to observed HALT after issuing the next seek" CHECK
HALTED @ 1 S" SUB halts while the next seek is incomplete" CHECK
IFF1 @ 1 S" SUB reenables maskable interrupts before waiting for next seek" CHECK
IFF2 @ 1 S" SUB preserves IFF2 before waiting for next seek" CHECK
IO-TRACE-CLEAR
COMPLETE-SEEK-TEN
." synthetic seek-ten completion pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . ." SUB int-from " INT-FROM @ . CR
' IRQ-PROBE CATCH DUP REPORT 0 S" SUB runs after the synthetic cylinder-ten completion" CHECK
." after seek-ten completion FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." busy " CORE FDC>DRIVE-BUSY + @ . ." pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . CR
." after seek-ten completion SUB pc " SUB-CPU CPU-SELECT R.PC @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
PRINT-FDC-TRACE
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" completed cylinder-ten seek raises the next status read" CHECK
1 $FB IO-OUT 8 FDC-TRACE-MATCH? TRUE S" ROM issues SENSE INTERRUPT STATUS for cylinder-ten completion" CHECK
2 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" cylinder-ten SIS enters result phase" CHECK
3 $FB IO-IN $20 FDC-TRACE-MATCH? TRUE S" cylinder-ten SIS returns completion ST0" CHECK
4 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" cylinder-ten SIS keeps result phase for PCN" CHECK
5 $FB IO-IN 10 FDC-TRACE-MATCH? TRUE S" cylinder-ten SIS returns PCN ten" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" FDC returns to command-ready after cylinder-ten SIS" CHECK
7 $FB IO-OUT 7 FDC-TRACE-MATCH? TRUE S" ROM starts another RECALIBRATE after cylinder-ten completion" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" controller requests the second RECALIBRATE unit" CHECK
9 $FB IO-OUT 0 FDC-TRACE-MATCH? TRUE S" ROM again selects drive zero for RECALIBRATE" CHECK
FDC-TRACE-COUNT 10 S" second completion trace ends after the new RECALIBRATE starts" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" second RECALIBRATE awaits asynchronous completion" CHECK
CORE FDC>DRIVE-BUSY + @ 1 S" drive remains busy for the second RECALIBRATE" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" second completion SIS reason was consumed" CHECK
IRQ FDC-IRQ-LEVEL@ FALSE S" second completion IRQ line was deasserted" CHECK
CORE FDC-MSR@ $81 S" second RECALIBRATE leaves FDC command-ready with drive busy" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB returns to HALT after starting second RECALIBRATE" CHECK
HALTED @ 1 S" SUB waits halted during second RECALIBRATE" CHECK
IFF1 @ 1 S" SUB reenables interrupts while waiting for second RECALIBRATE" CHECK
IFF2 @ 1 S" SUB preserves IFF2 while waiting for second RECALIBRATE" CHECK
IO-TRACE-CLEAR
COMPLETE-RECALIBRATE
." synthetic second recalibrate completion pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . ." SUB int-from " INT-FROM @ . CR
' IRQ-PROBE CATCH DUP REPORT 0 S" SUB runs after the second synthetic recalibrate completion" CHECK
." after second recalibrate completion FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." busy " CORE FDC>DRIVE-BUSY + @ . ." pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . CR
." after second recalibrate completion SUB pc " SUB-CPU CPU-SELECT R.PC @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
PRINT-FDC-TRACE
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" second drive completion raises another status read" CHECK
1 $FB IO-OUT 8 FDC-TRACE-MATCH? TRUE S" ROM issues SIS for the second drive completion" CHECK
2 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" second drive SIS enters result phase" CHECK
3 $FB IO-IN $20 FDC-TRACE-MATCH? TRUE S" second drive SIS returns completion ST0" CHECK
4 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" second drive SIS keeps result phase for PCN" CHECK
5 $FB IO-IN 0 FDC-TRACE-MATCH? TRUE S" second drive recalibrate returns PCN zero" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" second drive SIS returns to command-ready" CHECK
7 $FB IO-OUT 7 FDC-TRACE-MATCH? TRUE S" ROM begins recalibration of drive one" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" controller requests drive-one recalibrate unit" CHECK
9 $FB IO-OUT 1 FDC-TRACE-MATCH? TRUE S" ROM selects drive one for recalibration" CHECK
FDC-TRACE-COUNT 10 S" trace reaches drive-one recalibrate after three completions" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" drive-one recalibrate awaits completion" CHECK
CORE FDC>DRIVE-BUSY + @ 2 S" only drive one remains busy" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" second-drive completion SIS reason is consumed" CHECK
IRQ FDC-IRQ-LEVEL@ FALSE S" second-drive completion IRQ line is deasserted" CHECK
CORE FDC-MSR@ $82 S" FDC MSR reports drive-one busy" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB returns to HALT during drive-one recalibration" CHECK
HALTED @ 1 S" SUB halts while drive-one recalibration is incomplete" CHECK
IFF1 @ 1 S" SUB reenables interrupts before drive-one completion" CHECK
IFF2 @ 1 S" SUB preserves IFF2 before drive-one completion" CHECK
IO-TRACE-CLEAR
COMPLETE-DRIVE1-RECALIBRATE
." synthetic drive-one recalibrate completion pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . ." SUB int-from " INT-FROM @ . CR
' IRQ-PROBE CATCH DUP REPORT 0 S" SUB runs after drive-one recalibrate completion" CHECK
." after drive-one completion FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." busy " CORE FDC>DRIVE-BUSY + @ . ." pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . CR
." after drive-one completion SUB pc " SUB-CPU CPU-SELECT R.PC @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
PRINT-FDC-TRACE
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" drive-one completion raises its status read" CHECK
1 $FB IO-OUT 8 FDC-TRACE-MATCH? TRUE S" ROM requests drive-one completion SIS" CHECK
2 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" drive-one SIS enters result phase" CHECK
3 $FB IO-IN $21 FDC-TRACE-MATCH? TRUE S" drive-one SIS returns ST0 with unit bit set" CHECK
4 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" drive-one SIS keeps result phase for PCN" CHECK
5 $FB IO-IN 0 FDC-TRACE-MATCH? TRUE S" drive-one SIS returns PCN zero" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" drive-one SIS returns to command-ready" CHECK
7 $FB IO-OUT $0F FDC-TRACE-MATCH? TRUE S" ROM begins SEEK on drive one" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" drive-one SEEK requests its unit parameter" CHECK
9 $FB IO-OUT 1 FDC-TRACE-MATCH? TRUE S" ROM selects drive one for SEEK" CHECK
10 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" drive-one SEEK requests cylinder target" CHECK
11 $FB IO-OUT 10 FDC-TRACE-MATCH? TRUE S" drive-one SEEK target is cylinder ten" CHECK
FDC-TRACE-COUNT 12 S" drive-one completion trace ends after its cylinder-ten SEEK" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" drive-one seek awaits asynchronous completion" CHECK
CORE FDC>DRIVE-BUSY + @ 2 S" drive one remains busy after its seek starts" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" drive-one completion SIS reason is consumed" CHECK
IRQ FDC-IRQ-LEVEL@ FALSE S" drive-one completion IRQ line is deasserted" CHECK
CORE FDC-MSR@ $82 S" FDC MSR reports drive-one seek busy" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB returns to HALT during drive-one seek" CHECK
HALTED @ 1 S" SUB waits halted while drive-one seek is incomplete" CHECK
IFF1 @ 1 S" SUB reenables interrupts before drive-one seek completion" CHECK
IFF2 @ 1 S" SUB preserves IFF2 before drive-one seek completion" CHECK
IO-TRACE-CLEAR
COMPLETE-DRIVE1-SEEK-TEN
." synthetic drive-one seek-ten completion pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . ." SUB int-from " INT-FROM @ . CR
' IRQ-PROBE CATCH DUP REPORT 0 S" SUB runs after drive-one cylinder-ten seek completion" CHECK
." after drive-one seek-ten completion FDC phase " CORE FDC-PHASE@ . ." command " CORE FDC-COMMAND-ID@ . ." busy " CORE FDC>DRIVE-BUSY + @ . ." pending " IRQ FDC-IRQ-PENDING@ . ." line " IRQ FDC-IRQ-LEVEL@ . CR
." after drive-one seek-ten completion SUB pc " SUB-CPU CPU-SELECT R.PC @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
PRINT-FDC-TRACE
0 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" drive-one seek completion raises its status read" CHECK
1 $FB IO-OUT 8 FDC-TRACE-MATCH? TRUE S" ROM issues SIS for drive-one seek completion" CHECK
2 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" drive-one seek SIS enters result phase" CHECK
3 $FB IO-IN $21 FDC-TRACE-MATCH? TRUE S" drive-one seek SIS returns unit-one ST0" CHECK
4 $FA IO-IN $D0 FDC-TRACE-MATCH? TRUE S" drive-one seek SIS keeps result phase for PCN" CHECK
5 $FB IO-IN 10 FDC-TRACE-MATCH? TRUE S" drive-one seek SIS returns PCN ten" CHECK
6 $FA IO-IN $80 FDC-TRACE-MATCH? TRUE S" drive-one seek SIS returns to command-ready" CHECK
7 $FB IO-OUT 7 FDC-TRACE-MATCH? TRUE S" ROM starts another drive-one RECALIBRATE" CHECK
8 $FA IO-IN $90 FDC-TRACE-MATCH? TRUE S" controller requests the drive-one recalibrate unit" CHECK
9 $FB IO-OUT 1 FDC-TRACE-MATCH? TRUE S" ROM selects drive one for the new RECALIBRATE" CHECK
FDC-TRACE-COUNT 10 S" drive-one seek completion trace ends at its new RECALIBRATE" CHECK
CORE FDC-PHASE@ FDC-PHASE-COMMAND S" repeated drive-one recalibrate awaits completion" CHECK
CORE FDC>DRIVE-BUSY + @ 2 S" drive one remains busy after repeated RECALIBRATE" CHECK
IRQ FDC-IRQ-PENDING@ 0 S" drive-one seek SIS reason is consumed" CHECK
IRQ FDC-IRQ-LEVEL@ FALSE S" drive-one seek completion IRQ line is deasserted" CHECK
CORE FDC-MSR@ $82 S" FDC MSR reports repeated drive-one recalibrate busy" CHECK
SUB-CPU CPU-SELECT R.PC @ 462 S" SUB returns to HALT after repeated RECALIBRATE" CHECK
HALTED @ 1 S" SUB waits halted during repeated drive-one RECALIBRATE" CHECK
IFF1 @ 1 S" SUB reenables interrupts before repeated drive-one completion" CHECK
IFF2 @ 1 S" SUB preserves IFF2 before repeated drive-one completion" CHECK
TEST-END BYE
