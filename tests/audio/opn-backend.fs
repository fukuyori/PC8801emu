INCLUDE ./../../src/audio/opn-backend.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-CHANNEL
ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE
ALSO PC88-FM-CHIP ALSO PC88-OPN-BACKEND ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE BA /OB ALLOT CREATE BB /OB ALLOT CREATE BSAVE /OB ALLOT
CREATE BR /OB-RECORD ALLOT CREATE BRSAVE /OB-RECORD ALLOT
CREATE BF /FM ALLOT VARIABLE BAT VARIABLE BOP VARIABLE BVALUE VARIABLE BADDR
: BNEW ( -- ) BA /OB ERASE BB /OB ERASE 0 0 BA OB-INIT 1 0 BB OB-INIT BF FM-RESET ;
: BRMAKE { operation value address at -- }
 BR /OB-RECORD ERASE BA OB-EPOCH@ BR OBR>EPOCH + ! BA OB-GENERATION@ BR OBR>GENERATION + !
 BA OB-SEQUENCE@ 1+ BR OBR>SEQUENCE + ! operation BR OBR>OPERATION + !
 value BR OBR>VALUE + ! address BR OBR>ADDRESS + ! at BR OBR>CLOCK + !
 at MAIN-HZ T>NS BR OBR>STAMP + ! BA BR OBR>OWNER + ! ;
: BRUN ( -- ) BR BA OB-REPLAY ;
: BWRITE { value reg at -- }
 OB-ADDRESS reg 0 at BRMAKE BRUN OB-DATA value reg at BRMAKE BRUN ;
: BWARM ( at -- ) >R OB-WARM 0 0 R> BRMAKE BRUN ;
: BSAVE-ALL ( -- ) BA BSAVE /OB MOVE ;
: BSAME ( -- ) BA /OB BSAVE /OB COMPARE 0 S" complete backend preserved" CHECK ;
: BCLEAN ( -- )
 BA OB>GUARD + @ 0 S" backend guard clear" CHECK
 /OPH 0 DO BA OB>WORK + I + C@ 0 S" scratch cleared" CHECK LOOP ;
: BSTEP ( -- ) BAT @ BA OB-NATIVE-STEP DROP ;
: BGETTERS ( -- )
 BA OB-EPOCH@ DROP BA OB-GENERATION@ DROP BA OB-SEQUENCE@ DROP BA OB-NOW@ DROP
 BA OB-DAC@ DROP BA OB-DIVERGED? DROP BA OB-ERROR@ DROP BA OB-ERROR-CLOCK@ DROP BA OB-ERROR-SEQUENCE@ DROP
 BA OB-FM@ DROP BA OB-OPN@ DROP BA OB-TIMER@ DROP BA OB-PHASE@ DROP ;
: TEST-B-COLD ( -- )
 BNEW /OB 2408 S" embedded backend extent" CHECK /OB-RECORD 72 S" replay input extent" CHECK
 BA OB-FM@ BA OB>FM + S" own FM" CHECK BA OB-OPN@ OPN>FM + @ BA OB-FM@ S" bus uses own FM" CHECK
 BA OB-TIMER@ OPT>FM + @ BA OB-FM@ S" timer uses own FM" CHECK
 BA OB-DAC@ 0 S" cold DAC is zero" CHECK BA OB-SEQUENCE@ 0 S" initial sequence zero" CHECK
 BSAVE-ALL BGETTERS BSAME BCLEAN
 0 BA OB-NATIVE-STEP 0 S" cold sample0 silent" CHECK BA OB-PHASE@ OPH-TICKS@ 1 S" sample0 one native tick" CHECK
 BA OB-PHASE@ OPH-NEXT-NATIVE@ 72 S" standard next native point" CHECK
 BB OB-PHASE@ OPH-TICKS@ 0 S" second backend not advanced" CHECK ;
: TEST-B-REPLAY ( -- )
 BNEW OB-ADDRESS 14 0 0 BRMAKE
 BR BRSAVE /OB-RECORD MOVE BRUN BR /OB-RECORD BRSAVE /OB-RECORD COMPARE 0 S" replay record immutable" CHECK
 OB-DATA 165 14 0 BRMAKE BRUN 14 BA OB-OPN@ OPN-SSG-REG@ 165 S" raw SSG latch retained" CHECK
 BA OB-OPN@ OPN>BUSY-END + @ 192 S" BUSY committed" CHECK
 0 BA OB-NATIVE-STEP DROP
 OB-ADDRESS 47 0 1 BRMAKE BRUN BA OB-OPN@ OPN-PRESCALE@ 2 S" address changes prescale" CHECK
 BA OB-PHASE@ OPH-SCALE@ 2 S" phase scale synchronized" CHECK BA OB-TIMER@ OPT-SCALE@ 2 S" timer scale synchronized" CHECK
 BA OB-PHASE@ OPH-NEXT-NATIVE@ 24 S" native timing recalculated without reset index" CHECK
 2 BWARM BA OB-OPN@ OPN-PRESCALE@ 2 S" warm retains prescale" CHECK
 BA OB-OPN@ OPN-ADDRESS@ 47 S" warm retains address" CHECK
 BA OB-PHASE@ OPH-TICKS@ 1 S" warm retains native count" CHECK
 14 BA OB-OPN@ OPN-SSG-REG@ 0 S" warm clears SSG raw latch" CHECK
 BA OB-OPN@ OPN>BUSY-END + @ 192 S" warm retains BUSY" CHECK BCLEAN ;
: TEST-B-TIMER-ORDER ( -- )
 BNEW 255 36 0 BWRITE 3 37 0 BWRITE 133 39 0 BWRITE
 0 BA OB-NATIVE-STEP DROP
 0 39 72 BWRITE
 BA OB-TIMER@ OPT-STATUS@ 1 S" due timer uses old enable before mode write" CHECK
 0 BA OB-TIMER@ OPT-DEADLINE@ -1 S" mode write stops timer after expiry" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" due timer CSM before mode exit is retained" CHECK
 BA OB-PHASE@ OPH-TICKS@ 1 S" raw72 still precedes sample72" CHECK
 72 BA OB-NATIVE-STEP DROP
 2 0 BA OB-FM@ FM-CSM-LIVE@ 0 S" native prepare consumes CSM live" CHECK
 2 0 BA OB-FM@ FM-EG-KEY@ 1 S" CSM union applies even after mode exit" CHECK
 BA OB-PHASE@ OPH-TICKS@ 2 S" native72 ticks exactly once" CHECK
 BNEW 0 BA OB-NATIVE-STEP DROP 2 39 72 BWRITE
 1 BA OB-TIMER@ OPT-DEADLINE@ 4096 1- 72 * 72 + S" TimerB first phase uses ticks1 before sample72" CHECK ;
: BPATCH ( -- )
 3 0 DO
  34 164 I + 0 BWRITE 105 I 160 + 0 BWRITE 7 I 176 + 0 BWRITE
  34 164 I + BF FM-WRITE 105 I 160 + BF FM-WRITE 7 I 176 + BF FM-WRITE
  4 0 DO
   1 48 J I FM-OP-OFFSET + 0 BWRITE 1 48 J I FM-OP-OFFSET + BF FM-WRITE
   31 80 J I FM-OP-OFFSET + 0 BWRITE 31 80 J I FM-OP-OFFSET + BF FM-WRITE
   28 112 J I FM-OP-OFFSET + 0 BWRITE 28 112 J I FM-OP-OFFSET + BF FM-WRITE
   15 128 J I FM-OP-OFFSET + 0 BWRITE 15 128 J I FM-OP-OFFSET + BF FM-WRITE
   8 J 4 * I + 8 MOD OR 144 J I FM-OP-OFFSET + 0 BWRITE
   8 J 4 * I + 8 MOD OR 144 J I FM-OP-OFFSET + BF FM-WRITE
  LOOP
  240 I OR 40 0 BWRITE 240 I OR 40 BF FM-WRITE
 LOOP ;
: TEST-B-STEP-STATE ( -- )
 BNEW BPATCH
 1024 0 DO
  I 72 * BA OB-NATIVE-STEP BF FM-CHIP-STEP S" composed native step exact against direct chip" CHECK
  BA OB-FM@ /FM BF /FM COMPARE 0 S" all operator/key/SSG-EG/history state equal" CHECK
  BSAVE-ALL BGETTERS BSAME
  BA OB-DAC@ BF FM-CHIP-DAC S" held DAC getter pure" CHECK
 LOOP BCLEAN ;
: TEST-B-PREFLIGHT ( -- )
 BNEW OB-ADDRESS 1 0 1 BRMAKE BSAVE-ALL
 ['] BRUN CATCH OB-ORDER-ERROR S" raw cannot skip native0" CHECK BSAME
 0 BA OB-NATIVE-STEP DROP OB-ADDRESS 2 0 0 BRMAKE BSAVE-ALL
 ['] BRUN CATCH OB-ORDER-ERROR S" raw after sample at same clock rejected" CHECK BSAME
 73 BAT ! BSAVE-ALL ['] BSTEP CATCH OB-ORDER-ERROR S" step cannot skip native72" CHECK BSAME
 4 BAT ! ['] BSTEP CATCH OB-ORDER-ERROR S" nonnative sample rejected by native API" CHECK BSAME
 OB-DATA 256 0 1 BRMAKE BSAVE-ALL ['] BRUN CATCH OB-ARGUMENT-ERROR S" nonbyte rejected before owner/time effects" CHECK BSAME
 OB-ADDRESS 1 0 1 BRMAKE 1 BR OBR>STAMP + +! BSAVE-ALL
 ['] BRUN CATCH OB-ARGUMENT-ERROR S" altered stamp rejected" CHECK BSAME
 BA OB-DIVERGED? FALSE S" order and structural arguments not sticky" CHECK BCLEAN ;
: BPOISON-CHECK ( -- )
 BA OB-DIVERGED? TRUE S" corrupt input poisons backend" CHECK
 BA OB-ERROR@ OB-DIVERGED-ERROR S" corruption diagnostic" CHECK
 BA OB-SEQUENCE@ 0 S" corrupt record not applied" CHECK
 BSAVE-ALL BGETTERS BSAME ['] BRUN CATCH OB-DIVERGED-ERROR S" poisoned backend refuses replay" CHECK BSAME BCLEAN ;
: TEST-B-CORRUPTION ( -- )
 BNEW OB-ADDRESS 1 0 0 BRMAKE BB BR OBR>OWNER + ! ['] BRUN CATCH OB-DIVERGED-ERROR S" wrong owner" CHECK BPOISON-CHECK
 BNEW OB-ADDRESS 1 0 0 BRMAKE 1 BR OBR>EPOCH + ! ['] BRUN CATCH OB-DIVERGED-ERROR S" wrong epoch" CHECK BPOISON-CHECK
 BNEW OB-ADDRESS 1 0 0 BRMAKE 1 BR OBR>GENERATION + ! ['] BRUN CATCH OB-DIVERGED-ERROR S" wrong generation" CHECK BPOISON-CHECK
 BNEW OB-ADDRESS 1 0 0 BRMAKE 2 BR OBR>SEQUENCE + ! ['] BRUN CATCH OB-DIVERGED-ERROR S" sequence gap" CHECK BPOISON-CHECK
 BNEW OB-DATA 1 1 0 BRMAKE ['] BRUN CATCH OB-DIVERGED-ERROR S" selected address mismatch" CHECK BPOISON-CHECK
 BNEW OB-ADDRESS 1 0 0 BRMAKE BRUN ['] BRUN CATCH OB-DIVERGED-ERROR S" repeated record rejected" CHECK ;
: BINIT-SAME ( -- ) 0 0 BA OB-INIT ;
: TEST-B-INIT-GUARD ( -- )
 BNEW BSAVE-ALL ['] BINIT-SAME CATCH OB-ARGUMENT-ERROR S" same identity cannot reset sequence" CHECK BSAME
 0 1 BA OB-INIT BA OB-GENERATION@ 1 S" greater generation cold reset" CHECK
 1 0 BA OB-INIT BA OB-EPOCH@ 1 S" next epoch may restart generation" CHECK
 1 BA OB>GUARD + ! ['] BINIT-SAME CATCH OB-REENTRY-ERROR S" constructor reentry rejected" CHECK
 0 BA OB>GUARD + !
 OB-ADDRESS 1 0 0 BRMAKE 1 BA OB-OPN@ OPN>OUTPUT-A + ! BSAVE-ALL
 ['] BRUN CATCH OB-STATE-ERROR S" GPIO callback must stay zero" CHECK BSAME ;
: TEST-B-PARTIAL-FAULT ( -- )
 BNEW 1 0 BA OB-FM@ FM-CHANNEL FM-CH-FB-PENDING + !
 0 BAT ! ['] BSTEP CATCH FM-CHANNEL-SEQUENCE-ERROR S" component error is preserved" CHECK
 BA OB-DIVERGED? TRUE S" phase advanced then FM failure is sticky" CHECK
 BA OB-ERROR@ FM-CHANNEL-SEQUENCE-ERROR S" original component diagnostic" CHECK
 BA OB-PHASE@ OPH-TICKS@ 1 S" completed phase commit retained" CHECK
 BA OB-ERROR-CLOCK@ 0 S" failure clock retained" CHECK BCLEAN ;
: TEST-B-OVERFLOW ( -- )
 BNEW TIME-MAX 3 - DUP BA OB>NOW + ! DUP BA OB-PHASE@ OPH>NOW + !
 DUP BA OB-PHASE@ OPH>NEXT-GRID + ! DUP BA OB-TIMER@ OPT>NOW + ! DUP BA OB-OPN@ OPN>NOW + ! BAT !
 BSAVE-ALL ['] BSTEP CATCH TIME-RANGE-ERROR S" next-grid overflow preflight before actual timer/phase" CHECK BSAME
 BA OB-DIVERGED? FALSE S" preflight range error does not poison" CHECK BCLEAN ;
: BNULL-REPLAY ( -- ) 0 BA OB-REPLAY ;
: BOVER-REPLAY ( -- ) BA BA OB-REPLAY ;
: TEST-B-MORE-PREFLIGHT ( -- )
 BNEW BSAVE-ALL ['] BNULL-REPLAY CATCH OB-ARGUMENT-ERROR S" null record rejected" CHECK BSAME
 ['] BOVER-REPLAY CATCH OB-ARGUMENT-ERROR S" record cannot alias backend" CHECK BSAME
 OB-ADDRESS 1 0 0 BRMAKE 0 BR OBR>OPERATION + !
 ['] BRUN CATCH OB-ARGUMENT-ERROR S" bad operation rejected" CHECK BSAME
 OB-ADDRESS 1 1 0 BRMAKE ['] BRUN CATCH OB-ARGUMENT-ERROR S" address event has no selected-address field" CHECK BSAME
 OB-WARM 1 0 0 BRMAKE ['] BRUN CATCH OB-ARGUMENT-ERROR S" warm event has no value payload" CHECK BSAME
 OB-ADDRESS 1 0 0 BRMAKE 1 BA OB>GUARD + ! BSAVE-ALL
 ['] BRUN CATCH OB-REENTRY-ERROR S" replay reentry rejected before mutation" CHECK BSAME
 0 BAT ! ['] BSTEP CATCH OB-REENTRY-ERROR S" step reentry rejected" CHECK BSAME
 0 BA OB>GUARD + !
 BNEW 0 BA OB-NATIVE-STEP DROP OB-ADDRESS 1 0 72 BRMAKE BRUN
 BA OB-PHASE@ OPH-TICKS@ 1 S" fastskip of nonnative points never clocks FM" CHECK
 BA OB-PHASE@ OPH-INDEX@ 18 S" raw72 leaves nextsample index18" CHECK
 BA OB-DIVERGED? FALSE S" safe nonnative fastskip valid" CHECK ;
: TEST-B-ALL-SCALES ( -- )
 3 0 DO BNEW
  I CASE 0 OF 45 ENDOF 1 OF 46 ENDOF 2 OF 47 ENDOF ENDCASE
  OB-ADDRESS SWAP 0 0 BRMAKE BRUN
  40 0 DO
   BA OB-PHASE@ OPH-NEXT-NATIVE@ DUP BAT ! BA OB-NATIVE-STEP DROP
   BA OB-PHASE@ OPH-TICKS@ I 1+ S" one tick per chosen native across scales" CHECK
   BA OB-NOW@ BAT @ S" native clock retained" CHECK
  LOOP
 LOOP ;
: TEST-B-WARM-HELD ( -- )
 BNEW BPATCH 0 BA OB-NATIVE-STEP DROP
 BA OB-DAC@ 0<> TRUE S" warm fixture has nonzero held DAC" CHECK
 BA OB-DAC@ BVALUE ! BA OB-FM@ FM-EG-COUNTER + @ BADDR !
 1 BWARM BA OB-DAC@ BVALUE @ S" warm retains prior DAC until next native" CHECK
 BA OB-FM@ FM-EG-COUNTER + @ BADDR @ S" warm retains EG global counter" CHECK
 BA OB-PHASE@ OPH-INDEX@ 1 S" warm retains sample index" CHECK
 BA OB-PHASE@ OPH-TICKS@ 1 S" warm retains native counter" CHECK
 72 BA OB-NATIVE-STEP 0 S" next native samples reset silent chip" CHECK ;
: TEST-B-TIMER-PARTIAL ( -- )
 BNEW
 255 36 BA OB-FM@ FM-WRITE 3 37 BA OB-FM@ FM-WRITE 133 39 BA OB-FM@ FM-WRITE
 TIME-MAX 80 - BA OB-TIMER@ OPT>DEADLINE-A + !
 TIME-MAX 7 - DUP BA OB-PHASE@ OPH>NOW + ! DUP BA OB-PHASE@ OPH>NEXT-GRID + ! BAT !
 ['] BSTEP CATCH TIME-RANGE-ERROR S" later reload overflow keeps original error" CHECK
 BA OB-DIVERGED? TRUE S" actual timer partial error poisons backend" CHECK
 BA OB-TIMER@ OPT-STATUS@ 1 S" first expiry status retained" CHECK
 0 BA OB-TIMER@ OPT-DEADLINE@ TIME-MAX 8 - S" failed second expiry remains unconsumed" CHECK
 BA OB-TIMER@ OPT-NOW@ TIME-MAX 80 - S" timer retains first successful event time" CHECK
 BA OB-PHASE@ OPH-TICKS@ 0 S" phase plan not committed after timer failure" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" completed expiry CSM retained" CHECK BCLEAN ;
: TEST-B-CH3 ( -- )
 BNEW 1 172 0 BWRITE 10 168 0 BWRITE 2 173 0 BWRITE 20 169 0 BWRITE
 3 174 0 BWRITE 30 170 0 BWRITE 4 166 0 BWRITE 40 162 0 BWRITE 242 40 0 BWRITE
 4 0 DO 2 I BA OB-FM@ FM-OP-FNUM@ 1064 S" normal ch3 all slots use common frequency" CHECK LOOP
 3 0 DO I 1+ 64 * 39 0 BWRITE
  2 0 BA OB-FM@ FM-OP-FNUM@ 532 S" special slot1 uses A9" CHECK
  2 1 BA OB-FM@ FM-OP-FNUM@ 798 S" special slot2 uses AA" CHECK
  2 2 BA OB-FM@ FM-OP-FNUM@ 266 S" special slot3 uses A8" CHECK
  2 3 BA OB-FM@ FM-OP-FNUM@ 1064 S" special slot4 uses A2" CHECK
  2 BA OB-FM@ FM-KEY-MASK@ 15 S" mode writes retain normal key mask" CHECK
 LOOP
 0 BA OB-NATIVE-STEP DROP 2 0 BA OB-FM@ FM-EG-KEY@ 1 S" normal key applies with C0 mode" CHECK ;
CREATE BOTHER-SAVED /OB ALLOT
: BADVANCE ( -- ) BAT @ BA OB-ADVANCE-TO ;
: TEST-B-ADVANCE-OFFGRID ( -- )
 BNEW 0 BA OB-ADVANCE-TO BA OB-PHASE@ OPH-TICKS@ 0 S" advance0 does not consume native0" CHECK
 BPATCH 0 BA OB-NATIVE-STEP DROP BF FM-CHIP-STEP DROP
 BA OB-DAC@ BVALUE ! BA OB-SEQUENCE@ BOP ! BB BOTHER-SAVED /OB MOVE
 17 BA OB-ADVANCE-TO
 BA OB-NOW@ 17 S" offgrid owner time" CHECK BA OB-OPN@ OPN>NOW + @ 17 S" offgrid OPN time" CHECK
 BA OB-TIMER@ OPT-NOW@ 17 S" offgrid timer time" CHECK BA OB-PHASE@ OPH-NOW@ 17 S" offgrid phase time" CHECK
 BA OB-PHASE@ OPH-INDEX@ 5 S" only past nonnative grids consumed" CHECK
 BA OB-PHASE@ OPH-NEXT-SAMPLE@ 20 S" next sample grid retained" CHECK
 BA OB-PHASE@ OPH-TICKS@ 1 S" offgrid does not clock FM" CHECK
 BA OB-FM@ /FM BF /FM COMPARE 0 S" entire native FM state unchanged by timer-only advance" CHECK
 BA OB-DAC@ BVALUE @ S" audible held DAC unchanged" CHECK BA OB-SEQUENCE@ BOP @ S" sequence unchanged" CHECK
 BB /OB BOTHER-SAVED /OB COMPARE 0 S" independent backend untouched" CHECK
 BSAVE-ALL 17 BA OB-ADVANCE-TO BSAME
 105 160 17 BWRITE BA OB-DAC@ BVALUE @ S" sameT raw retains held DAC" CHECK
 BA OB-SEQUENCE@ BOP @ 2 + S" only sameT address/data consume sequence" CHECK
 71 BA OB-ADVANCE-TO BA OB-PHASE@ OPH-TICKS@ 1 S" advance before native72 keeps ticks1" CHECK
 72 BA OB-ADVANCE-TO BA OB-PHASE@ OPH-TICKS@ 1 S" advance at native72 keeps it unconsumed" CHECK
 72 BA OB-NATIVE-STEP DROP BA OB-PHASE@ OPH-TICKS@ 2 S" explicit native72 clocks exactly once" CHECK BCLEAN ;
: TEST-B-ADVANCE-SAME-DUE ( -- )
 BNEW 252 36 0 BWRITE 0 37 0 BWRITE 255 38 0 BWRITE 143 39 0 BWRITE
 16 0 DO I 72 * BA OB-NATIVE-STEP DROP LOOP
 BA OB-SEQUENCE@ BOP ! BA OB-DAC@ BVALUE !
 1152 BA OB-ADVANCE-TO
 BA OB-TIMER@ OPT-STATUS@ 3 S" simultaneous A/B both expire before raw" CHECK
 BA OB-OPN@ OPN>STATUS + @ 3 S" both flags synchronized to OPN" CHECK
 BA OB-TIMER@ OPT-IRQ@ 1 S" both enabled statuses assert internal IRQ" CHECK
 0 BA OB-TIMER@ OPT-DEADLINE@ 2304 S" A next reload" CHECK 1 BA OB-TIMER@ OPT-DEADLINE@ 2304 S" B next reload" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" A CSM live present before native" CHECK
 BA OB-PHASE@ OPH-TICKS@ 16 S" simultaneous advance does not consume native1152" CHECK
 BA OB-SEQUENCE@ BOP @ S" timer event does not consume raw sequence" CHECK BA OB-DAC@ BVALUE @ S" timer event does not replace held DAC" CHECK
 0 39 1152 BWRITE 1152 BA OB-ADVANCE-TO
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" sameT mode exit leaves CSM until native" CHECK
 1152 BA OB-NATIVE-STEP DROP 2 0 BA OB-FM@ FM-EG-KEY@ 1 S" native sees pre-raw CSM union" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 0 S" native consumes CSM live" CHECK
 1152 BAT ! BSAVE-ALL ['] BADVANCE CATCH OB-ORDER-ERROR S" sameT after sample advance rejected" CHECK BSAME BCLEAN ;
: TEST-B-ADVANCE-NONNATIVE-TIMER ( -- )
 BNEW BPATCH 255 36 0 BWRITE 3 37 0 BWRITE 0 BA OB-NATIVE-STEP DROP
 133 39 1 BWRITE 0 BA OB-TIMER@ OPT-DEADLINE@ 73 S" offgrid timer start yields offgrid73 deadline" CHECK
 72 BA OB-NATIVE-STEP DROP BA OB-DAC@ BVALUE ! BA OB-SEQUENCE@ BOP !
 BVALUE @ 0<> TRUE S" timer expiry fixture holds audible nonzero DAC" CHECK
 73 BA OB-ADVANCE-TO
 BA OB-TIMER@ OPT-STATUS@ 1 S" nonnative expiry processed" CHECK
 0 BA OB-TIMER@ OPT-DEADLINE@ 145 S" nonnative reload keeps start phase" CHECK
 BA OB-PHASE@ OPH-TICKS@ 2 S" nonnative deadline not an FM tick" CHECK
 BA OB-PHASE@ OPH-INDEX@ 19 S" nonnative deadline leaves next output grid76" CHECK
 BA OB-PHASE@ OPH-NEXT-SAMPLE@ 76 S" next output grid after native72" CHECK
 BA OB-DAC@ BVALUE @ S" offgrid timer leaves DAC held" CHECK BA OB-SEQUENCE@ BOP @ S" offgrid timer leaves sequence" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" offgrid timer marks CSM pending" CHECK
 144 BA OB-ADVANCE-TO 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" CSM remains until next actual native" CHECK
 144 BA OB-NATIVE-STEP DROP 2 0 BA OB-FM@ FM-CSM-LIVE@ 0 S" next native applies CSM" CHECK BCLEAN ;
: TEST-B-ADVANCE-PREFLIGHT ( -- )
 BNEW 1 BAT ! BSAVE-ALL ['] BADVANCE CATCH OB-ORDER-ERROR S" advance cannot skip native0" CHECK BSAME
 0 BA OB-NATIVE-STEP DROP 73 BAT ! BSAVE-ALL ['] BADVANCE CATCH OB-ORDER-ERROR S" advance cannot skip native72" CHECK BSAME
 -1 BAT ! ['] BADVANCE CATCH TIME-RANGE-ERROR S" negative clock rejected before mutation" CHECK BSAME
 1 BA OB>GUARD + ! 17 BAT ! BSAVE-ALL ['] BADVANCE CATCH OB-REENTRY-ERROR S" advance reentry rejected" CHECK BSAME
 0 BA OB>GUARD + !
 1 BA OB-OPN@ OPN>OUTPUT-A + ! BSAVE-ALL ['] BADVANCE CATCH OB-STATE-ERROR S" backend GPIO observer forbidden" CHECK BSAME
 0 BA OB-OPN@ OPN>OUTPUT-A + ! 1 BA OB-TIMER@ OPT>IRQ-XT + ! BSAVE-ALL
 ['] BADVANCE CATCH OB-STATE-ERROR S" backend IRQ observer forbidden" CHECK BSAME
 0 BA OB-TIMER@ OPT>IRQ-XT + ! BA OB-DIVERGED? FALSE S" preflight errors not sticky" CHECK BCLEAN ;
: TEST-B-ADVANCE-RANGE-AND-PARTIAL ( -- )
 BNEW TIME-MAX 3 - DUP BA OB-PHASE@ OPH>NOW + ! DUP BA OB-PHASE@ OPH>NEXT-GRID + ! BAT !
 1 BA OB-PHASE@ OPH>INDEX + ! BSAVE-ALL
 ['] BADVANCE CATCH TIME-RANGE-ERROR S" unrepresentable next native rejects before actual state" CHECK BSAME
 BA OB-DIVERGED? FALSE S" range preflight not sticky" CHECK BCLEAN
 BNEW 255 36 BA OB-FM@ FM-WRITE 3 37 BA OB-FM@ FM-WRITE 133 39 BA OB-FM@ FM-WRITE
 TIME-MAX 80 - BA OB-TIMER@ OPT>DEADLINE-A + !
 TIME-MAX 7 - DUP BA OB-PHASE@ OPH>NOW + ! DUP BA OB-PHASE@ OPH>NEXT-GRID + ! BAT !
 ['] BADVANCE CATCH TIME-RANGE-ERROR S" advance preserves original partial reload overflow" CHECK
 BA OB-DIVERGED? TRUE S" actual timer partial failure sticky" CHECK
 BA OB-ERROR@ TIME-RANGE-ERROR S" original range error diagnostic" CHECK
 BA OB-ERROR-CLOCK@ TIME-MAX 7 - S" failed advance target retained" CHECK
 BA OB-TIMER@ OPT-STATUS@ 1 S" earlier successful expiry retained" CHECK
 BA OB-OPN@ OPN>STATUS + @ 1 S" completed expiry synchronized despite error" CHECK
 0 BA OB-TIMER@ OPT-DEADLINE@ TIME-MAX 8 - S" failed second expiry not consumed" CHECK
 2 0 BA OB-FM@ FM-CSM-LIVE@ 1 S" earlier successful CSM retained" CHECK
 BA OB-PHASE@ OPH-TICKS@ 0 S" failed OPT prevents phase plan commit" CHECK
 BA OB-SEQUENCE@ 0 S" failed advance cannot consume raw sequence" CHECK
 BA OB-DAC@ 0 S" failed advance never computes a new DAC" CHECK BCLEAN ;
TEST-B-COLD TEST-B-REPLAY TEST-B-TIMER-ORDER TEST-B-STEP-STATE TEST-B-PREFLIGHT TEST-B-CORRUPTION
TEST-B-INIT-GUARD TEST-B-PARTIAL-FAULT TEST-B-OVERFLOW TEST-B-MORE-PREFLIGHT TEST-B-ALL-SCALES TEST-B-WARM-HELD TEST-B-TIMER-PARTIAL TEST-B-CH3
TEST-B-ADVANCE-OFFGRID TEST-B-ADVANCE-SAME-DUE TEST-B-ADVANCE-NONNATIVE-TIMER TEST-B-ADVANCE-PREFLIGHT TEST-B-ADVANCE-RANGE-AND-PARTIAL TEST-END BYE
