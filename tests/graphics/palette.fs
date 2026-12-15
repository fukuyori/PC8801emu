INCLUDE ./../../src/palette.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PALETTE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE P-PREFIX $1234 , CREATE P /PALETTE ALLOT $5678 ,
CREATE Q /PALETTE ALLOT CREATE SAVED /PALETTE ALLOT
: RGB-EXPECTED { value -- rgb }
 value 2 / 2 MOD 255 * 65536 * value 4 / 2 MOD 255 * 256 * + value 2 MOD 255 * + ;
: TEST-DIGITAL ( -- )
 P PAL-INIT Q PAL-INIT
 8 0 DO I P PAL-COLOR@ I RGB-EXPECTED S" cold BRG color index" CHECK
 I 16 + P PAL-TOKEN@ I RGB-EXPECTED S" fixed text palette" CHECK LOOP
 P PAL-LAYERS@ 14 S" synthetic raw mask matches cold all-planes-masked state" CHECK
 P PAL-PLANES@ 0 S" cold logical plane mask is zero" CHECK
 P PAL-TEXT-ENABLED? TRUE S" cold text is enabled" CHECK
 8 0 DO 256 0 DO I J P PAL-DIGITAL!
  J P PAL-COLOR@ I RGB-EXPECTED S" all digital data bytes and palette slots" CHECK
  J P PAL-NATIVE@ I 2 MOD 7 * I 2 / 2 MOD 56 * + I 4 / 2 MOD 448 * +
  S" component backing BRG9 is separate from RGB" CHECK
  J 16 + P PAL-TOKEN@ J RGB-EXPECTED S" graphic update preserves text palette" CHECK
 LOOP LOOP
 8 0 DO I Q PAL-COLOR@ I RGB-EXPECTED S" independent context colors" CHECK LOOP ;
: BACKGROUND-EXPECTED { value shift -- rgb }
 value shift RSHIFT TO value
 value 4 / 2 MOD 255 * 65536 * value 2 / 2 MOD 255 * 256 * + value 2 MOD 255 * + ;
: TEST-BACKGROUND ( -- )
 P PAL-INIT
 256 0 DO I P PAL-BACKGROUND!
  8 P PAL-COLOR@ I 4 BACKGROUND-EXPECTED S" background upper RGB bits" CHECK
  9 P PAL-COLOR@ I 0 BACKGROUND-EXPECTED S" border lower RGB bits" CHECK
  8 P PAL-NATIVE@ 0 S" background write does not change analog backing" CHECK
  9 P PAL-NATIVE@ 0 S" border write does not change analog backing" CHECK
  0 P PAL-COLOR@ 0 S" background independent of graphic zero" CHECK
 LOOP ;
: TEST-LAYERS ( -- )
 256 0 DO I P PAL-LAYERS! P PAL-LAYERS@ I S" full raw53 latch" CHECK
 P PAL-PLANES@ 7 I 2 / 8 MOD - S" active-low three-plane bits" CHECK
 P PAL-TEXT-ENABLED? I 2 MOD 0= S" active-low text bit" CHECK LOOP
 P PAL-RESET 8 0 DO I P PAL-COLOR@ I RGB-EXPECTED S" reset restores all graphic colors" CHECK LOOP
 8 P PAL-COLOR@ 0 S" reset background black" CHECK 9 P PAL-COLOR@ 0 S" reset border black" CHECK
 P-PREFIX @ $1234 S" leading guard" CHECK P /PALETTE + @ $5678 S" trailing guard" CHECK ;
: TEST-DOMAINS ( -- )
 P PAL-INIT 7 0 P PAL-DIGITAL!
 0 P PAL-TOKEN@ $FFFFFF S" graphic zero may be white" CHECK
 16 P PAL-TOKEN@ 0 S" opaque text zero remains black" CHECK
 $10 P PAL-BACKGROUND!
 8 P PAL-TOKEN@ 255 S" mono background may be blue" CHECK
 0 P PAL-TOKEN@ $FFFFFF S" mono background does not change graphic zero" CHECK
 23 P PAL-TOKEN@ $FFFFFF S" fixed white independent of graphic palette" CHECK ;
: BAD-INDEX ( -- ) 1 8 P PAL-DIGITAL! ;
: BAD-TOKEN ( -- ) 10 P PAL-TOKEN@ DROP ;
: BAD-NEGATIVE ( -- ) -1 P PAL-COLOR@ DROP ;
: BAD-NULL ( -- ) 0 PAL-RESET ;
: TEST-ERRORS ( -- )
 P SAVED /PALETTE MOVE ['] BAD-INDEX CATCH PAL-ARGUMENT-ERROR S" bad slot" CHECK
 P /PALETTE SAVED /PALETTE COMPARE 0 S" bad slot preserves whole palette" CHECK
 ['] BAD-TOKEN CATCH PAL-ARGUMENT-ERROR S" reserved token rejected" CHECK
 ['] BAD-NEGATIVE CATCH PAL-ARGUMENT-ERROR S" negative index rejected" CHECK
 ['] BAD-NULL CATCH PAL-STATE-ERROR S" null context rejected" CHECK ;
TEST-DIGITAL TEST-BACKGROUND TEST-LAYERS TEST-DOMAINS TEST-ERRORS
TEST-END BYE
