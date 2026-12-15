\ YM2203 timer periods as integer input clocks. Independent MIT API.
\ Formulas verified against fixed ymfm 7c148285 update_timer/mode_write.
[UNDEFINED] PC88-TIME [IF] INCLUDE ./../time.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN-TIMER-TIME
ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME DEFINITIONS
-9100 CONSTANT OT-ARGUMENT-ERROR
: OT-SCALE-CHECK ( scale -- )
 DUP 2 = OVER 3 = OR SWAP 6 = OR 0= IF OT-ARGUMENT-ERROR THROW THEN ;
: OT-BYTE-CHECK ( byte -- ) 0 256 WITHIN 0= IF OT-ARGUMENT-ERROR THROW THEN ;
: OT-A-VALUE { high low -- value }
 high OT-BYTE-CHECK low OT-BYTE-CHECK high 2 LSHIFT low 3 AND OR ;
: OT-A-CLOCKS { value scale -- clocks }
 scale OT-SCALE-CHECK value 0 1024 WITHIN 0= IF OT-ARGUMENT-ERROR THROW THEN
 1024 value - 12 * scale * ;
: OT-B-CLOCKS { value scale fm-ticks first -- clocks }
 value OT-BYTE-CHECK scale OT-SCALE-CHECK fm-ticks TIME-NONNEGATIVE DROP
 256 value - 16 * first IF fm-ticks 15 AND - THEN 12 * scale * ;
: OT-DEADLINE { now duration -- due }
 now TIME-NONNEGATIVE DROP duration TIME-POSITIVE DROP
 now TIME-MAX duration - > IF TIME-RANGE-ERROR THROW THEN now duration + ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
