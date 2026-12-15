INCLUDE ./../../src/audio/fm-phase.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE PH-A /FM ALLOT CREATE PH-B /FM ALLOT CREATE PH-SAVED /FM ALLOT
PH-A FM-RESET PH-B FM-RESET
: PH-W ( value reg -- ) PH-A FM-WRITE ;
: BAD-PHASE ( -- ) -1 0 0 PH-A FM-PHASE! ;
: LARGE-PHASE ( -- ) 4294967296 0 0 PH-A FM-PHASE! ;
: BAD-FREQ ( -- ) 16384 0 1 FM-FREQ-STEP DROP ;
: BAD-DT ( -- ) 0 8 1 FM-FREQ-STEP DROP ;
: BAD-MUL ( -- ) 0 0 -1 FM-FREQ-STEP DROP ;
: PH-SAME ( -- ) PH-A /FM PH-SAVED /FM COMPARE 0 S" rejected operation preserves context" CHECK ;
: PH-FREQ { packed high low -- } packed 8 RSHIFT high PH-W packed 255 AND low PH-W ;
: TEST-FIXTURES ( -- )
 8809 0 1 FM-FREQ-STEP 4936 S" CH3 O1 fixture" CHECK
 9001 0 1 FM-FREQ-STEP 6472 S" CH3 O2 fixture" CHECK
 9213 0 1 FM-FREQ-STEP 8168 S" CH3 O3 fixture" CHECK
 8571 0 1 FM-FREQ-STEP 3032 S" CH3 O4 fixture" CHECK
 8192 2 1 FM-FREQ-STEP 5 S" DT keycode16 positive five" CHECK
 8192 6 1 FM-FREQ-STEP 131067 S" negative five underflows and wraps17bit" CHECK
 8809 2 1 FM-FREQ-STEP 4941 S" carrier DT positive five" CHECK
 8809 6 1 FM-FREQ-STEP 4931 S" carrier DT negative five" CHECK
 9216 0 0 FM-FREQ-STEP 4096 S" zero multiple means half" CHECK
 9216 0 15 FM-FREQ-STEP 122880 S" maximum multiple" CHECK ;
: TEST-CH3 ( -- )
 8809 173 169 PH-FREQ 9001 174 170 PH-FREQ 9213 172 168 PH-FREQ 8571 166 162 PH-FREQ
 64 39 PH-W 3 0 DO 4 0 DO 1 48 J I FM-OP-OFFSET + PH-W LOOP LOOP
 2 0 PH-A FM-PHASE-STEP@ 4936 S" CH3 O1 effective step" CHECK
 2 1 PH-A FM-PHASE-STEP@ 6472 S" CH3 O2 effective step" CHECK
 2 2 PH-A FM-PHASE-STEP@ 8168 S" CH3 O3 effective step" CHECK
 2 3 PH-A FM-PHASE-STEP@ 3032 S" CH3 O4 effective step" CHECK
 PH-A FM-PHASE-CLOCK-ALL
 2 0 PH-A FM-PHASE@ 4936 S" CH3 O1 first clock" CHECK
 2 1 PH-A FM-PHASE@ 6472 S" CH3 O2 first clock" CHECK
 2 2 PH-A FM-PHASE@ 8168 S" CH3 O3 first clock" CHECK
 2 3 PH-A FM-PHASE@ 3032 S" CH3 O4 first clock" CHECK
 0 39 PH-W 2 0 PH-A FM-PHASE-STEP@ 3032 S" mode change selects normal frequency" CHECK
 2 0 PH-A FM-PHASE@ 4936 S" mode write leaves phase intact" CHECK ;
: TEST-ALL-SLOTS ( -- )
 PH-A FM-RESET
 8809 164 160 PH-FREQ 9001 165 161 PH-FREQ 9213 166 162 PH-FREQ
 3 0 DO 4 0 DO I 1+ 48 J I FM-OP-OFFSET + PH-W LOOP LOOP
 PH-A FM-PHASE-CLOCK-ALL
 3 0 DO 4 0 DO
 J I PH-A FM-PHASE@ J PH-A FM-CH-FREQ@ 0 I 1+ FM-FREQ-STEP S" all12 operators independently clocked" CHECK
 J I PH-B FM-PHASE@ 0 S" all12 operators other context untouched" CHECK
 LOOP LOOP
 PH-A FM-RESET 2 164 160 PH-FREQ 1 48 PH-W
 1023 0 0 PH-A FM-PHASE! 0 0 PH-A FM-PHASE-CLOCK
 0 0 PH-A FM-PHASE@ 1024 S" fraction carry across bit10" CHECK
 0 0 PH-A FM-PHASE-INDEX@ 1 S" fractional carry reaches waveform index" CHECK ;
: TEST-CLOCK ( -- )
 PH-A FM-RESET 9216 164 160 PH-FREQ 1 48 PH-W
 4294967295 0 0 PH-A FM-PHASE! 0 0 PH-A FM-PHASE-CLOCK
 0 0 PH-A FM-PHASE@ 8191 S" uint32 phase addition wrap" CHECK
 0 0 PH-A FM-PHASE-INDEX@ 7 S" ten fractional bits before waveform index" CHECK
 4294967295 0 0 PH-A FM-PHASE! 0 0 PH-A FM-PHASE-INDEX@ 1023 S" waveform low ten integer bits" CHECK
 12345 0 0 PH-A FM-PHASE!
 17 164 PH-W 0 0 PH-A FM-PHASE@ 12345 S" high write no reset" CHECK
 34 160 PH-W 0 0 PH-A FM-PHASE@ 12345 S" low write no reset" CHECK
 113 48 PH-W 0 0 PH-A FM-PHASE@ 12345 S" DT multiple write no reset" CHECK
 16 40 PH-W 0 0 PH-A FM-PHASE@ 12345 S" key-on storage no implicit phase reset" CHECK
 0 40 PH-W 0 0 PH-A FM-PHASE@ 12345 S" key-off no implicit phase reset" CHECK
 0 0 PH-A FM-PHASE-RESET 0 0 PH-A FM-PHASE@ 0 S" explicit KEY EG reset API" CHECK
 17 1 2 PH-A FM-PHASE! 1 2 PH-B FM-PHASE@ 0 S" caller-owned phase isolated" CHECK
 PH-A PH-SAVED /FM MOVE
 ['] BAD-PHASE CATCH FM-PHASE-ARGUMENT-ERROR S" negative phase rejected" CHECK PH-SAME
 ['] LARGE-PHASE CATCH FM-PHASE-ARGUMENT-ERROR S" phase overflow rejected at API" CHECK PH-SAME
 ['] BAD-FREQ CATCH FM-PHASE-ARGUMENT-ERROR S" invalid frequency rejected" CHECK PH-SAME
 ['] BAD-DT CATCH FM-PHASE-ARGUMENT-ERROR S" invalid detune rejected" CHECK PH-SAME
 ['] BAD-MUL CATCH FM-PHASE-ARGUMENT-ERROR S" invalid multiple rejected" CHECK PH-SAME
 PH-A FM-RESET 3 0 DO 4 0 DO J I PH-A FM-PHASE@ 0 S" reset all phase state" CHECK LOOP LOOP ;
TEST-FIXTURES TEST-CH3 TEST-ALL-SLOTS TEST-CLOCK
TEST-END BYE
