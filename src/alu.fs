\ PC-88 SR GVRAM ALU state, independently written Forth, MIT.
[UNDEFINED] PC88-GVRAM [IF] INCLUDE ./gvram.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-ALU
ALSO PC88-GVRAM ALSO PC88-ALU DEFINITIONS
-9300 CONSTANT ALU-STATE-ERROR
-9301 CONSTANT ALU-ARGUMENT-ERROR
$414C5531 CONSTANT ALU-MAGIC
0 CONSTANT ALU>MARK
1 CELLS CONSTANT ALU>GVRAM
2 CELLS CONSTANT ALU>CONTROL1
3 CELLS CONSTANT ALU>CONTROL2
4 CELLS CONSTANT ALU>LATCHES
7 CELLS CONSTANT /ALU
: ALU-CHECK ( alu -- alu )
 DUP 0= IF ALU-STATE-ERROR THROW THEN
 DUP ALU>MARK + @ ALU-MAGIC <> IF ALU-STATE-ERROR THROW THEN ;
: ALU-OVERLAP? { a an b bn -- flag } a b bn + < b a an + < AND ;
: ALU-SOURCE { alu | gvram -- gvram }
 alu ALU-CHECK DROP alu ALU>GVRAM + @ GVRAM-CHECK TO gvram
 gvram GV>BASE + @ 0= gvram GV>BYTES + @ GVRAM-BYTES < OR IF ALU-STATE-ERROR THROW THEN
 alu /ALU gvram /GVRAM ALU-OVERLAP?
 alu /ALU gvram GV>BASE + @ GVRAM-BYTES ALU-OVERLAP? OR IF ALU-ARGUMENT-ERROR THROW THEN gvram ;
: ALU-RESET ( alu -- )
 ALU-CHECK DUP ALU>CONTROL1 + 2 CELLS ERASE ALU>LATCHES + 3 CELLS ERASE ;
: ALU-INIT { gvram alu -- }
 gvram GVRAM-CHECK DROP alu 0= IF ALU-STATE-ERROR THROW THEN
 gvram GV>BASE + @ 0= gvram GV>BYTES + @ GVRAM-BYTES < OR IF ALU-STATE-ERROR THROW THEN
 alu /ALU gvram /GVRAM ALU-OVERLAP?
 alu /ALU gvram GV>BASE + @ GVRAM-BYTES ALU-OVERLAP? OR IF ALU-ARGUMENT-ERROR THROW THEN
 alu /ALU ERASE ALU-MAGIC alu ALU>MARK + ! gvram alu ALU>GVRAM + ! ;
: ALU-CONTROL1! ( value alu -- ) ALU-CHECK SWAP 255 AND SWAP ALU>CONTROL1 + ! ;
: ALU-CONTROL2! ( value alu -- ) ALU-CHECK SWAP 255 AND SWAP ALU>CONTROL2 + ! ;
: ALU-CONTROL1@ ( alu -- byte ) ALU-CHECK ALU>CONTROL1 + @ ;
: ALU-CONTROL2@ ( alu -- byte ) ALU-CHECK ALU>CONTROL2 + @ ;
: ALU-LATCH@ { plane alu -- byte }
 alu ALU-CHECK DROP plane 0 3 WITHIN 0= IF ALU-ARGUMENT-ERROR THROW THEN
 alu ALU>LATCHES + plane CELLS + @ ;
: ALU-LATCH { offset alu | gvram blue red green -- }
 alu ALU-SOURCE TO gvram
 offset 0 GVRAM-PLANE-BYTES WITHIN 0= IF ALU-ARGUMENT-ERROR THROW THEN
 offset 0 gvram GVRAM-BYTE@ TO blue offset 1 gvram GVRAM-BYTE@ TO red offset 2 gvram GVRAM-BYTE@ TO green
 blue alu ALU>LATCHES + ! red alu ALU>LATCHES + CELL+ ! green alu ALU>LATCHES + 2 CELLS + ! ;
: ALU-COMPARE { alu | result byte -- result }
 alu ALU-CHECK DROP 255 TO result
 3 0 DO I alu ALU-LATCH@ TO byte
  alu ALU-CONTROL2@ 1 I LSHIFT AND 0= IF byte 255 XOR TO byte THEN
  result byte AND TO result
 LOOP result ;
: ALU-READ { offset alu -- byte } offset alu ALU-LATCH alu ALU-COMPARE ;
: ALU-LOGIC-BYTE { old value plane control | operation -- byte }
 control plane RSHIFT 1 AND control plane 4 + RSHIFT 1 AND 2 * + TO operation
 operation CASE
  0 OF old value INVERT AND ENDOF
  1 OF old value OR ENDOF
  2 OF old value XOR ENDOF
  3 OF old ENDOF
 ENDCASE 255 AND ;
: ALU-LOGIC { value offset alu | gvram control blue red green -- }
 alu ALU-SOURCE TO gvram
 offset 0 GVRAM-PLANE-BYTES WITHIN 0= IF ALU-ARGUMENT-ERROR THROW THEN
 value 255 AND TO value alu ALU-CONTROL1@ TO control
 offset 0 gvram GVRAM-BYTE@ value 0 control ALU-LOGIC-BYTE TO blue
 offset 1 gvram GVRAM-BYTE@ value 1 control ALU-LOGIC-BYTE TO red
 offset 2 gvram GVRAM-BYTE@ value 2 control ALU-LOGIC-BYTE TO green
 blue offset 0 gvram GVRAM-BYTE! red offset 1 gvram GVRAM-BYTE! green offset 2 gvram GVRAM-BYTE! ;
: ALU-WRITE { value offset alu | gvram blue red green -- }
 alu ALU-SOURCE TO gvram
 offset 0 GVRAM-PLANE-BYTES WITHIN 0= IF ALU-ARGUMENT-ERROR THROW THEN
 alu ALU-CONTROL2@ 48 AND CASE
  0 OF value offset alu ALU-LOGIC ENDOF
  16 OF
   0 alu ALU-LATCH@ TO blue 1 alu ALU-LATCH@ TO red 2 alu ALU-LATCH@ TO green
   blue offset 0 gvram GVRAM-BYTE! red offset 1 gvram GVRAM-BYTE! green offset 2 gvram GVRAM-BYTE!
  ENDOF
  32 OF 1 alu ALU-LATCH@ offset 0 gvram GVRAM-BYTE! ENDOF
  48 OF 0 alu ALU-LATCH@ offset 1 gvram GVRAM-BYTE! ENDOF
 ENDCASE ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
