INCLUDE ./../../src/ppi.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PPI ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /PPI ALLOT $5678 , GUARDED CELL+ CONSTANT PPI-A
CREATE PPI-B /PPI ALLOT CREATE SAVED /PPI ALLOT
VARIABLE EVENTS VARIABLE LAST-PORT VARIABLE LAST-VALUE VARIABLE LAST-MASK
CREATE PORT-ORDER 32 CELLS ALLOT
: OBSERVE { value mask port ppi -- }
 EVENTS @ 32 < IF port PORT-ORDER EVENTS @ CELLS + ! THEN
 value LAST-VALUE ! mask LAST-MASK ! port LAST-PORT ! 1 EVENTS +! ;
: FRESH { control -- } PPI-A PPI-INIT PPI-B PPI-INIT control PPI-A PPI-MODE! ;
: PIN! { mask high -- }
 2 PPI-A PPI-INPUT@ mask INVERT AND high IF mask OR THEN 2 PPI-A PPI-INPUT! ;
: ENABLE { bit state -- } bit 2 * state 0<> 1 AND OR PPI-A PPI-BSR! ;
: IRQ? { expected -- } 0 PPI-A PPI-INTR@ expected S" mode2 OR interrupt" CHECK ;
: FLAG? { field expected -- } 0 field PPI-A PPI-FLAG@ expected S" mode2 buffer flag" CHECK ;
: A-DRIVE? { value mask -- }
 0 PPI-A PPI-DRIVE@ mask S" mode2 A driven mask" CHECK value S" mode2 A driven byte" CHECK ;
: TEST-BYTES ( -- )
 256 0 DO
  $D0 FRESH \ D4=input is ignored in mode2; CPU writes must still latch.
  255 0 A-DRIVE? I 0 PPI-A PPI-WRITE
  0 PPI-A PPI-OUTPUT@ I S" mode2 CPU writes output despite input direction bit" CHECK
  PPI>OBF 0 FLAG? 255 0 A-DRIVE?
  64 FALSE PIN! I 255 A-DRIVE? PPI>OBF 1 FLAG?
  I 255 XOR 0 PPI-A PPI-INPUT!
  16 FALSE PIN! PPI>IBF 1 FLAG?
  16 TRUE PIN! 64 TRUE PIN! 255 0 A-DRIVE?
  0 PPI-A PPI-READ I 255 XOR S" CPU read consumes independent input latch, never output latch" CHECK
  PPI>IBF 0 FLAG? 0 PPI-A PPI-OUTPUT@ I S" input read leaves output latch intact" CHECK
  0 PPI-A PPI-READ 0 S" consumed mode2 input latch follows zero policy" CHECK
 LOOP ;
: TEST-IRQ-OR ( -- )
 $C0 FRESH 6 TRUE ENABLE 1 IRQ? \ empty output buffer alone requests service
 4 TRUE ENABLE $55 0 PPI-A PPI-WRITE 0 IRQ?
 $AA 0 PPI-A PPI-INPUT! 16 FALSE PIN! 0 IRQ?
 16 TRUE PIN! 1 IRQ? \ input contribution only
 $66 0 PPI-A PPI-WRITE 1 IRQ? \ output write cannot consume pending input
 64 FALSE PIN! 1 IRQ? \ ACK low suppresses output but not input contribution
 64 TRUE PIN! 1 IRQ? \ both contributions are now active
 0 PPI-A PPI-READ $AA S" overlapping input request delivers data" CHECK
 1 IRQ? \ read consumed only input; output IRQ survives
 6 FALSE ENABLE 0 IRQ? 6 TRUE ENABLE 1 IRQ?
 $77 0 PPI-A PPI-WRITE 0 IRQ?
 64 FALSE PIN! PPI>OBF 1 FLAG? 0 IRQ? 64 TRUE PIN! 1 IRQ?
 6 FALSE ENABLE 0 IRQ?
 $BB 0 PPI-A PPI-INPUT! 16 FALSE PIN! 16 TRUE PIN! 1 IRQ?
 4 FALSE ENABLE 0 IRQ? 4 TRUE ENABLE 1 IRQ?
 16 FALSE PIN! 0 IRQ? 16 TRUE PIN! 1 IRQ? ;
\ Independent status tables for a single BSR after fresh mode2 initialization.
CREATE A-STATUS $80 , $80 , $80 , $80 , $80 , $80 , $80 , $88 ,
 $80 , $90 , $80 , $A0 , $80 , $C8 , $00 , $80 ,
CREATE B-IN-STATUS 0 , 1 , 0 , 2 , 0 , 4 , 0 , 0 , 0 , 0 , 0 , 0 , 0 , 0 , 0 , 0 ,
CREATE B-OUT-STATUS 2 , 3 , 0 , 2 , 2 , 7 , 2 , 2 , 2 , 2 , 2 , 2 , 2 , 2 , 2 , 2 ,
: EXPECT-PC { control bsr | value lower -- value }
 A-STATUS bsr 15 AND CELLS + @ TO value
 control 4 AND IF
  control 2 AND IF B-IN-STATUS ELSE B-OUT-STATUS THEN bsr 15 AND CELLS + @
 ELSE
  control 1 AND IF 7 ELSE
   bsr 1 RSHIFT 7 AND DUP 3 < bsr 1 AND 0<> AND IF 1 SWAP LSHIFT ELSE DROP 0 THEN
  THEN
 THEN TO lower value lower OR ;
: TEST-CONTROL-BSR { | expected mask -- }
 256 192 DO
  I FRESH
  0 PPI-A PPI-GROUP-MODE 2 S" D5 and A direction cannot change mode2 selection" CHECK
  PPI-A PPI-CONTROL@ I S" mode word readback keeps ignored bits" CHECK
  PPI-A PPI-PC-FREE-MASK I 4 AND IF 0 ELSE 7 THEN S" mode2 C3..7 reserved, lower bits depend on B" CHECK
  I 4 AND IF 3 ELSE I 1 AND IF 0 ELSE 7 THEN THEN $A8 OR TO mask
  2 PPI-A PPI-DRIVE-MASK mask S" mode2 C status driven mask" CHECK
  128 0 DO
   J FRESH I PPI-A PPI-BSR!
   J I EXPECT-PC TO expected
   2 PPI-A PPI-READ expected S" all mode2 controls and BSR aliases match independent status table" CHECK
   PPI-A PPI-CONTROL@ J S" BSR preserves mode2 raw control word" CHECK
   2 PPI-A PPI-DRIVE-MASK mask S" BSR changes flags but never pin directions" CHECK
   PPI-A PPI>INTE1 + @ I 15 AND 13 = IF 1 ELSE 0 THEN S" INTE1 responds only to PC6 BSR" CHECK
   PPI-A PPI>INTE2 + @ I 15 AND 9 = IF 1 ELSE 0 THEN S" INTE2 responds only to PC4 BSR" CHECK
  LOOP
 LOOP ;
: TEST-BOTH-GROUPS ( -- )
 $C6 FRESH 2 TRUE ENABLE 4 TRUE ENABLE 6 TRUE ENABLE
 $11 0 PPI-A PPI-WRITE $22 1 PPI-A PPI-INPUT! 4 FALSE PIN! 4 TRUE PIN!
 1 PPI-A PPI-INTR@ 1 S" B input independent while A mode2 output pending" CHECK
 0 IRQ? 64 FALSE PIN! 64 TRUE PIN! 1 IRQ?
 1 PPI-A PPI-READ $22 S" B mode1 input alongside A mode2" CHECK
 1 PPI-A PPI-INTR@ 0 S" B read clears only B IRQ" CHECK 1 IRQ?
 $C4 FRESH 2 TRUE ENABLE 4 TRUE ENABLE
 $33 1 PPI-A PPI-WRITE $44 0 PPI-A PPI-INPUT! 16 FALSE PIN! 16 TRUE PIN!
 1 IRQ? 1 PPI-A PPI-INTR@ 0 S" B output write waits for ACK" CHECK
 4 FALSE PIN! 1 PPI-A PPI-INTR@ 0 S" B ACK low does not assert its IRQ" CHECK
 4 TRUE PIN! 1 PPI-A PPI-INTR@ 1 S" B ACK rising asserts its own IRQ" CHECK
 0 PPI-A PPI-READ $44 S" A mode2 input alongside B mode1 output" CHECK
 0 IRQ? 1 PPI-A PPI-INTR@ 1 S" A read cannot consume B IRQ" CHECK ;
-7788 CONSTANT OBSERVER-ERROR
: THROWING ( value mask port ppi -- ) 2DROP 2DROP OBSERVER-ERROR THROW ;
: REENTER ( value mask port ppi -- ) >R 2DROP DROP 0 0 R> PPI-WRITE ;
: ACK-LOW ( -- ) 64 FALSE PIN! ;
: ACK-HIGH ( -- ) 64 TRUE PIN! ;
: READ-A ( -- ) 0 PPI-A PPI-READ DROP ;
: SNAPSHOT ( -- ) PPI-A SAVED /PPI MOVE ;
: UNCHANGED ( -- ) PPI-A /PPI SAVED /PPI COMPARE 0 S" other context remains byte-identical" CHECK ;
: TEST-NOTIFY-RESET ( -- )
 $C0 FRESH $5A 0 PPI-A PPI-WRITE ['] OBSERVE PPI-A PPI-OBSERVE! 0 EVENTS !
 64 FALSE PIN! EVENTS @ 2 S" ACK low notifies A drive and C OBF changes" CHECK
 PORT-ORDER @ 0 S" A drive notification precedes C status" CHECK
 PORT-ORDER CELL+ @ 2 S" C follows A notification" CHECK
 $5A 255 A-DRIVE?
 0 EVENTS ! 64 FALSE PIN! EVENTS @ 0 S" unchanged ACK level does not notify drive twice" CHECK
 64 TRUE PIN! EVENTS @ 1 S" ACK rise publishes release even if IRQ disabled" CHECK
 LAST-PORT @ 0 S" release notification identifies A" CHECK
 LAST-MASK @ 0 S" release mask is high impedance" CHECK LAST-VALUE @ 255 S" release uses explicit floating high policy" CHECK
 $FF 0 PPI-A PPI-WRITE 0 EVENTS ! 64 FALSE PIN!
 EVENTS @ 2 S" driving FF still publishes A mask plus C status" CHECK
 255 255 A-DRIVE?
 0 EVENTS ! 64 TRUE PIN! EVENTS @ 1 S" releasing FF notifies despite unchanged byte value" CHECK
 LAST-VALUE @ 255 S" FF release byte unchanged" CHECK LAST-MASK @ 0 S" FF release mask changed" CHECK
 $5A 0 PPI-A PPI-WRITE
 ['] THROWING PPI-A PPI-OBSERVE!
 ['] ACK-LOW CATCH OBSERVER-ERROR S" drive observer exception propagates" CHECK
 $5A 255 A-DRIVE? PPI>OBF 1 FLAG?
 PPI-A PPI>NOTIFYING + @ 0 S" failed drive callback clears guard" CHECK
 ['] ACK-HIGH CATCH OBSERVER-ERROR S" release observer exception propagates" CHECK
 255 0 A-DRIVE? PPI-A PPI>NOTIFYING + @ 0 S" failed release callback clears guard" CHECK
 ['] REENTER PPI-A PPI-OBSERVE!
 ['] ACK-LOW CATCH PPI-REENTRY-ERROR S" observer cannot mutate mode2 device during drive change" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" mode2 reentry restores guard" CHECK
 0 PPI-A PPI-OBSERVE! 64 TRUE PIN! 4 TRUE ENABLE
 $66 0 PPI-A PPI-INPUT! 16 FALSE PIN! 16 TRUE PIN!
 ['] THROWING PPI-A PPI-OBSERVE!
 ['] READ-A CATCH OBSERVER-ERROR S" read observer failure preserves consumed input" CHECK
 PPI>IBF 0 FLAG? PPI-A PPI>INPUT-LATCH + @ 0 S" consumed latch stays cleared after throw" CHECK
 0 PPI-A PPI-OBSERVE! $67 0 PPI-A PPI-INPUT! 16 FALSE PIN! 16 TRUE PIN!
 0 PPI-A PPI-READ $67 S" input handshake recovers after observer errors" CHECK
 SNAPSHOT $FF PPI-B PPI-MODE! $A5 0 PPI-B PPI-WRITE UNCHANGED
 ['] OBSERVE PPI-A PPI-OBSERVE! 0 EVENTS ! PPI-A PPI-RESET
 EVENTS @ 3 S" reset publishes every port" CHECK PPI-A PPI-CONTROL@ $9B S" reset returns all-input mode0" CHECK
 PPI-A PPI>INTE1 + @ 0 S" reset clears INTE1" CHECK PPI-A PPI>INTE2 + @ 0 S" reset clears INTE2" CHECK
 0 IRQ? PPI>IBF 0 FLAG? PPI>OBF 1 FLAG?
 0 PPI-A PPI-OUTPUT@ 0 S" reset clears mode2 output latch" CHECK
 0 PPI-A PPI-INPUT@ $67 S" reset retains external data pins" CHECK
 PPI-A PPI>OBSERVER + @ ['] OBSERVE S" reset retains observer" CHECK
 GUARDED @ $1234 S" leading guard" CHECK GUARDED CELL+ /PPI + @ $5678 S" trailing guard" CHECK ;
TEST-BYTES TEST-IRQ-OR TEST-CONTROL-BSR TEST-BOTH-GROUPS TEST-NOTIFY-RESET
TEST-END BYE
