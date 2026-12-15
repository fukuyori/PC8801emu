INCLUDE ./../../src/audio/fm-envelope.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE DS-A /FM ALLOT CREATE DS-B /FM ALLOT
: DS-W ( value reg -- ) DS-A FM-WRITE ;
: DS-A@ ( -- attenuation ) 0 0 DS-A FM-EG-ATTEN@ ;
: DS-S@ ( -- stage ) 0 0 DS-A FM-EG-STAGE@ ;
: DS-TICKS ( n -- ) 0 ?DO DS-A FM-EG-PREPARE DS-A FM-EG-CLOCK LOOP ;
: DS-SETUP { d1 d2 sl -- }
 DS-A FM-RESET DS-B FM-RESET
 31 80 DS-W d1 96 DS-W d2 112 DS-W sl 4 LSHIFT 128 DS-W
 16 40 DS-W DS-A FM-EG-PREPARE ;
: TEST-LEVELS ( -- )
 15 0 DO I 4 LSHIFT 128 DS-W 0 0 DS-A FM-EG-SUSTAIN-LEVEL@ I 32 * S" SL0..14 linear" CHECK LOOP
 240 128 DS-W 0 0 DS-A FM-EG-SUSTAIN-LEVEL@ 992 S" SL15 expands to31" CHECK ;
: TEST-ZERO ( -- )
 0 0 1 DS-SETUP 10000 DS-TICKS
 DS-S@ FM-EG-DECAY S" zero D1R retains decay stage below SL" CHECK
 DS-A@ 0 S" zero D1R ignores keyscale and holds attenuation" CHECK
 31 0 1 DS-SETUP 12 DS-TICKS
 DS-A@ 32 S" four decay cycles reach SL1" CHECK
 DS-S@ FM-EG-DECAY S" threshold crossing stays decay until next EG clock" CHECK
 3 DS-TICKS DS-S@ FM-EG-SUSTAIN S" next EG clock changes to sustain" CHECK
 10000 DS-TICKS DS-A@ 32 S" zero D2R holds sustain level" CHECK
 0 0 DS-B FM-EG-ATTEN@ 1023 S" second context remains reset" CHECK ;
: TEST-SATURATION ( -- )
 31 31 1 DS-SETUP 1000 DS-TICKS
 DS-S@ FM-EG-SUSTAIN S" held key remains sustain" CHECK
 DS-A@ 1023 S" sustain saturates at EG_MAX" CHECK
 10000 DS-TICKS DS-A@ 1023 S" saturation remains bounded under continued clock" CHECK
 31 0 15 DS-SETUP 372 DS-TICKS DS-A@ 992 S" extended SL15 reached" CHECK
 DS-S@ FM-EG-DECAY S" extended SL crossing deferred" CHECK
 3 DS-TICKS DS-S@ FM-EG-SUSTAIN S" extended SL transitions at next EG boundary" CHECK ;
: TEST-CHANGES ( -- )
 31 0 14 DS-SETUP 24 DS-TICKS DS-A@ 64 S" decay before SL change" CHECK
 16 128 DS-W 1 DS-TICKS DS-S@ FM-EG-DECAY S" SL change waits EG boundary" CHECK
 2 DS-TICKS DS-S@ FM-EG-SUSTAIN S" SL lowered below attenuation switches state" CHECK
 DS-A@ 64 S" lowering SL does not force attenuation backwards" CHECK
 31 112 DS-W 3 DS-TICKS DS-A@ 72 S" sustain rate write used on next cycle" CHECK
 0 112 DS-W 300 DS-TICKS DS-A@ 72 S" zero sustain write freezes progression" CHECK
 240 128 DS-W 3 DS-TICKS DS-S@ FM-EG-SUSTAIN S" raising SL never returns sustain to decay" CHECK
 0 40 DS-W DS-A FM-EG-PREPARE DS-S@ FM-EG-RELEASE S" keyoff only hands off release" CHECK
 DS-A@ 72 S" keyoff preserves current attenuation at release handoff" CHECK ;
: TEST-RATES ( -- )
 DS-A FM-RESET 34 164 DS-W 105 160 DS-W
 0 96 DS-W 0 112 DS-W 192 80 DS-W
 0 0 DS-A FM-EG-DECAY-RATE@ 0 S" zero D1R ignores maxKSR" CHECK
 0 0 DS-A FM-EG-SUSTAIN-RATE@ 0 S" zero D2R ignores maxKSR" CHECK
 1 96 DS-W 1 112 DS-W
 0 0 DS-A FM-EG-DECAY-RATE@ 18 S" D1R keycode16 + raw2" CHECK
 0 0 DS-A FM-EG-SUSTAIN-RATE@ 18 S" D2R keycode16 + raw2" CHECK
 31 96 DS-W 31 112 DS-W
 0 0 DS-A FM-EG-DECAY-RATE@ 63 S" D1R effective max clamp" CHECK
 0 0 DS-A FM-EG-SUSTAIN-RATE@ 63 S" D2R effective max clamp" CHECK ;
TEST-LEVELS TEST-ZERO TEST-SATURATION TEST-CHANGES TEST-RATES
TEST-END BYE
