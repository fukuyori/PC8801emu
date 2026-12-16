\ Single-sector D88 WRITE DATA backend. D88 image/context are caller-owned.
[UNDEFINED] PC88-FDC-READ [IF] INCLUDE ./fdc-read.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FDC-WRITE
ALSO PC88-FDC ALSO PC88-FDC-SEEK ALSO PC88-D88 ALSO PC88-FDC-READ ALSO PC88-FDC-WRITE DEFINITIONS
-9240 CONSTANT FDC-WRITE-STATE-ERROR
-9241 CONSTANT FDC-WRITE-UNSUPPORTED

: FDC-WRITE-MOUNT! ( disk unit core -- ) FDC-READ-MOUNT! ;
: (FDC-WRITE-RESULT-BUILD!) { core st0 st1 st2 c h r n | result -- }
 core FDC>READ-RESULT + TO result
 st0 result C! st1 result 1+ C!
 st2 result 2 + C! c result 3 + C! h result 4 + C!
 r result 5 + C! n result 6 + C! ;
: (FDC-WRITE-DATA) { byte core | address remaining -- }
 core FDC-PHASE@ FDC-PHASE-EXECUTION <> core FDC-COMMAND-ID@ FDC-CMD-WRITE-DATA <> OR
 IF FDC-WRITE-STATE-ERROR THROW THEN
 core FDC>READ-REMAINING + @ TO remaining
 remaining 1 2147483647 WITHIN 0= IF FDC-WRITE-STATE-ERROR THROW THEN
 core FDC>READ-DATA + @ TO address
 byte 255 AND address C!
 address 1+ core FDC>READ-DATA + !
 remaining 1- core FDC>READ-REMAINING + !
 remaining 1 = IF core FDC>READ-RESULT + 7 core FDC-PUBLISH-RESULT THEN ;
: (FDC-WRITE-COMMAND) { core | command parameter unit head cylinder track disk sector data bytes st0 count c h r n -- }
 core FDC-PHASE@ FDC-PHASE-EXECUTION <> core FDC-COMMAND-ID@ FDC-CMD-WRITE-DATA <> OR
 IF FDC-WRITE-STATE-ERROR THROW THEN
 core FDC>COMMAND + TO command
 command C@ $A0 AND IF FDC-WRITE-UNSUPPORTED THROW THEN \ MT/SK require multi-sector/deleted-mark behavior.
 command 4 + C@ command 6 + C@ <> IF FDC-WRITE-UNSUPPORTED THROW THEN
 command 1+ C@ TO parameter parameter 3 AND TO unit parameter 4 AND 2 RSHIFT TO head
 parameter 7 AND TO st0
 unit core FDC-READ-MOUNT@ TO disk
 disk 0= IF core st0 $48 OR 0 0 (FDC-READ-FAIL) EXIT THEN
 disk D88-REQUIRE-SECTORS DROP
 disk D88-PROTECT@ $10 AND IF core st0 $40 OR $02 0 (FDC-READ-FAIL) EXIT THEN
 command 2 + C@ TO cylinder cylinder 2 * head + TO track
 track 0 D88-TRACK-COUNT WITHIN 0= IF core st0 $40 OR $05 0 (FDC-READ-FAIL) EXIT THEN
 command 2 + C@ command 3 + C@ command 4 + C@ command 5 + C@
 0 track disk D88-FIND-CHRN TO sector
 sector 0= IF
  track disk D88-TRACK-SECTORS TO count
  count IF core st0 $40 OR $04 0 (FDC-READ-FAIL)
  ELSE core st0 $40 OR $05 0 (FDC-READ-FAIL) THEN EXIT
 THEN
 sector D88-SECTOR-DELETED@ sector D88-SECTOR-STATUS@ OR IF FDC-WRITE-UNSUPPORTED THROW THEN
 sector D88-SECTOR-DATA TO bytes TO data
 bytes 0= IF core st0 $40 OR $04 0 (FDC-READ-FAIL) EXIT THEN
 data core FDC>READ-DATA + ! bytes core FDC>READ-REMAINING + !
 sector D88-SECTOR-CHRN TO n TO r TO h TO c
 core st0 0 0 c h r n (FDC-WRITE-RESULT-BUILD!)
 0 1 1 core FDC-TRANSFER! ;
: FDC-WRITE-BIND { core -- }
 core FDC-MUTATE-CHECK
 ['] (FDC-WRITE-COMMAND) FDC-CMD-WRITE-DATA core FDC-HANDLER!
 core FDC>DATA-READ-XT + @ ['] (FDC-WRITE-DATA) core FDC-TRANSFER-HANDLERS! ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
