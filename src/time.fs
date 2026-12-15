\ Integer virtual time. New Forth code, MIT; see LICENSE.
BASE @ DECIMAL
VOCABULARY PC88-TIME
ALSO PC88-TIME DEFINITIONS
1000000000 CONSTANT NS-PER-SECOND
3993600 CONSTANT MAIN-HZ
4000000 CONSTANT SUB-HZ
9223372036854775807 CONSTANT TIME-MAX
-8840 CONSTANT TIME-RANGE-ERROR
: TIME-NONNEGATIVE ( n -- n ) DUP 0< IF TIME-RANGE-ERROR THROW THEN ;
: TIME-POSITIVE ( n -- n ) DUP 0<= IF TIME-RANGE-ERROR THROW THEN ;
\ The double product must be divided before narrowing to a signed cell.
: TIME-SCALE/MOD { value multiplier divisor | low high remainder quotient -- remainder quotient }
 value TIME-NONNEGATIVE DROP multiplier TIME-POSITIVE DROP divisor TIME-POSITIVE DROP
 value multiplier UM* TO high TO low
 high divisor U< 0= IF TIME-RANGE-ERROR THROW THEN
 low high divisor UM/MOD TO quotient TO remainder
 quotient TIME-NONNEGATIVE DROP remainder quotient ;
: TIME-SCALE-FLOOR ( value multiplier divisor -- quotient ) TIME-SCALE/MOD NIP ;
: TIME-SCALE-CEIL ( value multiplier divisor -- quotient )
 TIME-SCALE/MOD { remainder quotient -- }
 remainder IF
  quotient TIME-MAX = IF TIME-RANGE-ERROR THROW THEN quotient 1+
 ELSE quotient THEN ;
: T>NS ( tstates hz -- ns ) NS-PER-SECOND SWAP TIME-SCALE-FLOOR ;
: NS>T-CEIL ( ns hz -- tstates ) NS-PER-SECOND TIME-SCALE-CEIL ;
: PERIOD-NS ( index frequency -- ns ) T>NS ;
PREVIOUS DEFINITIONS
BASE !
