INCLUDE ./../../src/audio/fm-envelope.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE EG-A /FM ALLOT CREATE EG-B /FM ALLOT CREATE EG-SAVED /FM ALLOT
: EG-W ( value reg -- ) EG-A FM-WRITE ;
: EG-STAGE ( -- stage ) 0 0 EG-A FM-EG-STAGE@ ;
: EG-ATTEN ( -- atten ) 0 0 EG-A FM-EG-ATTEN@ ;
: EG-SETUP ( -- ) EG-A FM-RESET EG-B FM-RESET 240 128 EG-W ;
: EG-ON ( -- ) 16 40 EG-W EG-A FM-EG-PREPARE ;
: EG-OFF ( -- ) 0 40 EG-W EG-A FM-EG-PREPARE ;
: EG-TICKS ( n -- ) 0 ?DO EG-A FM-EG-CLOCK LOOP ;
: EG-SAME ( -- ) EG-A /FM EG-SAVED /FM COMPARE 0 S" rejection preserves full context" CHECK ;
: BAD-RATE ( -- ) 64 0 FM-EG-EFFECTIVE-RATE DROP ;
: BAD-COUNTER ( -- ) -1 FM-EG-NEXT-COUNTER DROP ;
: BAD-SSG-PREPARE ( -- ) EG-A FM-EG-PREPARE ;
: BAD-SSG-CLOCK ( -- ) EG-A FM-EG-CLOCK ;
: TEST-COUNTER ( -- )
 EG-SETUP
 1 EG-TICKS EG-A FM-EG-COUNTER@ 1 S" first x.2 tick" CHECK
 1 EG-TICKS EG-A FM-EG-COUNTER@ 2 S" second x.2 tick" CHECK
 1 EG-TICKS EG-A FM-EG-COUNTER@ 4 S" third tick advances integer EG count" CHECK
 4294967294 FM-EG-NEXT-COUNTER 0 S" uint32 divider counter overflow" CHECK
 EG-B FM-EG-COUNTER@ 0 S" caller counter independent" CHECK ;
: TEST-RATES ( -- )
 32 0 DO 0 I FM-EG-EFFECTIVE-RATE 0 S" raw zero ignores all keyscale" CHECK LOOP
 63 31 FM-EG-EFFECTIVE-RATE 63 S" effective rate clamps" CHECK
 EG-SETUP 34 164 EG-W 105 160 EG-W
 0 0 EG-A FM-EG-ATTACK-RATE@ 0 S" AR zero ignores actual keycode16" CHECK
 1 80 EG-W 0 0 EG-A FM-EG-ATTACK-RATE@ 4 S" KSR0 uses keycode shift3" CHECK
 193 80 EG-W 0 0 EG-A FM-EG-ATTACK-RATE@ 18 S" KSR3 uses full keycode" CHECK ;
: TEST-ZERO ( -- )
 EG-SETUP 0 80 EG-W 76543 0 0 EG-A FM-PHASE! EG-ON
 EG-STAGE FM-EG-ATTACK S" rising KEY starts attack" CHECK
 EG-ATTEN 1023 S" zero rate retains reset attenuation" CHECK
 0 0 EG-A FM-PHASE@ 0 S" rising KEY resets phase explicitly" CHECK
 10000 EG-TICKS EG-ATTEN 1023 S" zero rate never attacks in bounded trace" CHECK
 99 0 0 EG-A FM-PHASE! EG-A FM-EG-PREPARE
 0 0 EG-A FM-PHASE@ 99 S" held KEY does not retrigger phase" CHECK
 0 40 EG-W 16 40 EG-W EG-A FM-EG-PREPARE
 0 0 EG-A FM-PHASE@ 99 S" key writes before prepare coalesce to final level" CHECK
 EG-OFF EG-STAGE FM-EG-RELEASE S" falling KEY hands off release" CHECK
 EG-ON 0 0 EG-A FM-PHASE@ 0 S" off/on retriggers phase" CHECK ;
: TEST-FAST ( -- )
 EG-SETUP 30 80 EG-W EG-ON 30 EG-TICKS
 EG-ATTEN 0 S" AR30 reaches zero after ten EG cycles" CHECK
 EG-STAGE FM-EG-ATTACK S" transition deferred after reaching zero" CHECK
 2 EG-TICKS EG-STAGE FM-EG-ATTACK S" x.2 non-EG ticks do not transition" CHECK
 1 EG-TICKS EG-STAGE FM-EG-DECAY S" next EG cycle hands off decay" CHECK
 EG-SETUP 31 80 EG-W EG-ON
 EG-ATTEN 0 S" rate62 instant maximum level" CHECK
 EG-STAGE FM-EG-ATTACK S" instant keyon remains attack until EG boundary" CHECK
 3 EG-TICKS EG-STAGE FM-EG-DECAY S" instant attack hands off decay" CHECK
 EG-SETUP 0 128 EG-W 31 80 EG-W EG-ON 3 EG-TICKS
 EG-STAGE FM-EG-SUSTAIN S" SL0 skips decay at same boundary" CHECK ;
: TEST-CHANGES ( -- )
 EG-SETUP 20 80 EG-W EG-ON 200 EG-TICKS EG-ATTEN { saved -- }
 saved 0> saved 1023 < AND TRUE S" glitch test starts from progressed nonzero attenuation" CHECK
 31 80 EG-W 100 EG-TICKS EG-ATTEN saved S" rate62 changed during attack does not force or increment attenuation" CHECK
 123 0 0 EG-A FM-PHASE! EG-A FM-EG-PREPARE
 0 0 EG-A FM-PHASE@ 123 S" prepare of held KEY does not reset phase" CHECK
 EG-OFF EG-ATTEN saved S" keyoff preserves attenuation for release" CHECK
 20 80 EG-W EG-ON EG-ATTEN saved S" retrigger preserves current attenuation" CHECK
 0 0 EG-A FM-PHASE@ 0 S" retrigger resets phase" CHECK
 0 0 EG-B FM-EG-ATTEN@ 1023 S" other context attenuation untouched" CHECK
 EG-A EG-SAVED /FM MOVE
 ['] BAD-RATE CATCH FM-EG-ARGUMENT-ERROR S" invalid rate" CHECK EG-SAME
 ['] BAD-COUNTER CATCH FM-EG-ARGUMENT-ERROR S" invalid counter" CHECK EG-SAME
 8 158 EG-W EG-A EG-SAVED /FM MOVE
 ['] BAD-SSG-PREPARE CATCH 0 S" SSG prepare accepted" CHECK
 EG-A FM-EG-COUNTER@ EG-SAVED FM-EG-COUNTER + @ S" prepare preserves clock counter" CHECK
 ['] BAD-SSG-CLOCK CATCH 0 S" SSG clock accepted" CHECK
 EG-A FM-EG-COUNTER@ EG-SAVED FM-EG-COUNTER + @ FM-EG-NEXT-COUNTER S" accepted SSG clock advances counter" CHECK ;
TEST-COUNTER TEST-RATES TEST-ZERO TEST-FAST TEST-CHANGES
TEST-END BYE
