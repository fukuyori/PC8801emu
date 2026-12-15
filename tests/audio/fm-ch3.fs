INCLUDE ./../../src/audio/fm-channel.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE C3-A /FM ALLOT CREATE C3-SAVED /FM ALLOT
: C3-W ( value reg -- ) C3-A FM-WRITE ;
: C3-PAIR { packed low -- } packed 8 RSHIFT low 4 OR C3-W packed 255 AND low C3-W ;
: C3-TICK ( -- ) C3-A FM-CHANNEL-CLOCK C3-A FM-CHANNEL-CAPTURE-ALL ;
: C3-SAME ( -- ) C3-A /FM C3-SAVED /FM COMPARE 0 S" unsupported mode leaves complete context unchanged" CHECK ;
: C3-CSM-CLOCK ( -- ) C3-A FM-CHANNEL-CLOCK ;
: C3-CSM-SAMPLE ( -- ) 2 C3-A FM-CHANNEL-SAMPLE DROP ;
: C3-SETUP ( -- )
 C3-A FM-RESET 8809 169 C3-PAIR 9001 170 C3-PAIR 9213 168 C3-PAIR 8571 162 C3-PAIR
 4 0 DO 1 48 2 I FM-OP-OFFSET + C3-W 31 80 2 I FM-OP-OFFSET + C3-W 15 128 2 I FM-OP-OFFSET + C3-W LOOP
 7 178 C3-W 242 40 C3-W ;
: C3-MODE-KEEPS-STATE { mode -- }
 C3-A C3-SAVED /FM MOVE mode C3-SAVED 39 + C! 7 C3-SAVED FM-MODIFIED + ! mode 39 C3-W C3-SAME ;
: TEST-SELECT ( -- )
 C3-SETUP
 4 0 DO 2 I C3-A FM-PHASE-STEP@ 3032 S" normal CH3 shares normal frequency" CHECK LOOP
 64 C3-MODE-KEEPS-STATE
 2 0 C3-A FM-PHASE-STEP@ 4936 S" special O1 A9 AD" CHECK
 2 1 C3-A FM-PHASE-STEP@ 6472 S" special O2 AA AE" CHECK
 2 2 C3-A FM-PHASE-STEP@ 8168 S" special O3 A8 AC" CHECK
 2 3 C3-A FM-PHASE-STEP@ 3032 S" special O4 A2 A6" CHECK
 C3-TICK
 192 C3-MODE-KEEPS-STATE
 2 0 C3-A FM-PHASE-STEP@ 4936 S" C0 is special frequency without CSM" CHECK
 4 0 DO 2 I C3-A FM-EG-KEY@ 1 S" mode changes preserve all applied normal keys" CHECK LOOP
 0 C3-MODE-KEEPS-STATE
 4 0 DO 2 I C3-A FM-PHASE-STEP@ 3032 S" special back to normal does not reset phase" CHECK LOOP ;
: TEST-LATCHES ( -- )
 C3-SETUP 64 39 C3-W C3-TICK
 63 173 C3-W 2 0 C3-A FM-OP-FREQ@ 8809 S" special high alone not effective" CHECK
 34 170 C3-W 2 1 C3-A FM-OP-FREQ@ 16162 S" special high shared with other logical operator low write" CHECK
 2 0 C3-A FM-OP-FREQ@ 8809 S" high latch write did not apply O1 pair" CHECK
 17 164 C3-W 65 162 C3-W 2 3 C3-A FM-OP-FREQ@ 4417 S" normal high shared across channels into CH3 O4" CHECK
 2 1 C3-A FM-OP-FREQ@ 16162 S" normal write preserves committed special frequency" CHECK
 35 170 C3-W 2 1 C3-A FM-OP-FREQ@ 16163 S" special latch survives intervening normal high write" CHECK
 66 162 C3-W 2 3 C3-A FM-OP-FREQ@ 4418 S" normal latch survives special low write" CHECK
 4 0 DO 2 I C3-A FM-EG-KEY@ 1 S" frequency writes preserve normal key flags" CHECK LOOP ;
: TEST-KEY-BOUNDARY ( -- )
 C3-SETUP 64 39 C3-W 3 0 DO C3-TICK LOOP
 178 40 C3-W C3-A FM-EG-PREPARE
 2 2 C3-A FM-EG-KEY@ 0 S" KEY bit6 only releases O3" CHECK
 2 0 C3-A FM-EG-KEY@ 1 S" O1 key held" CHECK
 2 1 C3-A FM-EG-KEY@ 1 S" O2 key held" CHECK
 2 3 C3-A FM-EG-KEY@ 1 S" O4 key held" CHECK
 192 39 C3-W 242 40 C3-W C3-A FM-EG-PREPARE
 2 2 C3-A FM-PHASE@ 0 S" O3 rising key resets only its phase" CHECK
 2 0 C3-A FM-PHASE@ 14808 S" O1 phase preserved by other-slot retrigger" CHECK
 2 1 C3-A FM-PHASE@ 19416 S" O2 phase preserved by other-slot retrigger" CHECK
 2 3 C3-A FM-PHASE@ 9096 S" O4 phase preserved by other-slot retrigger" CHECK
 128 39 C3-W C3-A C3-SAVED /FM MOVE
 ['] C3-CSM-CLOCK CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" CSM80 still pending2589" CHECK C3-SAME
 ['] C3-CSM-SAMPLE CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" CSM sample refused without mutation" CHECK C3-SAME ;
TEST-SELECT TEST-LATCHES TEST-KEY-BOUNDARY
TEST-END BYE
