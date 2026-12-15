INCLUDE ./../../src/audio/fm-channel.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CH-A /FM ALLOT CREATE CH-B /FM ALLOT CREATE CH-SAVED /FM ALLOT
CH-A FM-RESET CH-B FM-RESET
: CH-W ( value reg -- ) CH-A FM-WRITE ;
: CH-SAVE ( -- ) CH-A CH-SAVED /FM MOVE ;
: CH-SAME ( -- ) CH-A /FM CH-SAVED /FM COMPARE 0 S" all context unchanged" CHECK ;
: CH-ATTEN! { value slot -- } value 0 slot CH-A FM-OPERATOR FM-OP-EG-ATTEN + ! ;
: CH-PHASE! { phase slot -- } phase 10 LSHIFT 0 slot CH-A FM-PHASE! ;
: BAD-FB-SAMPLE ( -- ) 0 CH-A FM-CHANNEL-SAMPLE DROP ;
: BAD-CLOCK ( -- ) CH-A FM-CHANNEL-CLOCK ;
: BAD-SHIFT ( -- ) -1 32767 0 CH-A FM-CHANNEL-OUTPUT DROP ;
: LARGE-SHIFT ( -- ) 32 32767 0 CH-A FM-CHANNEL-OUTPUT DROP ;
: BAD-CLIP ( -- ) 0 -1 0 CH-A FM-CHANNEL-OUTPUT DROP ;
: LARGE-CLIP ( -- ) 0 32768 0 CH-A FM-CHANNEL-OUTPUT DROP ;
: TEST-SHIFT ( -- )
 0 -16335 FM-CHANNEL-MOD-PHASE -8168 S" large negative modulation floors half" CHECK
 0 -3 FM-CHANNEL-MOD-PHASE -2 S" negative odd modulation floors" CHECK
 1023 3 FM-CHANNEL-MOD-PHASE 1024 S" positive modulation wraps in operator lookup" CHECK
 0 3 CH-ATTEN! 255 3 CH-PHASE!
 0 CH-A FM-CHANNEL-SAMPLE 8168 S" unmixed O4 peak" CHECK
 0 1 0 CH-A FM-CHANNEL-OUTPUT 8168 S" alg0 does not unconditionally clip O4" CHECK
 767 3 CH-PHASE!
 1 0 0 CH-A FM-CHANNEL-OUTPUT -4084 S" negative arithmeticshift with clip0 retains O4" CHECK
 31 0 0 CH-A FM-CHANNEL-OUTPUT -1 S" maximum supported signed shift" CHECK ;
: TEST-PURE ( -- )
 CH-SAVE 8 0 DO I 176 CH-W CH-SAVE 0 CH-A FM-CHANNEL-SAMPLE DROP CH-SAME LOOP
 0 0 CH-B FM-PHASE@ 0 S" second caller unaffected" CHECK ;
: CH-INJECT { ch slot phase -- }
 0 ch slot CH-A FM-OPERATOR FM-OP-EG-ATTEN + ! phase 10 LSHIFT ch slot CH-A FM-PHASE! ;
: TEST-CARRIERS ( -- )
 CH-A FM-RESET
 3 0 DO 7 176 I + CH-W LOOP
 4 0 DO 0 I 255 CH-INJECT 1 I 767 CH-INJECT 2 I 0 CH-INJECT LOOP
 0 CH-A FM-CHANNEL-SAMPLE 32672 S" alg7 four positive carriers ch0" CHECK
 1 CH-A FM-CHANNEL-SAMPLE -32672 S" alg7 four negative carriers ch1 independent" CHECK
 2 CH-A FM-CHANNEL-SAMPLE 100 S" alg7 four small carriers ch2 independent" CHECK
 0 1 0 CH-A FM-CHANNEL-OUTPUT 1 S" positive sequential clipmax1" CHECK
 0 1 1 CH-A FM-CHANNEL-OUTPUT -2 S" negative clipmin is minus clipmax minus1" CHECK
 0 0 1 CH-A FM-CHANNEL-OUTPUT -1 S" clipmax0 has lower bound minus1" CHECK
 1 32767 2 CH-A FM-CHANNEL-OUTPUT 48 S" shift each odd positive carrier before summation" CHECK
 4 0 DO 2 I 512 CH-INJECT LOOP
 1 32767 2 CH-A FM-CHANNEL-OUTPUT -52 S" floor each odd negative carrier before summation" CHECK
 0 0 255 CH-INJECT 0 1 767 CH-INJECT 0 2 255 CH-INJECT 0 3 767 CH-INJECT
 0 1 0 CH-A FM-CHANNEL-OUTPUT 1 S" O4 then O1 then O2 then O3 sequential clipping differs from total clip" CHECK
 -2 1 FM-CHANNEL-CLIP -2 S" exact clip lower endpoint" CHECK
 -3 1 FM-CHANNEL-CLIP -2 S" below clip lower endpoint" CHECK
 1 1 FM-CHANNEL-CLIP 1 S" exact clip upper endpoint" CHECK
 2 1 FM-CHANNEL-CLIP 1 S" above clip upper endpoint" CHECK
 -32768 32767 FM-CHANNEL-CLIP -32768 S" full-range exact lower endpoint" CHECK
 -32769 32767 FM-CHANNEL-CLIP -32768 S" full-range below lower endpoint" CHECK
 32767 32767 FM-CHANNEL-CLIP 32767 S" full-range exact upper endpoint" CHECK
 32768 32767 FM-CHANNEL-CLIP 32767 S" full-range above upper endpoint" CHECK ;
: TEST-REJECTION ( -- )
 0 176 CH-W CH-SAVE
 ['] BAD-SHIFT CATCH FM-CHANNEL-ARGUMENT-ERROR S" reject negative shift" CHECK CH-SAME
 ['] LARGE-SHIFT CATCH FM-CHANNEL-ARGUMENT-ERROR S" reject shift32" CHECK CH-SAME
 ['] BAD-CLIP CATCH FM-CHANNEL-ARGUMENT-ERROR S" reject negative clip" CHECK CH-SAME
 ['] LARGE-CLIP CATCH FM-CHANNEL-ARGUMENT-ERROR S" reject clip32768" CHECK CH-SAME
 8 176 CH-W CH-SAVE ['] BAD-FB-SAMPLE CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" FBnonzero unsupported" CHECK CH-SAME
 0 176 CH-W 8 178 CH-W CH-SAVE ['] BAD-CLOCK CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" late channel FB unsupported before any clock" CHECK CH-SAME
 0 176 CH-W 0 178 CH-W 128 39 CH-W CH-SAVE
 ['] BAD-FB-SAMPLE CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" CSM explicitly unsupported" CHECK CH-SAME
 ['] BAD-CLOCK CATCH FM-CHANNEL-UNSUPPORTED-ERROR S" CSM rejects before clock" CHECK CH-SAME
 0 39 CH-W 8 158 CH-W CH-SAVE
 ['] BAD-CLOCK CATCH FM-EG-UNSUPPORTED-ERROR S" late SSG slot rejects before any clock" CHECK CH-SAME
 8 144 CH-W CH-SAVE ['] BAD-FB-SAMPLE CATCH FM-EG-UNSUPPORTED-ERROR S" SSG getter rejection preserves context" CHECK CH-SAME ;
TEST-SHIFT TEST-PURE TEST-CARRIERS TEST-REJECTION
TEST-END BYE
