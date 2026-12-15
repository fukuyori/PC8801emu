\ Optional private-ROM diagnostic; no ROM bytes or disassembly are emitted.
INCLUDE ./../../src/disk-ppi-main.fs
INCLUDE ./../../src/sub-memory.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-PPI ALSO PC88-IO ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-DISK-PPI-IO ALSO PC88-SUB-MEMORY ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT CREATE LINK /DISK-PPI-LINK ALLOT
CREATE ORIGINAL SUB-ROM-BYTES ALLOT
VARIABLE BOUNDARY-PORT VARIABLE BOUNDARY-DIRECTION VARIABLE BOUNDARY-VALUE
VARIABLE BOUNDARY-PC VARIABLE BOUNDARY-T VARIABLE BOUNDARY-COUNT
VARIABLE PPI-READS VARIABLE PPI-WRITES VARIABLE IRQ-ACKS VARIABLE STEPS
VARIABLE TRACE-STEPS VARIABLE TRACE-PREV
VARIABLE HOST-CONTROL
: HOST-PROGRAM ( -- )
 HOST-CONTROL @ -1 = IF $76 MAIN-RAM C! ELSE
  $3E MAIN-RAM C! HOST-CONTROL @ MAIN-RAM 1+ C!
  $D3 MAIN-RAM 2 + C! $FF MAIN-RAM 3 + C! $76 MAIN-RAM 4 + C!
 THEN ;
-7795 CONSTANT FDC-BOUNDARY
: RECORD-BOUNDARY { value port direction -- }
 port 65535 AND BOUNDARY-PORT ! value BOUNDARY-VALUE ! direction BOUNDARY-DIRECTION !
 R.PC @ BOUNDARY-PC ! CYCLES @ BOUNDARY-T ! 1 BOUNDARY-COUNT +! FDC-BOUNDARY THROW ;
: FDC-IN ( port -- byte ) 0 SWAP IO-IN RECORD-BOUNDARY ;
: FDC-OUT ( value port -- ) IO-OUT RECORD-BOUNDARY ;
: PPI-IN { port | value -- byte }
 1 PPI-READS +! port SUB-DISK-PPI-IN TO value
 PPI-READS @ 20 <= IF ." private-PPI port " port 255 AND . ." value " value . ." PC " R.PC @ . CR THEN value ;
: PPI-OUT { value port -- }
 1 PPI-WRITES +!
 PPI-WRITES @ 20 <= IF ." private-PPI-out port " port 255 AND . ." value " value . ." PC " R.PC @ . CR THEN
 value port SUB-DISK-PPI-OUT ;
: ACK ( -- byte ) 1 IRQ-ACKS +! SUB-FIXED-ACK ;
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE
 HOST-PROGRAM
 MAIN-RAM MAIN-CPU CPU-INIT SUB-MEMORY-INIT
 ['] ACK INT-ACK-XT ! CPU-FLUSH IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH
 4 0 DO ['] PPI-IN $FC I + SUB-IN! ['] PPI-OUT $FC I + SUB-OUT! LOOP
 ['] FDC-IN $F8 SUB-IN! ['] FDC-OUT $F8 SUB-OUT!
 ['] FDC-IN $FA SUB-IN! ['] FDC-OUT $FA SUB-OUT!
 ['] FDC-IN $FB SUB-IN! ['] FDC-OUT $FB SUB-OUT!
 0 BOUNDARY-COUNT ! 0 PPI-READS ! 0 PPI-WRITES ! 0 IRQ-ACKS ! 0 STEPS !
 0 BOUNDARY-PORT ! 0 BOUNDARY-DIRECTION ! 0 BOUNDARY-VALUE ! 0 BOUNDARY-PC ! 0 BOUNDARY-T !
 0 TRACE-STEPS ! -1 TRACE-PREV ! TRUE IO-TRACE! ;
: PRIVATE-STEP ( -- )
 SUB-CPU CTX-BUS + @ TRACE-PREV @ <> TRACE-STEPS @ 100 < AND IF
  SUB-CPU CTX-BUS + @ DUP TRACE-PREV ! ." private-step T " .
  ." pc " SUB-CPU R.PC R.A - + @ . ." A " SUB-CPU R.A R.A - + @ .
  ." F " SUB-CPU R.F R.A - + @ . CR 1 TRACE-STEPS +!
 THEN ;
: PROBE ( -- )
 BEGIN STEPS @ 250000 < WHILE SCHED-STEP PRIVATE-STEP 1 STEPS +! REPEAT ;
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
 MAIN-CPU CPU-SELECT ." MAIN pc " R.PC @ . ." cycles " CYCLES @ . CR
 ." guards CPU " CPU-RUNNING @ . ." scheduler " SCHED-RUNNING @ . ." origin " LINK DPL>ORIGIN + @ . CR ;
S" roms" ROM-SUB ROM-LOAD-ONE ROM-SUB ROM-BUFFER ORIGINAL SUB-ROM-BYTES MOVE
: RUN-CASE { control expected-pc expected-t expected-reads -- }
 ." case host-control " control . CR control HOST-CONTROL ! ['] MACHINE SCHED-RESET
 ['] PROBE CATCH DUP REPORT 0 S" initial wait reaches bounded limit without FDC exception" CHECK
 BOUNDARY-COUNT @ 0 S" no F8/FA/FB access observed in initial wait" CHECK
 STEPS @ 250000 S" each case executes full bounded instruction sample" CHECK
 SUB-CPU CPU-SELECT
 R.PC @ expected-pc S" deterministic final SUB wait PC" CHECK
 CYCLES @ expected-t S" deterministic SUB endpoint" CHECK
 PPI-READS @ expected-reads S" expected repeated PPI wait accesses" CHECK
 PPI-WRITES @ 1 S" initial SUB writes mode only" CHECK
 SUB-PPI PPI-CONTROL@ $91 S" unmodified ROM selects standard PPI91" CHECK
 R.IM @ 0 S" observed initial IM0" CHECK IFF1 @ 0 S" initial wait IFF1 remains disabled" CHECK
 IFF2 @ 0 S" initial wait IFF2 remains disabled" CHECK HALTED @ 0 S" SUB waits actively rather than HALT" CHECK
 IRQ-ACKS @ 0 S" no IRQ response occurred" CHECK
 INT-FROM @ NEVER S" no FDC IRQ source attached" CHECK INT-UNTIL @ NEVER S" no IRQ expiry attached" CHECK
 MAIN-PPI PPI-CONTROL@ control -1 = IF $9B ELSE control THEN S" comparison MAIN control applied" CHECK
 2 0 LINK DISK-PPI-MAILBOX@ DROP control -1 = IF 15 ELSE 0 THEN S" tri-state or driven C baseline delivered" CHECK
 ROM-SUB ROM-BUFFER SUB-ROM-BYTES ORIGINAL SUB-ROM-BYTES COMPARE 0 S" private ROM buffer remains byte-exact and unpatched" CHECK
 CPU-RUNNING @ 0 S" bounded probe leaves CPU guard clear" CHECK
 SCHED-RUNNING @ 0 S" bounded probe leaves scheduler guard clear" CHECK
 LINK DPL>ORIGIN + @ 0 S" bounded probe leaves source origin clear" CHECK ;
-1 181 698894 18876 RUN-CASE
$91 210 678053 16115 RUN-CASE
$83 210 678053 16115 RUN-CASE
\ Artificial guard self-test, separate from the three ROM observations above.
: TRAP-READ ( -- ) $FA FDC-IN DROP ;
' TRAP-READ CATCH FDC-BOUNDARY S" diagnostic read trap throws instead of returning synthetic FF" CHECK
BOUNDARY-COUNT @ 1 S" artificial trap self-test records exactly one access" CHECK
BOUNDARY-PORT @ $FA S" artificial trap retains low port metadata" CHECK
BOUNDARY-DIRECTION @ IO-IN S" artificial trap retains read direction" CHECK
TEST-END BYE
