INCLUDE ./../../src/audio/fm-envelope.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE SG /FM ALLOT CREATE SG-SAVED /FM ALLOT
: SG-INJECT { mode stage attenuation inverted -- }
 SG FM-RESET mode 144 SG FM-WRITE
 stage 0 0 SG FM-OPERATOR FM-OP-EG-STAGE + !
 attenuation 0 0 SG FM-OPERATOR FM-OP-EG-ATTEN + !
 inverted 0 0 SG FM-OPERATOR FM-OP-EG-INVERT + !
 123456 0 0 SG FM-PHASE! ;
: TEST-ATTENUATION ( -- )
 1024 0 DO 2 0 DO
  8 3 J I SG-INJECT
  0 0 SG FM-SSG-ATTEN@ I IF 512 J - 1023 AND ELSE J THEN S" inverted effective attenuation" CHECK
 LOOP LOOP ;
: TEST-LINEAR ( -- )
 1024 0 DO 17 0 DO
  J I FALSE FM-SSG-LINEAR J I + 1023 MIN S" normal increment preserved" CHECK
  J I TRUE FM-SSG-LINEAR J 512 < IF J I 4 * + 1023 MIN ELSE J THEN S" enabled linear increase only below halfpoint" CHECK
 LOOP LOOP ;
: TEST-CYCLES { | mode stage inverted restart expected-invert -- }
 16 0 DO I TO mode
  4 0 DO I 1+ TO stage
   2 0 DO I TO inverted
    mode stage 512 inverted SG-INJECT
    0 0 SG FM-SSG-CYCLE TO restart
    mode 8 AND IF
     mode 1 AND IF mode 4 AND 0<> mode 2 AND 0<> XOR 1 AND
     ELSE inverted mode 2 AND 0<> 1 AND XOR THEN
    ELSE 0 THEN TO expected-invert
    0 0 SG FM-OPERATOR FM-OP-EG-INVERT + @ expected-invert S" hold or alternate inversion" CHECK
    restart mode 8 AND mode 1 AND 0= AND stage 2 = stage 3 = OR AND 0<> S" continuous cycles return restart request" CHECK
    mode 8 AND mode 1 AND 0= AND mode 2 AND 0= AND
    IF 0 ELSE 123456 THEN 0 0 SG FM-PHASE@ SWAP S" only continuous nonalternate resets phase" CHECK
    mode stage 511 inverted SG-INJECT
    0 0 SG FM-SSG-CYCLE FALSE S" below halfpoint no cycle" CHECK
    0 0 SG FM-EG-ATTEN@ 511 S" below halfpoint attenuation preserved" CHECK
   LOOP
  LOOP
 LOOP ;
: BAD-INCREMENT ( -- ) 0 17 TRUE FM-SSG-LINEAR DROP ;
: BAD-ATTEN ( -- ) 1024 0 TRUE FM-SSG-LINEAR DROP ;
: SG-CLOCK ( -- ) SG FM-EG-CLOCK ;
: TEST-ERRORS ( -- )
 ['] BAD-INCREMENT CATCH FM-EG-ARGUMENT-ERROR S" increment range" CHECK
 ['] BAD-ATTEN CATCH FM-EG-ARGUMENT-ERROR S" attenuation range" CHECK
 8 3 511 0 SG-INJECT SG SG-SAVED /FM MOVE
 ['] SG-CLOCK CATCH FM-EG-UNSUPPORTED-ERROR S" runtime remains explicitly unsupported until integration" CHECK
 SG /FM SG-SAVED /FM COMPARE 0 S" rejected clock keeps helper state" CHECK ;
TEST-ATTENUATION TEST-LINEAR TEST-CYCLES TEST-ERRORS
TEST-END BYE
