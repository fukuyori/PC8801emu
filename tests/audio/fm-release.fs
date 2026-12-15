INCLUDE ./../../src/audio/fm-envelope.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE RL-A /FM ALLOT CREATE RL-B /FM ALLOT
: RL-W ( value reg -- ) RL-A FM-WRITE ;
: RL-PREPARE ( -- ) RL-A FM-EG-PREPARE ;
: RL-TICKS ( n -- ) 0 ?DO RL-PREPARE RL-A FM-EG-CLOCK LOOP ;
: RL-ATTEN ( -- attenuation ) 0 0 RL-A FM-EG-ATTEN@ ;
: RL-STAGE ( -- stage ) 0 0 RL-A FM-EG-STAGE@ ;
: RL-SETUP { rr -- }
 RL-A FM-RESET RL-B FM-RESET 31 80 RL-W rr 128 RL-W
 16 40 RL-W RL-PREPARE 0 40 RL-W RL-PREPARE ;
: TEST-RR ( -- )
 0 RL-SETUP
 16 0 DO I 128 RL-W 0 0 RL-A FM-EG-RELEASE-RATE@ I 4 * 2 + S" all raw RR have plus2" CHECK LOOP
 34 164 RL-W 105 160 RL-W 192 80 RL-W
 0 128 RL-W 0 0 RL-A FM-EG-RELEASE-RATE@ 18 S" RR0 still adds keycode16" CHECK
 15 128 RL-W 0 0 RL-A FM-EG-RELEASE-RATE@ 63 S" RR keyscale clamps63" CHECK ;
: TEST-LOWEST ( -- )
 0 RL-SETUP RL-STAGE FM-EG-RELEASE S" KEYOFF from instant attack enters release" CHECK
 RL-ATTEN 0 S" release starts at current attenuation" CHECK
 6143 RL-TICKS RL-ATTEN 0 S" RR0 waits for first increment slot" CHECK
 1 RL-TICKS RL-ATTEN 1 S" RR0 has nonzero release progression" CHECK
 0 0 RL-B FM-EG-ATTEN@ 1023 S" other caller context untouched" CHECK ;
: TEST-SATURATE ( -- )
 15 RL-SETUP 384 RL-TICKS
 RL-ATTEN 1023 S" RR15 reaches terminal attenuation" CHECK
 RL-STAGE FM-EG-RELEASE S" terminal keeps release stage" CHECK
 10000 RL-TICKS RL-ATTEN 1023 S" terminal saturates without wrapping" CHECK ;
: TEST-KEYS ( -- )
 15 RL-SETUP 6 RL-TICKS RL-ATTEN 16 S" release progresses before retrigger" CHECK
 123456 0 0 RL-A FM-PHASE! 0 40 RL-W RL-PREPARE
 0 0 RL-A FM-PHASE@ 123456 S" repeated KEYOFF does not reset phase" CHECK
 20 80 RL-W 16 40 RL-W RL-PREPARE
 RL-ATTEN 16 S" retrigger nonmaximum AR preserves attenuation" CHECK
 RL-STAGE FM-EG-ATTACK S" retrigger starts attack" CHECK
 0 0 RL-A FM-PHASE@ 0 S" retrigger resets phase" CHECK
 76543 0 0 RL-A FM-PHASE! 16 40 RL-W RL-PREPARE
 0 0 RL-A FM-PHASE@ 76543 S" held repeated KEYON does not reset phase" CHECK
 0 40 RL-W 16 40 RL-W RL-PREPARE
 0 0 RL-A FM-PHASE@ 76543 S" OFF ON before prepare coalesces" CHECK
 0 40 RL-W RL-PREPARE 0 0 RL-A FM-PHASE@ 76543 S" falling edge leaves phase" CHECK
 31 80 RL-W 16 40 RL-W RL-PREPARE RL-ATTEN 0 S" maximum AR retrigger immediately reaches zero" CHECK ;
: RL-ONE-KEY { ch slot -- }
 1 slot 4 + LSHIFT ch OR 40 RL-W RL-PREPARE
 4 0 DO ch I RL-A FM-EG-KEY@ 0<> ch I RL-A FM-KEY@ S" all channel slot applied key follows normal mask" CHECK LOOP ;
: TEST-KEYOFF-STAGES ( -- )
 15 RL-SETUP 31 128 RL-W 31 96 RL-W 16 40 RL-W RL-PREPARE 3 RL-TICKS
 RL-STAGE FM-EG-DECAY S" fixture enters decay before keyoff" CHECK
 0 40 RL-W RL-PREPARE RL-STAGE FM-EG-RELEASE S" decay keyoff starts release" CHECK
 RL-ATTEN 8 S" decay keyoff preserves current attenuation" CHECK
 15 128 RL-W 31 112 RL-W 16 40 RL-W RL-PREPARE 3 RL-TICKS
 RL-STAGE FM-EG-SUSTAIN S" fixture enters sustain before keyoff" CHECK
 0 40 RL-W RL-PREPARE RL-STAGE FM-EG-RELEASE S" sustain keyoff starts release" CHECK
 RL-ATTEN 8 S" sustain keyoff preserves current attenuation" CHECK ;
: TEST-ALL12 ( -- )
 RL-A FM-RESET
 3 0 DO 4 0 DO 31 80 J I FM-OP-OFFSET + RL-W
  1000 J 4 * I + + J I RL-A FM-PHASE!
 LOOP LOOP
 3 0 DO 4 0 DO J I RL-ONE-KEY LOOP LOOP
 3 0 DO 4 0 DO
 J I RL-A FM-EG-KEY@ I 3 = 1 AND S" final single-slot key masks on all channels" CHECK
 J I RL-A FM-PHASE@ 0 S" every slot was reset by its rising edge" CHECK
 LOOP LOOP
 243 40 RL-W RL-PREPARE 2 3 RL-A FM-EG-KEY@ 1 S" invalid channel leaves all operator keys" CHECK
 20 40 RL-W RL-PREPARE 0 0 RL-A FM-EG-KEY@ 1 S" OPNA bank bit ignored for YM2203" CHECK ;
TEST-RR TEST-LOWEST TEST-SATURATE TEST-KEYS TEST-KEYOFF-STAGES TEST-ALL12
TEST-END BYE
