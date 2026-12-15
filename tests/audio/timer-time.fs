INCLUDE ./../../src/audio/timer-time.fs
INCLUDE ./../support/assert.fs
ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE SCALES 2 , 3 , 6 ,
: TEST-A ( -- )
 3 0 DO 1024 0 DO
  I J CELLS SCALES + @ OT-A-CLOCKS
  12288 I 12 * - J CELLS SCALES + @ * S" every A period and prescaler" CHECK
 LOOP LOOP
 256 0 DO 256 0 DO J I OT-A-VALUE J 4 * I 4 MOD + S" full raw A high/low decode" CHECK LOOP LOOP ;
: B-CASE { value scale phase -- }
 value scale phase TRUE OT-B-CLOCKS
 4096 value 16 * - phase 16 MOD - scale * 12 * S" B first period shortened by free-running phase" CHECK
 value scale phase FALSE OT-B-CLOCKS
 4096 value 16 * - scale * 12 * S" B reload ignores initial phase" CHECK ;
: TEST-B ( -- )
 256 0 DO 3 0 DO 32 0 DO K J CELLS SCALES + @ I B-CASE LOOP LOOP LOOP
 255 6 TIME-MAX TRUE OT-B-CLOCKS 72 S" B minimum first duration one FM tick" CHECK
 255 6 TIME-MAX FALSE OT-B-CLOCKS 1152 S" B minimum reload sixteen ticks" CHECK ;
: BAD-A ( -- ) 1024 6 OT-A-CLOCKS DROP ;
: BAD-LOW ( -- ) 0 256 OT-A-VALUE DROP ;
: BAD-SCALE ( -- ) 0 4 OT-A-CLOCKS DROP ;
: BAD-B ( -- ) -1 6 0 TRUE OT-B-CLOCKS DROP ;
: BAD-PHASE ( -- ) 1 6 -1 TRUE OT-B-CLOCKS DROP ;
: BAD-DEADLINE ( -- ) TIME-MAX 1 OT-DEADLINE DROP ;
: BAD-ZERO ( -- ) 0 0 OT-DEADLINE DROP ;
: TEST-BOUNDARIES ( -- )
 0 72 OT-DEADLINE 72 S" deadline from zero" CHECK
 TIME-MAX 72 - 72 OT-DEADLINE TIME-MAX S" maximum representable deadline" CHECK
 ['] BAD-A CATCH OT-ARGUMENT-ERROR S" A range" CHECK
 ['] BAD-LOW CATCH OT-ARGUMENT-ERROR S" raw byte range" CHECK
 ['] BAD-SCALE CATCH OT-ARGUMENT-ERROR S" only hardware scale settings" CHECK
 ['] BAD-B CATCH OT-ARGUMENT-ERROR S" B range" CHECK
 ['] BAD-PHASE CATCH TIME-RANGE-ERROR S" negative FM phase rejected" CHECK
 ['] BAD-DEADLINE CATCH TIME-RANGE-ERROR S" absolute overflow rejected" CHECK
 ['] BAD-ZERO CATCH TIME-RANGE-ERROR S" no zero-duration timer" CHECK ;
TEST-A TEST-B TEST-BOUNDARIES TEST-END BYE
