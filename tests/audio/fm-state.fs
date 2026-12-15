INCLUDE ./../../src/audio/fm-state.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FM-A /FM ALLOT CREATE FM-B /FM ALLOT CREATE FM-SAVED /FM ALLOT
: FM-W ( value reg -- ) FM-A FM-WRITE ;
: FM-R ( reg -- byte ) FM-A FM-REG@ ;
: FM-UNCHANGED ( -- ) FM-A /FM FM-SAVED /FM COMPARE 0 S" rejected write unchanged" CHECK ;
: BAD-REG ( -- ) 1 256 FM-A FM-WRITE ;
: BAD-BYTE ( -- ) -1 48 FM-A FM-WRITE ;
: BAD-SLOT ( -- ) 0 4 FM-A FM-KEY@ DROP ;
: BAD-BASE ( -- ) 49 0 0 FM-A FM-OP-REG@ DROP ;
: BAD-READ ( -- ) -1 FM-A FM-REG@ DROP ;
: BAD-CH ( -- ) 3 FM-A FM-KEY-MASK@ DROP ;
: TEST-RESET ( -- )
 FM-A /FM 255 FILL FM-A FM-RESET FM-B FM-RESET
 FM-A FM-MODIFIED + DUP @ 7 S" reset all FM channels dirty" CHECK 0 SWAP !
 3 0 DO 4 0 DO
 J I FM-A FM-OPERATOR FM-OP-EG-ATTEN + DUP @ 1023 S" reset EG attenuation max" CHECK 0 SWAP !
 J I FM-A FM-OPERATOR FM-OP-EG-STAGE + DUP @ FM-EG-RELEASE S" reset EG release stage" CHECK 0 SWAP !
 LOOP LOOP
 /FM 0 DO FM-A I + C@ 0 S" reset all other bytes and reservations" CHECK LOOP
 FM-A FM-RESET
 3 0 DO 4 0 DO J I FM-A FM-KEY@ FALSE S" reset all normal keys" CHECK LOOP LOOP
 0 0 FM-A FM-MULTIPLE-X2@ 1 S" zero multiplier is half" CHECK ;
: EXPECT-OFFSET { ch slot expected -- }
 ch slot FM-OP-OFFSET expected ch + S" logical operator address" CHECK ;
: TEST-MAPPING ( -- )
 3 0 DO I 0 0 EXPECT-OFFSET I 1 8 EXPECT-OFFSET I 2 4 EXPECT-OFFSET I 3 12 EXPECT-OFFSET LOOP
 3 0 DO 4 0 DO
  J I + 1+ 48 J I FM-OP-OFFSET + FM-W
 LOOP LOOP
 3 0 DO 4 0 DO
  J I FM-A FM-MULTIPLE@ J I + 1+ S" per-slot register decode" CHECK
 LOOP LOOP ;
: TEST-ONE-KEY { ch slot -- }
  1 slot 4 + LSHIFT ch OR 40 FM-W
  ch FM-A FM-KEY-MASK@ 1 slot LSHIFT S" single-slot key mask" CHECK
  4 0 DO ch FM-A FM-KEY-MASK@ 1 I LSHIFT AND 0<> ch I FM-A FM-KEY@ SWAP S" every key slot follows mask" CHECK LOOP ;
: TEST-KEYS ( -- )
 FM-A FM-RESET
 3 0 DO 4 0 DO J I TEST-ONE-KEY LOOP LOOP
 243 40 FM-W 40 FM-R 243 S" invalid channel still stores raw key byte" CHECK
 0 FM-A FM-KEY-MASK@ 8 S" invalid ch leaves ch0" CHECK
 1 FM-A FM-KEY-MASK@ 8 S" invalid ch leaves ch1" CHECK
 2 FM-A FM-KEY-MASK@ 8 S" invalid ch leaves ch2" CHECK
 20 40 FM-W 0 FM-A FM-KEY-MASK@ 1 S" OPN ignores OPNA channel-bank bit" CHECK
 0 40 FM-W 0 0 FM-A FM-KEY@ FALSE S" explicit keyoff" CHECK
 0 FM-B FM-KEY-MASK@ 0 S" second context unaffected" CHECK ;
: TEST-LATCHES ( -- )
 FM-A FM-RESET
 255 164 FM-W 164 FM-R 0 S" high write not effective yet" CHECK
 17 161 FM-W 165 FM-R 63 S" normal high latch shared across channels and masked" CHECK
 18 160 FM-W 164 FM-R 63 S" same high latch persists" CHECK
 22 172 FM-W 19 170 FM-W 174 FM-R 22 S" special high shared within special group" CHECK
 20 162 FM-W 166 FM-R 63 S" special high did not alter normal latch" CHECK
 7 164 FM-B FM-WRITE 21 160 FM-B FM-WRITE
 0 FM-B FM-CH-FREQ@ 1813 S" second context own latch" CHECK
 0 FM-A FM-CH-FREQ@ 16146 S" first context effective frequency" CHECK
 4 0 DO 99 163 I 4 * + FM-W 163 I 4 * + FM-R 0 S" invalid frequency channel ignored" CHECK LOOP
 8 0 DO 99 184 I + FM-W 184 I + FM-R 0 S" internal latch registers not public" CHECK LOOP ;
: TEST-FREQ ( -- )
 FM-A FM-RESET
 9 173 FM-W 1 169 FM-W 10 174 FM-W 2 170 FM-W 11 172 FM-W 3 168 FM-W 12 166 FM-W 4 162 FM-W
 2 0 FM-A FM-OP-FREQ@ 3076 S" normal CH3 before mode" CHECK
 64 39 FM-W
 2 0 FM-A FM-OP-FREQ@ 2305 S" CH3 O1 special A9" CHECK
 2 1 FM-A FM-OP-FREQ@ 2562 S" CH3 O2 special AA" CHECK
 2 2 FM-A FM-OP-FREQ@ 2819 S" CH3 O3 special A8" CHECK
 2 3 FM-A FM-OP-FREQ@ 3076 S" CH3 O4 normal A2" CHECK
 128 39 FM-W 2 0 FM-A FM-OP-FREQ@ 2305 S" CSM selects special frequencies too" CHECK
 192 39 FM-W 2 0 FM-A FM-OP-FREQ@ 2305 S" both mode bits select special frequencies" CHECK
 2 0 FM-A FM-OP-FNUM@ 257 S" fnum extraction" CHECK
 2 0 FM-A FM-OP-BLOCK@ 1 S" block extraction" CHECK
 0 0 FM-A FM-OP-FREQ@ 0 S" CH1 unaffected by special mode" CHECK ;
: TEST-ALL-PARAMETERS ( -- )
 10 3 DO
  3 0 DO 4 0 DO
   J I + 17 + K 16 * J I FM-OP-OFFSET + FM-W
  LOOP LOOP
  3 0 DO 4 0 DO
   K 16 * J I FM-A FM-OP-REG@ J I + 17 + S" all parameter group/slot addresses" CHECK
  LOOP LOOP
 LOOP
 64 0 DO I 176 FM-W 0 FM-A FM-ALGORITHM@ I 7 AND S" every algorithm/feedback combination" CHECK
 0 FM-A FM-FEEDBACK@ I 3 RSHIFT S" independent feedback decode" CHECK LOOP ;
: TEST-DECODE ( -- )
 FM-A FM-RESET
 255 48 FM-W 255 64 FM-W 255 80 FM-W 255 96 FM-W 255 112 FM-W 255 128 FM-W 255 144 FM-W
 0 0 FM-A FM-DT@ 7 S" DT three bits" CHECK
 0 0 FM-A FM-MULTIPLE@ 15 S" multiple four bits" CHECK
 0 0 FM-A FM-MULTIPLE-X2@ 30 S" multiple scaled twice" CHECK
 0 0 FM-A FM-TL@ 127 S" TL seven bits" CHECK
 0 0 FM-A FM-KSR@ 3 S" KSR two bits" CHECK
 0 0 FM-A FM-AR@ 31 S" AR five bits" CHECK
 0 0 FM-A FM-D1R@ 31 S" D1R ignores AM bit for OPN" CHECK
 0 0 FM-A FM-D2R@ 31 S" D2R five bits" CHECK
 0 0 FM-A FM-SL@ 15 S" SL four bits" CHECK
 0 0 FM-A FM-RR@ 15 S" RR four bits" CHECK
 0 0 FM-A FM-SSG-EG-ENABLE? TRUE S" SSG-EG enabled" CHECK
 0 0 FM-A FM-SSG-EG-MODE@ 7 S" SSG-EG mode" CHECK
 3 0 DO 255 176 I + FM-W I FM-A FM-ALGORITHM@ 7 S" algorithm" CHECK I FM-A FM-FEEDBACK@ 7 S" feedback" CHECK LOOP
 FM-A FM-SAVED /FM MOVE
 ['] BAD-REG CATCH FM-ARGUMENT-ERROR S" range rejects register" CHECK FM-UNCHANGED
 ['] BAD-BYTE CATCH FM-ARGUMENT-ERROR S" range rejects value" CHECK FM-UNCHANGED
 ['] BAD-SLOT CATCH FM-ARGUMENT-ERROR S" range rejects slot" CHECK FM-UNCHANGED
 ['] BAD-CH CATCH FM-ARGUMENT-ERROR S" range rejects channel" CHECK FM-UNCHANGED
 ['] BAD-BASE CATCH FM-ARGUMENT-ERROR S" reject non-group parameter base" CHECK FM-UNCHANGED
 ['] BAD-READ CATCH FM-ARGUMENT-ERROR S" reject out-of-range diagnostic read" CHECK FM-UNCHANGED
 171 34 FM-W 34 FM-R 171 S" unsupported address retained without implementing LFO" CHECK
 FM-A FM-SAVED /FM MOVE FM-B FM-RESET FM-UNCHANGED
 FM-A FM-RESET 0 FM-A FM-KEY-MASK@ 0 S" reset after writes" CHECK
 48 FM-R 0 S" reset raw registers" CHECK ;
TEST-RESET TEST-MAPPING TEST-KEYS TEST-LATCHES TEST-FREQ TEST-ALL-PARAMETERS TEST-DECODE
TEST-END BYE
