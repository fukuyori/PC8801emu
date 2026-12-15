INCLUDE ./../../src/alu.fs
INCLUDE ./../support/assert.fs
ALSO PC88-GVRAM ALSO PC88-ALU ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE L-RAM GVRAM-BYTES ALLOT CREATE L-GV /GVRAM ALLOT CREATE L-ALU /ALU ALLOT
: INIT ( -- ) L-RAM GVRAM-BYTES ERASE L-RAM GVRAM-BYTES L-GV GVRAM-INIT L-GV L-ALU ALU-INIT ;
: EXPECT-LOGIC { old value operation -- result }
 operation CASE 0 OF old 255 value - AND ENDOF 1 OF old value OR ENDOF
 2 OF old value XOR ENDOF 3 OF old ENDOF ENDCASE ;
: SCALAR-PLANE { plane operation | control -- }
 operation 1 AND 1 plane LSHIFT * operation 2 / 1 plane 4 + LSHIFT * OR TO control
 256 0 DO 256 0 DO
  J I plane control ALU-LOGIC-BYTE J I operation EXPECT-LOGIC S" all old/data byte pairs for each plane and logic operation" CHECK
 LOOP LOOP ;
: TEST-SCALAR-ALL ( -- ) 3 0 DO 4 0 DO J I SCALAR-PLANE LOOP LOOP ;
: TEST-COMPARE { | expected dot -- }
 256 0 DO
  I 0 0 L-GV GVRAM-BYTE! I 3 * 255 AND 0 1 L-GV GVRAM-BYTE!
  I 5 * 255 AND 0 2 L-GV GVRAM-BYTE!
  256 0 DO I L-ALU ALU-CONTROL2! 0 TO expected
   8 0 DO
    J 7 AND TO dot
    I 0 L-GV GVRAM-COLOR@ dot = IF expected 1 7 I - LSHIFT OR TO expected THEN
   LOOP
   0 L-ALU ALU-READ expected S" comparison selects pixels with exact color including zero" CHECK
   L-ALU ALU-COMPARE expected S" compare pure getter agrees with read" CHECK
  LOOP
 LOOP ;
: TEST-MIXED { | control old value op -- }
 256 0 DO
  I TO control control L-ALU ALU-CONTROL1!
  256 0 DO J 23 * I XOR 255 AND TO old I 7 * 255 AND TO value
   3 0 DO old 0 I L-GV GVRAM-BYTE! LOOP
   0 L-ALU ALU-LATCH value 0 L-ALU ALU-LOGIC
   3 0 DO control I RSHIFT 1 AND control I 4 + RSHIFT 1 AND 2 * + TO op
    0 I L-GV GVRAM-BYTE@ old value op EXPECT-LOGIC S" mixed three-plane control operations" CHECK
    I L-ALU ALU-LATCH@ old S" logic writes retain prior read latches" CHECK
   LOOP
  LOOP
 LOOP ;
INIT TEST-SCALAR-ALL TEST-COMPARE TEST-MIXED TEST-END BYE
