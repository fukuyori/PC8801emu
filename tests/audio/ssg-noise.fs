INCLUDE ./../../src/audio/ssg-noise.fs
INCLUDE ./../support/assert.fs
ALSO PC88-SSG ALSO PC88-SSG-NOISE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE N-REGS 16 ALLOT CREATE N-CTX /SSG-NOISE ALLOT
CREATE N-OTHER /SSG-NOISE ALLOT CREATE N-SAVED /SSG-NOISE ALLOT
: N-FRESH ( -- ) N-REGS 16 ERASE N-REGS N-CTX SSG-NOISE-INIT N-REGS N-OTHER SSG-NOISE-INIT ;
: TEST-PERIODS { | count state -- }
 256 0 DO
  N-FRESH I N-REGS 6 + C! 0 TO count 1 TO state
  N-CTX SSG-NOISE-PERIOD@ I 31 AND S" period masks high bits" CHECK
  512 0 DO
   count 1+ TO count
   count J 31 AND 1 MAX 2 * = IF
    state 2 / state 1 AND state 8 / 1 AND XOR 65536 * + TO state
    0 TO count
   THEN
   N-CTX SSG-NOISE-CLOCK
   N-CTX SSG-NOISE-COUNT@ count S" independent interval counter" CHECK
   N-CTX SSG-NOISE-STATE@ state S" independent XOR taps and shift" CHECK
   N-CTX SSG-NOISE-BIT@ state 1 AND S" current bit" CHECK
  LOOP
  N-OTHER SSG-NOISE-STATE@ 1 S" independent context" CHECK
 LOOP ;
: TEST-LFSR { | state -- }
 N-FRESH 1 TO state
 131071 0 DO
  state 2 / state 1 AND state 8 / 1 AND XOR 65536 * + TO state
  N-CTX SSG-NOISE-CLOCK N-CTX SSG-NOISE-CLOCK
  N-CTX SSG-NOISE-STATE@ state S" full nonzero 17bit LFSR sequence" CHECK
  I 131070 <> IF state 1 <> TRUE S" no shorter repeat" CHECK THEN
 LOOP state 1 S" LFSR returns after 131071 updates" CHECK ;
: TEST-CHANGE ( -- )
 N-FRESH 31 N-REGS 6 + C! 30 0 DO N-CTX SSG-NOISE-CLOCK LOOP
 1 N-REGS 6 + C! N-CTX SSG-NOISE-COUNT@ 30 S" write preserves count" CHECK
 N-CTX SSG-NOISE-CLOCK N-CTX SSG-NOISE-COUNT@ 0 S" shortened period expires next tick" CHECK
 N-CTX SSG-NOISE-STATE@ 65536 S" shortened period advances once" CHECK
 0 N-REGS 6 + C! N-CTX SSG-NOISE-CLOCK
 N-CTX SSG-NOISE-COUNT@ 1 S" zero period cannot expire first tick" CHECK
 N-CTX SSG-NOISE-CLOCK N-CTX SSG-NOISE-COUNT@ 0 S" zero period second tick" CHECK
 29 N-REGS 6 + C! N-CTX SSG-NOISE-RESET
 N-CTX SSG-NOISE-COUNT@ 0 S" reset count" CHECK
 N-CTX SSG-NOISE-STATE@ 1 S" reset seed" CHECK
 N-CTX SSG-NOISE-PERIOD@ 29 S" reset preserves raw regs" CHECK ;
: N-BAD-CLOCK ( -- ) 0 SSG-NOISE-CLOCK ;
: N-BAD-INIT ( -- ) 0 N-CTX SSG-NOISE-INIT ;
: TEST-ERRORS ( -- )
 N-CTX N-SAVED /SSG-NOISE MOVE
 ['] N-BAD-CLOCK CATCH SSG-STATE-ERROR S" null clock" CHECK
 ['] N-BAD-INIT CATCH SSG-STATE-ERROR S" null registers prechecked" CHECK
 N-CTX /SSG-NOISE N-SAVED /SSG-NOISE COMPARE 0 S" failed init preserves context" CHECK ;
TEST-PERIODS TEST-LFSR TEST-CHANGE TEST-ERRORS
TEST-END BYE
