\ Integer-ns fixed PC-88 beep. Independent MIT implementation; see LICENSE.
\ Gate-change restart is a specification reference to fixed MAME beep.cpp,
\ BSD-3-Clause, Kevin Thacker. No MAME code/comments are translated here.
[UNDEFINED] PC88-TIME [IF] INCLUDE ./../time.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-BEEP
ALSO PC88-TIME ALSO PC88-BEEP DEFINITIONS
-9080 CONSTANT BEEP-STATE-ERROR
-9081 CONSTANT BEEP-TIME-ERROR
0 CONSTANT BEEP>MARK
1 CELLS CONSTANT BEEP>GATE
2 CELLS CONSTANT BEEP>ORIGIN
3 CELLS CONSTANT BEEP>NOW
4 CELLS CONSTANT /BEEP
2400 CONSTANT BEEP-HZ
: BEEP-CHECK ( beep -- beep )
 DUP 0= IF BEEP-STATE-ERROR THROW THEN
 DUP BEEP>MARK + @ OVER <> IF BEEP-STATE-ERROR THROW THEN ;
: BEEP-INIT { beep -- }
 beep 0= IF BEEP-STATE-ERROR THROW THEN
 beep /BEEP ERASE beep beep BEEP>MARK + ! ;
: BEEP-TIME-CHECK { now beep -- }
 beep BEEP-CHECK DROP
 now 0< now beep BEEP>NOW + @ < OR IF BEEP-TIME-ERROR THROW THEN ;
: BEEP-GATE! { gate now beep -- }
 now beep BEEP-TIME-CHECK gate 0<> TO gate
 gate beep BEEP>GATE + @ <> IF
  gate beep BEEP>GATE + ! now beep BEEP>ORIGIN + !
 THEN now beep BEEP>NOW + ! ;
: BEEP-GATE@ ( beep -- flag ) BEEP-CHECK BEEP>GATE + @ ;
: BEEP-SAMPLE { now beep | halfcycles -- normalized }
 now beep BEEP-TIME-CHECK
 beep BEEP-GATE@ 0= IF 0 EXIT THEN
 now beep BEEP>ORIGIN + @ - BEEP-HZ 2* NS-PER-SECOND TIME-SCALE-FLOOR TO halfcycles
 halfcycles 1 AND IF 1 ELSE -1 THEN ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
