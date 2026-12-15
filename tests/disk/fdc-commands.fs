INCLUDE ./../../src/fdc.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FDC ALSO PC88-TEST DEFINITIONS DECIMAL
\ Explicit byte-indexed oracle, independent of runtime masks and search logic.
CREATE EXPECTED-IDS
0 C, 0 C, 1 C, 2 C, 3 C, 4 C, 5 C, 6 C, 7 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 12 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
0 C, 0 C, 1 C, 0 C, 0 C, 4 C, 5 C, 0 C, 0 C, 8 C, 9 C, 0 C, 10 C, 11 C, 0 C, 0 C,
0 C, 13 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 0 C, 14 C, 0 C, 0 C, 0 C, 15 C, 0 C, 0 C,
CREATE LENGTHS 1 , 9 , 3 , 2 , 9 , 9 , 2 , 1 , 9 , 2 , 9 , 6 , 3 , 9 , 9 , 9 ,
CREATE MINIMUMS 1 , 7 , 0 , 1 , 7 , 7 , 0 , 1 , 7 , 7 , 7 , 7 , 0 , 7 , 7 , 7 ,
CREATE MAXIMUMS 1 , 7 , 0 , 1 , 7 , 7 , 0 , 2 , 7 , 7 , 7 , 7 , 0 , 7 , 7 , 7 ,
CREATE OPCODES 0 , 2 , 3 , 4 , 5 , 6 , 7 , 8 , 9 , 10 , 12 , 13 , 15 , 17 , 25 , 29 ,
CREATE NEC-MASKS 0 , $9F , $FF , $FF , $3F , $1F , $FF , $FF , $3F , $BF , $1F , $BF , $FF , $1F , $1F , $1F ,
CREATE ACCEPTED-MASKS 0 , $1F , $FF , $FF , $1F , $1F , $FF , $FF , $1F , $1F , $1F , $1F , $FF , $1F , $1F , $1F ,
: TEST-DECODER ( -- )
 FDC-COMMAND-COUNT 15 S" fifteen uPD765A operations plus explicit invalid ID" CHECK
 256 0 DO I FDC-DECODE EXPECTED-IDS I + C@ S" all opcode bytes match independent expected IDs" CHECK LOOP
 16 0 DO
  I FDC-COMMAND-BYTES LENGTHS I CELLS + @ S" total W includes opcode" CHECK
  I FDC-RESULT-MIN MINIMUMS I CELLS + @ S" direct result lower bound" CHECK
  I FDC-RESULT-MAX MAXIMUMS I CELLS + @ S" direct result upper bound including SIS" CHECK
  I FDC-OPCODE OPCODES I CELLS + @ S" canonical opcode" CHECK
  I FDC-NEC-MASK NEC-MASKS I CELLS + @ S" primary reserved-bit mask retained independently" CHECK
  I FDC-DECODE-MASK ACCEPTED-MASKS I CELLS + @ S" accepted MAME mask is explicit" CHECK
 LOOP
 $10 FDC-DECODE FDC-CMD-INVALID S" A VERSION input is invalid" CHECK
 $90 FDC-DECODE FDC-CMD-INVALID S" VERSION upper alias also invalid on A" CHECK
 FDC-INVALID-RESULT $80 S" invalid result value is 80, never B90" CHECK
 $CD FDC-DECODE FDC-CMD-FORMAT-TRACK S" MAME reserved upper alias accepted deliberately" CHECK
 $23 FDC-DECODE FDC-CMD-INVALID S" SPECIFY upper bits are fully decoded" CHECK
 $88 FDC-DECODE FDC-CMD-INVALID S" SIS upper bits are fully decoded" CHECK
 $103 FDC-DECODE FDC-CMD-SPECIFY S" byte inputs normalize low8" CHECK
 -1 FDC-DECODE FDC-CMD-INVALID S" negative input normalizes FF then decodes" CHECK ;
: NAME? { id addr length -- }
 id FDC-COMMAND-NAME addr length COMPARE 0 S" stable command names" CHECK ;
: TEST-NAMES ( -- )
 0 S" INVALID" NAME? 1 S" READ TRACK" NAME? 2 S" SPECIFY" NAME?
 3 S" SENSE DRIVE STATUS" NAME? 4 S" WRITE DATA" NAME? 5 S" READ DATA" NAME?
 6 S" RECALIBRATE" NAME? 7 S" SENSE INTERRUPT STATUS" NAME? 8 S" WRITE DELETED DATA" NAME?
 9 S" READ ID" NAME? 10 S" READ DELETED DATA" NAME? 11 S" FORMAT TRACK" NAME?
 12 S" SEEK" NAME? 13 S" SCAN EQUAL" NAME? 14 S" SCAN LOW OR EQUAL" NAME? 15 S" SCAN HIGH OR EQUAL" NAME? ;
VARIABLE BAD-ID
: BAD-OPCODE ( -- ) BAD-ID @ FDC-OPCODE DROP ;
: BAD-MASK ( -- ) BAD-ID @ FDC-DECODE-MASK DROP ;
: BAD-NEC ( -- ) BAD-ID @ FDC-NEC-MASK DROP ;
: BAD-LENGTH ( -- ) BAD-ID @ FDC-COMMAND-BYTES DROP ;
: BAD-MIN ( -- ) BAD-ID @ FDC-RESULT-MIN DROP ;
: BAD-MAX ( -- ) BAD-ID @ FDC-RESULT-MAX DROP ;
: BAD-NAME ( -- ) BAD-ID @ FDC-COMMAND-NAME 2DROP ;
CREATE BAD-OPS ' BAD-OPCODE , ' BAD-MASK , ' BAD-NEC , ' BAD-LENGTH , ' BAD-MIN , ' BAD-MAX , ' BAD-NAME ,
: TEST-ERRORS ( -- )
 2 0 DO I IF 16 ELSE -1 THEN BAD-ID !
  7 0 DO BAD-OPS I CELLS + @ CATCH FDC-ARGUMENT-ERROR S" out-of-range ID rejected before table access" CHECK LOOP
 LOOP ;
TEST-DECODER TEST-NAMES TEST-ERRORS TEST-END BYE
