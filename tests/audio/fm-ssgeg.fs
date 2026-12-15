INCLUDE ./../../src/audio/fm-channel.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE SSE /FM ALLOT CREATE SSE-OTHER /FM ALLOT CREATE SSE-SAVED /FM ALLOT
: SSE-W ( byte reg -- ) SSE FM-WRITE ;
: SSE-SETUP { mode -- }
 SSE FM-RESET SSE-OTHER FM-RESET
 34 164 SSE-W 105 160 SSE-W 1 48 SSE-W 31 80 SSE-W 15 128 SSE-W
 mode 8 OR 144 SSE-W 16 40 SSE-W SSE FM-EG-PREPARE ;
: TEST-KEYS { | mode inverted -- }
 8 0 DO I TO mode mode SSE-SETUP mode 4 AND 0<> 1 AND TO inverted
  0 0 SSE FM-EG-KEY@ 1 S" key-on applied" CHECK
  0 0 SSE FM-OPERATOR FM-OP-EG-INVERT + @ inverted S" key-on initializes inversion" CHECK
  0 0 SSE FM-EG-ATTEN@ 0 S" fast key-on attack attenuation" CHECK
  0 0 SSE FM-PHASE@ 0 S" key-on resets phase" CHECK
  200 0 0 SSE FM-OPERATOR FM-OP-EG-ATTEN + !
  3 0 0 SSE FM-OPERATOR FM-OP-EG-STAGE + !
  777 0 0 SSE FM-PHASE! 0 40 SSE-W SSE FM-EG-PREPARE
  0 0 SSE FM-EG-ATTEN@ inverted IF 312 ELSE 200 THEN S" key-off converts inverted raw attenuation" CHECK
  0 0 SSE FM-OPERATOR FM-OP-EG-INVERT + @ 0 S" key-off clears inversion" CHECK
  0 0 SSE FM-EG-STAGE@ FM-EG-RELEASE S" key-off enters release" CHECK
  0 0 SSE FM-PHASE@ 777 S" key-off preserves phase" CHECK
  0 0 SSE-OTHER FM-EG-ATTEN@ 1023 S" separate context unchanged" CHECK
 LOOP ;
: TEST-RESTARTS { | mode phase -- }
 4 0 DO I 2 * TO mode mode SSE-SETUP
  512 0 0 SSE FM-OPERATOR FM-OP-EG-ATTEN + !
  3 0 0 SSE FM-OPERATOR FM-OP-EG-STAGE + !
  1234 0 0 SSE FM-PHASE!
  mode 2 AND IF 1234 ELSE 0 THEN TO phase
  SSE FM-EG-CLOCK
  0 0 SSE FM-EG-STAGE@ FM-EG-ATTACK S" continuous envelope restarts attack before divider tick" CHECK
  0 0 SSE FM-EG-ATTEN@ 0 S" fast restart goes to attenuation zero" CHECK
  0 0 SSE FM-PHASE@ phase S" only nonalternating restart clears phase" CHECK
  0 0 SSE FM-OPERATOR FM-OP-EG-INVERT + @ mode 4 AND 0<> 1 AND mode 2 AND 0<> 1 AND XOR S" restart retains toggled polarity" CHECK
 LOOP ;
: TEST-OUTPUT ( -- )
 4 SSE-SETUP
  100 0 0 SSE FM-OPERATOR FM-OP-EG-ATTEN + !
  0 0 SSE FM-OPERATOR-ATTEN@ 412 S" output uses inverted attenuation" CHECK
  1 64 SSE-W 0 0 SSE FM-OPERATOR-ATTEN@ 420 S" TL added after inversion" CHECK
  SSE SSE-SAVED /FM MOVE
  0 0 SSE FM-OPERATOR-OUTPUT DROP
  SSE /FM SSE-SAVED /FM COMPARE 0 S" output getter is pure" CHECK
  0 144 SSE-W SSE FM-EG-CLOCK
  0 0 SSE FM-OPERATOR FM-OP-EG-INVERT + @ 0 S" disabled mode clears inversion at clock" CHECK ;
TEST-KEYS TEST-RESTARTS TEST-OUTPUT TEST-END BYE
