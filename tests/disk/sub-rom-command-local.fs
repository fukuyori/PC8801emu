\ Local-only command0 boundary diagnostic, independently authored Forth.
\ Protocol facts: fixed MAME PC80S31 flags and RPi_PC-80S31 0751dd0f.
\ No ROM bytes, disassembly, or source implementation is copied into fixtures.
INCLUDE ./../support/assert.fs
INCLUDE ./../../src/disk-ppi-main.fs
INCLUDE ./../../src/sub-memory.fs
INCLUDE ./../../src/fdc-board.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-PPI ALSO PC88-IO ALSO PC88-TIME ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-DISK-PPI-IO ALSO PC88-SUB-MEMORY ALSO PC88-FDC ALSO PC88-FDC-BOARD ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT CREATE LINK /DISK-PPI-LINK ALLOT
CREATE ORIGINAL SUB-ROM-BYTES ALLOT
CREATE CORE /FDC ALLOT
VARIABLE BOUNDARY-PORT VARIABLE BOUNDARY-DIRECTION VARIABLE BOUNDARY-VALUE
VARIABLE BOUNDARY-PC VARIABLE BOUNDARY-T VARIABLE BOUNDARY-COUNT
VARIABLE PPI-READS VARIABLE PPI-WRITES VARIABLE IRQ-ACKS VARIABLE STEPS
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
-7795 CONSTANT FDC-BOUNDARY
: RECORD-BOUNDARY { value port direction -- }
 port 65535 AND BOUNDARY-PORT ! value BOUNDARY-VALUE ! direction BOUNDARY-DIRECTION !
 R.PC @ BOUNDARY-PC ! CYCLES @ BOUNDARY-T ! 1 BOUNDARY-COUNT +! FDC-BOUNDARY THROW ;
: FDC-IN ( port -- byte ) 0 SWAP IO-IN RECORD-BOUNDARY ;
: FDC-OUT ( value port -- ) IO-OUT RECORD-BOUNDARY ;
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
: ACK ( -- byte ) 1 IRQ-ACKS +! SUB-FIXED-ACK ;
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE
 HOST-PROGRAM
 MAIN-RAM MAIN-CPU CPU-INIT SUB-MEMORY-INIT
 ['] ACK INT-ACK-XT ! CPU-FLUSH IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 FDC-BOARD-INIT CORE FDC-INIT CORE FDC-BOARD-FDC! FDC-BOARD-ATTACH
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH
 4 0 DO ['] PPI-IN $FC I + SUB-IN! ['] PPI-OUT $FC I + SUB-OUT! LOOP
 4 0 DO ['] HOST-IN $FC I + MAIN-IN! ['] HOST-OUT $FC I + MAIN-OUT! LOOP
 ['] FDC-IN $FA SUB-IN! ['] FDC-OUT $FA SUB-OUT!
 ['] FDC-IN $FB SUB-IN! ['] FDC-OUT $FB SUB-OUT!
 0 BOUNDARY-COUNT ! 0 PPI-READS ! 0 PPI-WRITES ! 0 IRQ-ACKS ! 0 STEPS !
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
: REPORT ( error -- )
 ." diagnostic-error " . ." steps " STEPS @ . ." boundary-count " BOUNDARY-COUNT @ . CR
 ." boundary port " BOUNDARY-PORT @ . ." direction " BOUNDARY-DIRECTION @ .
 ." write-value " BOUNDARY-VALUE @ . ." handler-pc " BOUNDARY-PC @ . ." tstates " BOUNDARY-T @ . CR
 SUB-CPU CPU-SELECT
 ." SUB pc " R.PC @ . ." cycles " CYCLES @ . ." IM " R.IM @ . ." IFF1 " IFF1 @ . ." IFF2 " IFF2 @ . ." halted " HALTED @ . CR
 ." IRQ-acks " IRQ-ACKS @ . ." from " INT-FROM @ . ." until " INT-UNTIL @ .
 ." PPI reads " PPI-READS @ . ." writes " PPI-WRITES @ . ." control " SUB-PPI PPI-CONTROL@ . CR
 ." MAIN PPI control " MAIN-PPI PPI-CONTROL@ . ." C latch " 2 MAIN-PPI PPI-OUTPUT@ .
 ." mailbox mask/value " 2 0 LINK DISK-PPI-MAILBOX@ . . CR
 ." F8 motor latch " FDC-BOARD-MOTOR@ . ." TC high " CORE FDC-TC-HIGH? . CR
 MAIN-CPU CPU-SELECT ." MAIN pc " R.PC @ . ." cycles " CYCLES @ . CR
 ." guards CPU " CPU-RUNNING @ . ." scheduler " SCHED-RUNNING @ . ." origin " LINK DPL>ORIGIN + @ . CR ;
." command probe start" CR
S" roms" ROM-SUB ROM-LOAD-ONE ROM-SUB ROM-BUFFER ORIGINAL SUB-ROM-BYTES MOVE
' MACHINE SCHED-RESET
' PROBE CATCH DUP REPORT FDC-BOUNDARY S" command0 proceeds to the first real FDC port boundary" CHECK
ROM-SUB ROM-BUFFER SUB-ROM-BYTES ORIGINAL SUB-ROM-BYTES COMPARE 0 S" local ROM buffer remains byte-exact and unpatched" CHECK
BOUNDARY-COUNT @ 1 S" exactly one first unimplemented FDC access was trapped" CHECK
BOUNDARY-PORT @ $03FA S" first FDC access is FA status IN at full port 03FA" CHECK
BOUNDARY-DIRECTION @ IO-IN S" first FDC boundary is a status read" CHECK
BOUNDARY-VALUE @ 0 S" trapped read did not synthesize a status value" CHECK
FDC-BOARD-MOTOR@ 3 S" ROM motor writes latch both drive motors before FDC status" CHECK
CORE FDC-TC-HIGH? FALSE S" FDC TC remains low at the first status read" CHECK
FDC-BOARD-TC-EVENT@ 0 S" no TC pulse event remains at the first status read" CHECK
HOST-STAGE @ 8 S" host observed DAC release, completing transfer handshake" CHECK
HOST-DATA-WRITES @ 1 S" exactly one command byte sent before FDC boundary" CHECK
SUB-DATA-READS @ 1 S" real ROM consumed exactly one PA byte before FDC boundary" CHECK
SUB-LAST-DATA @ 0 S" real ROM consumed command0" CHECK
HOST-DONE-T @ 0> TRUE S" host ending handshake timestamp captured" CHECK
HOST-DONE-T @ MAIN-HZ T>NS BOUNDARY-T @ SUB-HZ T>NS < TRUE S" host handshake completes before the first FDC access" CHECK
MAIN-CPU CPU-SELECT HALTED @ 1 S" artificial MAIN sender completed and HALTed" CHECK
SUB-CPU CPU-SELECT R.IM @ 0 S" observed pre-FDC IM0" CHECK
IFF1 @ 0 S" observed pre-FDC IFF1 disabled" CHECK IFF2 @ 0 S" observed pre-FDC IFF2 disabled" CHECK
IRQ-ACKS @ 0 S" no IRQ was fabricated to pass initialization" CHECK
STEPS @ 2750151 S" scheduler steps to the first FDC access are reproducible" CHECK
SUB-CPU CPU-SELECT R.PC @ 682 S" SUB PC at first FDC access is reproducible" CHECK
CYCLES @ 6817175 S" SUB cycle marker at first FDC access is reproducible" CHECK
PPI-READS @ 7 S" bounded probe retains the observed SUB PPI read count" CHECK
PPI-WRITES @ 5 S" bounded probe retains the observed SUB PPI write count" CHECK
SUB-PPI PPI-CONTROL@ $91 S" SUB retains standard PPI mode 91 before the first FDC access" CHECK
CPU-RUNNING @ 0 S" diagnostic boundary releases CPU guard" CHECK
SCHED-RUNNING @ 0 S" diagnostic boundary releases scheduler guard" CHECK
LINK DPL>ORIGIN + @ 0 S" diagnostic boundary releases source scope" CHECK
TEST-END BYE
