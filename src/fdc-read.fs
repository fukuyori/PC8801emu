\ Same-track, same-side D88 READ DATA backend; independently written MIT Forth.
[UNDEFINED] PC88-FDC [IF] INCLUDE ./fdc.fs [THEN]
[UNDEFINED] PC88-FDC-SEEK [IF] INCLUDE ./fdc-seek.fs [THEN]
[UNDEFINED] PC88-D88 [IF] INCLUDE ./d88.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FDC-READ
ALSO PC88-FDC ALSO PC88-FDC-SEEK ALSO PC88-D88 ALSO PC88-FDC-READ DEFINITIONS
-9231 CONSTANT FDC-READ-STATE-ERROR
-9232 CONSTANT FDC-READ-ARGUMENT-ERROR
-9233 CONSTANT FDC-READ-UNSUPPORTED

: FDC-READ-MOUNT! { disk unit core -- }
 core FDC-MUTATE-CHECK
 core FDC-PHASE@ FDC-PHASE-COMMAND <> IF FDC-READ-STATE-ERROR THROW THEN
 unit 0 4 WITHIN 0= IF FDC-READ-ARGUMENT-ERROR THROW THEN
 \ Mounted D88 contexts are borrowed; caller keeps image/context alive and unchanged.
 disk IF disk D88-REQUIRE-SECTORS DROP THEN
 disk core FDC>READ-DISKS + unit CELLS + ! ;
: FDC-READ-MOUNT@ { unit core -- disk }
 core FDC-CHECK DROP unit 0 4 WITHIN 0= IF FDC-READ-ARGUMENT-ERROR THROW THEN
 core FDC>READ-DISKS + unit CELLS + @ ;
: FDC-READ-FRONTEND-RESET ( core -- ) FDC-FRONTEND-RESET ;
: (FDC-READ-RESULT-BUILD!) { core st0 st1 st2 c h r n | result -- }
 core FDC>READ-RESULT + TO result
 st0 result C! st1 result 1+ C! st2 result 2 + C!
 c result 3 + C! h result 4 + C! r result 5 + C! n result 6 + C! ;
: (FDC-READ-RESULT!) { core st0 st1 st2 c h r n -- }
 core st0 st1 st2 c h r n (FDC-READ-RESULT-BUILD!)
 core FDC>READ-RESULT + 7 core FDC-PUBLISH-RESULT ;
: (FDC-READ-FAIL) { core st0 st1 st2 | command -- }
 core FDC>COMMAND + TO command
 core st0 st1 st2 command 2 + C@ command 3 + C@ command 4 + C@ command 5 + C@
 (FDC-READ-RESULT!) ;
: (FDC-READ-LOAD-SECTOR) { core | command parameter unit head cylinder track disk sector data bytes st1 -- flag }
 core FDC>COMMAND + TO command command 1+ C@ TO parameter
 parameter 3 AND TO unit parameter 4 AND 2 RSHIFT TO head
 unit core FDC-READ-MOUNT@ TO disk
 disk 0= IF core parameter 7 AND $48 OR 0 0 (FDC-READ-FAIL) FALSE EXIT THEN
 disk D88-REQUIRE-SECTORS DROP
 unit core FDC-CYLINDER@ TO cylinder cylinder 2 * head + TO track
 track 0 D88-TRACK-COUNT WITHIN 0= IF core parameter 7 AND $40 OR $05 0 (FDC-READ-FAIL) FALSE EXIT THEN
 command 2 + C@ command 3 + C@ command 4 + C@ command 5 + C@
 0 track disk D88-FIND-CHRN TO sector
 sector 0= IF
  track disk D88-TRACK-SECTORS IF $04 ELSE $05 THEN TO st1
  core parameter 7 AND $40 OR st1 0 (FDC-READ-FAIL) FALSE EXIT
 THEN
 sector D88-SECTOR-DELETED@ IF FDC-READ-UNSUPPORTED THROW THEN
 sector D88-SECTOR-DATA TO bytes TO data
 bytes 0= IF core parameter 7 AND $40 OR $04 0 (FDC-READ-FAIL) FALSE EXIT THEN
 data core FDC>READ-DATA + ! bytes core FDC>READ-REMAINING + !
 core command 1+ C@ 7 AND command 4 + C@ command 6 + C@ = IF $40 OR $80 ELSE 0 THEN
 0 command 2 + C@ command 3 + C@ command 4 + C@ command 5 + C@
 (FDC-READ-RESULT-BUILD!) TRUE ;
: (FDC-READ-DATA) { core | address remaining byte -- byte }
 core FDC-PHASE@ FDC-PHASE-EXECUTION <> core FDC-COMMAND-ID@ FDC-CMD-READ-DATA <> OR
 IF FDC-READ-STATE-ERROR THROW THEN
 core FDC>READ-REMAINING + @ TO remaining
 remaining 0= IF
  core FDC>COMMAND + 4 + DUP C@ 1+ SWAP C!
  core (FDC-READ-LOAD-SECTOR) 0= IF $FF EXIT THEN
  core FDC>READ-REMAINING + @ TO remaining
 THEN
 remaining 1 2147483647 WITHIN 0= IF FDC-READ-STATE-ERROR THROW THEN
 core FDC>READ-DATA + @ TO address address C@ TO byte
 address 1+ core FDC>READ-DATA + !
 remaining 1- core FDC>READ-REMAINING + !
 remaining 1 = IF
  core FDC>COMMAND + 4 + C@ core FDC>COMMAND + 6 + C@ = core (FDC-TC-ATOMIC?) 0= AND IF
   core FDC>READ-RESULT + 7 core FDC-PUBLISH-RESULT
  THEN
 THEN byte ;
: (FDC-READ-COMMAND) { core | command parameter unit head cylinder track disk sector data bytes st0 r n -- }
 core FDC-PHASE@ FDC-PHASE-EXECUTION <> core FDC-COMMAND-ID@ FDC-CMD-READ-DATA <> OR
 IF FDC-READ-STATE-ERROR THROW THEN
 core FDC>COMMAND + TO command
 command C@ $A0 AND IF FDC-READ-UNSUPPORTED THROW THEN \ MT/SK need later multi-sector/deleted-mark handling.
 command 4 + C@ command 6 + C@ > IF FDC-READ-UNSUPPORTED THROW THEN
 command 1+ C@ TO parameter parameter 3 AND TO unit parameter 4 AND 2 RSHIFT TO head
 command 2 + C@ TO cylinder cylinder 2 * head + TO track
 unit core FDC-READ-MOUNT@ TO disk
 parameter 7 AND TO st0
 disk 0= IF
  core st0 $48 OR 0 0 (FDC-READ-FAIL) EXIT
 THEN
 core (FDC-READ-LOAD-SECTOR) 0= IF EXIT THEN
 1 TRUE TRUE core FDC-TRANSFER! ;
: FDC-READ-BIND { core -- }
 core FDC-MUTATE-CHECK
 ['] (FDC-READ-COMMAND) FDC-CMD-READ-DATA core FDC-HANDLER!
 ['] (FDC-READ-DATA) 0 core FDC-TRANSFER-HANDLERS! ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
