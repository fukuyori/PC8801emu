INCLUDE ./../../src/palette.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PALETTE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE A /PALETTE ALLOT CREATE A-SAVED /PALETTE ALLOT
CREATE LEVELS 0 , 36 , 73 , 109 , 146 , 182 , 219 , 255 ,
: EXPECT3 { native -- rgb }
 native 8 / 8 MOD CELLS LEVELS + @ 65536 *
 native 64 / CELLS LEVELS + @ 256 * + native 8 MOD CELLS LEVELS + @ + ;
: TEST-LEVELS ( -- )
 8 0 DO I PAL-EXPAND3 I CELLS LEVELS + @ S" exact 3bit expansion table" CHECK LOOP
 512 0 DO I PAL-NATIVE-RGB I EXPECT3 S" all 512 RGB colors" CHECK LOOP ;
: TEST-ALL-WRITES { | old expected target -- }
 A PAL-INIT
 8 0 DO 256 0 DO 512 0 DO
  I A PAL>NATIVE + K CELLS + !
  I TO old J 128 AND IF 9 ELSE K THEN TO target
  old A PAL>NATIVE + target CELLS + !
  J K TRUE A PAL-WRITE
  J 64 AND IF old 64 MOD J 8 MOD 64 * + ELSE old 64 / 64 * J 64 MOD + THEN TO expected
  target A PAL-NATIVE@ expected S" all source bytes and old component values" CHECK
  target A PAL-COLOR@ expected EXPECT3 S" updated RGB from retained and new components" CHECK
 LOOP LOOP LOOP ;
: TEST-RESET-AND-MODE ( -- )
 A PAL-INIT $3F 0 TRUE A PAL-WRITE
 0 A PAL-COLOR@ $FF00FF S" analog BR write keeps initial green zero" CHECK
 $44 0 TRUE A PAL-WRITE 0 A PAL-COLOR@ $FF92FF S" green-only write retains BR" CHECK
 2 0 FALSE A PAL-WRITE 0 A PAL-COLOR@ $FF0000 S" digital write replaces all components" CHECK
 $41 0 TRUE A PAL-WRITE 0 A PAL-COLOR@ $FF2400 S" analog after digital keeps prior red" CHECK
 $BF 4 A PAL-ANALOG! 9 A PAL-COLOR@ $FF00FF S" bit7 routes BR to border" CHECK
 4 A PAL-COLOR@ $00FF00 S" border write leaves selected graphic slot" CHECK
 $7F A PAL-BACKGROUND! 9 A PAL-COLOR@ $FFFFFF S" port52 overrides display border only" CHECK
 $C2 7 A PAL-ANALOG! 9 A PAL-COLOR@ $FF49FF S" later green write restores retained border BR" CHECK
 A PAL-RESET 9 A PAL-COLOR@ 0 S" reset visible border black" CHECK
 9 A PAL-NATIVE@ $BF 63 AND 2 64 * + S" reset retains native border backing" CHECK
 $C0 0 A PAL-ANALOG! 9 A PAL-COLOR@ $FF00FF S" partial write after reset uses retained native BR" CHECK ;
: BAD-INDEX ( -- ) $80 8 A PAL-ANALOG! ;
: BAD-COMPONENT ( -- ) 8 PAL-EXPAND3 DROP ;
: BAD-NATIVE ( -- ) 512 PAL-NATIVE-RGB DROP ;
: TEST-ERRORS ( -- )
 A A-SAVED /PALETTE MOVE ['] BAD-INDEX CATCH PAL-ARGUMENT-ERROR S" index validated even border redirect" CHECK
 A /PALETTE A-SAVED /PALETTE COMPARE 0 S" invalid write preserves whole state" CHECK
 ['] BAD-COMPONENT CATCH PAL-ARGUMENT-ERROR S" component range" CHECK
 ['] BAD-NATIVE CATCH PAL-ARGUMENT-ERROR S" native range" CHECK ;
TEST-LEVELS TEST-ALL-WRITES TEST-RESET-AND-MODE TEST-ERRORS
TEST-END BYE
