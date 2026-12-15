INCLUDE ./../../src/alu.fs
INCLUDE ./../support/assert.fs
ALSO PC88-GVRAM ALSO PC88-ALU ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE U-RAM GVRAM-BYTES ALLOT CREATE U-GV /GVRAM ALLOT
CREATE U-GUARD $1234 , CREATE U /ALU ALLOT $5678 ,
CREATE V /ALU ALLOT CREATE U-SAVED /ALU ALLOT
: TEST-CONTROLS ( -- )
 U-RAM GVRAM-BYTES $CD FILL U-RAM GVRAM-BYTES U-GV GVRAM-INIT U-GV U ALU-INIT U-GV V ALU-INIT
 U ALU-CONTROL1@ 0 S" cold control1" CHECK U ALU-CONTROL2@ 0 S" cold control2" CHECK
 256 0 DO I U ALU-CONTROL1! I 255 XOR U ALU-CONTROL2!
  U ALU-CONTROL1@ I S" complete control1 byte" CHECK U ALU-CONTROL2@ I 255 XOR S" complete control2 byte" CHECK
  V ALU-CONTROL1@ 0 S" independent control1" CHECK
 LOOP
 -1 U ALU-CONTROL1! U ALU-CONTROL1@ 255 S" byte normalization" CHECK ;
: TEST-LATCHES ( -- )
 16384 0 DO I 255 AND I 0 U-GV GVRAM-BYTE! I 7 * 255 AND I 1 U-GV GVRAM-BYTE!
 I 13 * 255 AND I 2 U-GV GVRAM-BYTE! LOOP
 16384 0 DO I U ALU-LATCH
  0 U ALU-LATCH@ I 255 AND S" blue latch including padding offset" CHECK
  1 U ALU-LATCH@ I 7 * 255 AND S" red latch including padding offset" CHECK
  2 U ALU-LATCH@ I 13 * 255 AND S" green latch including padding offset" CHECK
 LOOP
 U-RAM GVRAM-BYTES ERASE
 0 U ALU-LATCH@ 255 S" RAM mutation does not refresh blue latch" CHECK
 1 U ALU-LATCH@ 249 S" RAM mutation does not refresh red latch" CHECK
 2 U ALU-LATCH@ 243 S" RAM mutation does not refresh green latch" CHECK
 3 0 DO I V ALU-LATCH@ 0 S" other instance latches stay cold" CHECK LOOP
 0 U ALU-LATCH 3 0 DO I U ALU-LATCH@ 0 S" explicit next read updates latches" CHECK LOOP
 U ALU-RESET U ALU-CONTROL1@ 0 S" reset control1" CHECK U ALU-CONTROL2@ 0 S" reset control2" CHECK
 U-GUARD @ $1234 S" prefix guard" CHECK U /ALU + @ $5678 S" suffix guard" CHECK ;
: BAD-OFFSET ( -- ) 16384 U ALU-LATCH ;
: BAD-PLANE ( -- ) 3 U ALU-LATCH@ DROP ;
: BAD-OVERLAP ( -- ) U-GV U-RAM ALU-INIT ;
: TEST-ERRORS ( -- )
 U U-SAVED /ALU MOVE
 ['] BAD-OFFSET CATCH ALU-ARGUMENT-ERROR S" invalid physical offset" CHECK
 ['] BAD-PLANE CATCH ALU-ARGUMENT-ERROR S" invalid plane" CHECK
 ['] BAD-OVERLAP CATCH ALU-ARGUMENT-ERROR S" context cannot overwrite source" CHECK
 U /ALU U-SAVED /ALU COMPARE 0 S" invalid operations keep state" CHECK ;
TEST-CONTROLS TEST-LATCHES TEST-ERRORS TEST-END BYE
