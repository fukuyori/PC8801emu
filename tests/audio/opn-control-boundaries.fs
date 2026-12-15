INCLUDE ./../../src/audio/opn-control.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE
ALSO PC88-OPN-TIMED-BUS ALSO PC88-OPN-BACKEND ALSO PC88-OPN-CONTROL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE JF /FM ALLOT CREATE JO /OPN ALLOT CREATE JT /OPT ALLOT CREATE JPHASE /OPH ALLOT CREATE JB /OTB ALLOT
CREATE JK /OB ALLOT CREATE JC /OC ALLOT
CREATE JF2 /FM ALLOT CREATE JO2 /OPN ALLOT CREATE JT2 /OPT ALLOT CREATE JP2 /OPH ALLOT CREATE JB2 /OTB ALLOT
CREATE JK2 /OB ALLOT CREATE JC2 /OC ALLOT
CREATE JSF /FM ALLOT CREATE JSO /OPN ALLOT CREATE JST /OPT ALLOT CREATE JSP /OPH ALLOT CREATE JSB /OTB ALLOT
CREATE JSK /OB ALLOT CREATE JSC /OC ALLOT CREATE JSQ E-CAPACITY /EVENT * ALLOT
VARIABLE JCOUNT VARIABLE JSERIAL VARIABLE JOLD-SERIAL VARIABLE JLAST-ID
: J-COLD ( -- )
 E-RESET MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT SCHED-INIT
 JF JT OPT-INIT JF JO OPN-INIT JPHASE OPH-INIT JB /OTB ERASE JO JT JPHASE JB OTB-INIT
 JK /OB ERASE 0 0 JK OB-INIT JC /OC ERASE JB JK JC OC-INIT JC OC-ATTACH
 JF2 JT2 OPT-INIT JF2 JO2 OPN-INIT JP2 OPH-INIT JB2 /OTB ERASE JO2 JT2 JP2 JB2 OTB-INIT
 JK2 /OB ERASE 1 0 JK2 OB-INIT JC2 /OC ERASE JB2 JK2 JC2 OC-INIT JC2 OC-ATTACH ;
: J-REACH { ns -- }
 MAIN-CPU CPU-SELECT ns MAIN-HZ NS>T-CEIL CYCLES ! CPU-FLUSH
 SUB-CPU CPU-SELECT ns SUB-HZ NS>T-CEIL CYCLES ! CPU-FLUSH ns SCHED-RUN ;
: J-REACH0 ( -- ) 0 J-REACH ;
: J-W { value reg at -- } reg at JB OTB-ADDRESS! value at JB OTB-DATA! ;
: J-W2 { value reg at -- } reg at JB2 OTB-ADDRESS! value at JB2 OTB-DATA! ;
: J-SLOT ( -- slot ) 0 JC OC-SLOT ;
: J-SAVE ( -- )
 JF JSF /FM MOVE JO JSO /OPN MOVE JT JST /OPT MOVE JPHASE JSP /OPH MOVE JB JSB /OTB MOVE
 JK JSK /OB MOVE JC JSC /OC MOVE E-QUEUE JSQ E-CAPACITY /EVENT * MOVE E-COUNT @ JCOUNT ! E-LAST-SERIAL @ JSERIAL ! ;
: J-SAME ( -- )
 JF /FM JSF /FM COMPARE 0 S" reject preserves front FM" CHECK JO /OPN JSO /OPN COMPARE 0 S" reject preserves front OPN" CHECK
 JT /OPT JST /OPT COMPARE 0 S" reject preserves front timer" CHECK JPHASE /OPH JSP /OPH COMPARE 0 S" reject preserves front phase" CHECK
 JB /OTB JSB /OTB COMPARE 0 S" reject preserves front bus" CHECK JK /OB JSK /OB COMPARE 0 S" reject preserves backend" CHECK
 JC /OC JSC /OC COMPARE 0 S" reject preserves controller" CHECK E-QUEUE E-CAPACITY /EVENT * JSQ E-CAPACITY /EVENT * COMPARE 0 S" reject preserves event bytes" CHECK
 E-COUNT @ JCOUNT @ S" reject preserves E count" CHECK E-LAST-SERIAL @ JSERIAL @ S" reject preserves E serial" CHECK ;
: J-CLEAN ( -- )
 JC OC>GUARD + @ 0 S" OC guard clean" CHECK JB OTB>GUARD + @ 0 S" OTB guard clean" CHECK
 /OPH 0 DO JB OTB>WORK + I + C@ 0 S" OTB work clean" CHECK LOOP ;
: J-DUMMY ( at value -- ) 2DROP ;
: J-ADD ( -- ) 1 0 JB OTB-ADDRESS! ;
: J-CANCEL ( -- ) JC OC-CANCEL ;
: J-MUTATE ( -- ) JC OC-ATTACH ;
: TEST-J-IMMUTABLE-ORDER ( -- )
 J-COLD
 34 164 0 J-W 105 160 0 J-W 85 184 0 J-W 47 0 JB OTB-ADDRESS! 90 6 0 J-W
 0 JB OTB-WARM-RESET 85 184 0 J-W 46 0 JB OTB-ADDRESS! 45 0 JB OTB-ADDRESS!
 JC OC-SEQUENCE@ 14 S" every raw including ignored and warm retained" CHECK
 JK OB-SEQUENCE@ 0 S" frontend never updates backend inline" CHECK
 184 JK OB-FM@ FM-REG@ 0 S" backend ignored raw initially zero" CHECK
 J-REACH0 JK OB-SEQUENCE@ 14 S" all immutable same-clock records consumed in order" CHECK
 JK OB-OPN@ OPN-ADDRESS@ 45 S" final address follows raw order" CHECK
 JK OB-OPN@ OPN-PRESCALE@ 6 S" prescale2 then 2E stays2 then2D restores6" CHECK
 6 JK OB-OPN@ OPN-SSG-REG@ 0 S" warm clears preceding SSG data" CHECK
 160 JK OB-FM@ FM-REG@ 0 S" warm clears preceding frequency" CHECK
 184 JK OB-FM@ FM-REG@ 0 S" ignored OPNA register remains ignored after warm" CHECK
 JK OB-OPN@ OPN>BUSY-END + @ 64 S" final DATA used old scale2 BUSY before address-only6" CHECK
 JC OC-USED 0 S" all delivered slots freed" CHECK
 0 JK OB-NATIVE-STEP 0 S" warm-reset chip emits silent first native" CHECK J-CLEAN ;
: TEST-J-TWO-CONTEXTS ( -- )
 J-COLD 1 6 0 J-W 2 6 0 J-W2 3 6 0 J-W 4 6 0 J-W2
 3 JC2 OC-SLOT OCS>EVENT + @ JLAST-ID ! J-REACH0
 6 JK OB-OPN@ OPN-SSG-REG@ 3 S" first context sequence independent" CHECK
 6 JK2 OB-OPN@ OPN-SSG-REG@ 4 S" second context sequence independent" CHECK
 JK OB-SEQUENCE@ 4 S" context1 own sequence" CHECK JK2 OB-SEQUENCE@ 4 S" context2 own sequence" CHECK
 SCHED-LAST-ID @ JLAST-ID @ S" final same-time dispatch keeps actual event serial" CHECK
 JC OC-USED 0 S" first ring drained" CHECK JC2 OC-USED 0 S" second ring drained" CHECK ;
: TEST-J-CLEAN-REJECT ( -- )
 J-COLD 16 0 DO I 0 JB OTB-ADDRESS! LOOP J-SAVE
 ['] J-ADD CATCH E-FULL-ERROR S" actual ring full clean rejection" CHECK J-SAME
 J-COLD E-CAPACITY 0 DO 1000 E-SAMPLE 99 ['] J-DUMMY 0 SCHED-EVENT DROP LOOP J-SAVE
 ['] J-ADD CATCH E-FULL-ERROR S" actual shared E full clean rejection" CHECK J-SAME
 J-COLD E-LAST-SERIAL @ JOLD-SERIAL ! TIME-MAX E-LAST-SERIAL ! J-SAVE
 ['] J-ADD CATCH E-SERIAL-ERROR S" actual serial exhaustion clean rejection" CHECK J-SAME JOLD-SERIAL @ E-LAST-SERIAL !
 J-COLD 0 SCHED-LAST-AT ! E-SAMPLE SCHED-LAST-CLASS ! J-SAVE
 ['] J-ADD CATCH SCHED-ORDER-ERROR S" actual past-class clean rejection" CHECK J-SAME J-CLEAN ;
: J-RESERVE-FAIL { bus | token error -- token error }
 ['] OC-HOOK-RESERVE bus OTB>JRESERVE + ! bus OC-HOOK-RESERVE TO error TO token
 -7791 THROW ;
: J-PUBLISH-FAIL { bus -- }
 ['] OC-HOOK-PUBLISH bus OTB>JPUBLISH + ! bus OC-HOOK-PUBLISH -7792 THROW ;
: J-LATE-PUBLISH { bus -- token error }
 ['] OC-HOOK-RESERVE bus OTB>JRESERVE + ! bus OC-HOOK-RESERVE
 ['] J-PUBLISH-FAIL bus OTB>JPUBLISH + ! ;
: TEST-J-TRUSTED-THROW ( -- )
 J-COLD ['] J-RESERVE-FAIL JB OTB>JRESERVE + !
 ['] J-ADD CATCH -7791 S" unexpected trusted reserve throw preserves error" CHECK
 JB OTB-POISONED? TRUE S" reserve uncertainty poisons front" CHECK
 JB OTB-JOURNAL-PHASE@ OTB-J-RESERVING S" reserve phase retained" CHECK
 JC OC-USED 1 S" allocated but unreturned reserved slot not freed" CHECK
 J-SLOT OCS>STATE + @ OC-RESERVED S" unknown token reservation retained" CHECK
 ['] J-MUTATE CATCH OC-POISON-ERROR S" front reservation error propagates to OC" CHECK
 JC OC-ERROR@ -7791 S" original trusted reserve error diagnostic" CHECK
 JC OC-CANCEL JC OC-USED 0 S" explicit cancel proves queued uncertain reservation" CHECK J-CLEAN
 J-COLD ['] J-LATE-PUBLISH JB OTB>JRESERVE + !
 ['] J-ADD CATCH -7792 S" trusted publish throw after slot commit preserves error" CHECK
 J-SLOT OCS>STATE + @ OC-COMMITTED S" committed slot retained despite publish return failure" CHECK
 JB OTB-JOURNAL-PHASE@ OTB-J-RAW-STARTED S" front does not invent successful publish return" CHECK
 JO OPN-ADDRESS@ 1 S" raw already committed" CHECK
 ['] J-MUTATE CATCH OC-POISON-ERROR S" published uncertainty stops controller" CHECK
 SCHED-STOPPED @ TRUE S" idle poison detection globally stops scheduler" CHECK J-CLEAN ;
: J-GPIO-FAIL ( value now opn -- ) 2DROP DROP -7793 THROW ;
: J-GPIO-WRITE ( -- ) 165 0 JB OTB-DATA! ;
: TEST-J-GPIO ( -- )
 J-COLD ['] J-GPIO-FAIL 0 JB OTB-OUTPUTS! 64 7 0 J-W 14 0 JB OTB-ADDRESS!
 ['] J-GPIO-WRITE CATCH -7793 S" GPIO failure after actual publication" CHECK
 3 JC OC-SLOT OCS>STATE + @ OC-COMMITTED S" GPIO record kept committed" CHECK
 JB OTB-JOURNAL-PHASE@ OTB-J-PUBLISHED S" GPIO failure follows publish" CHECK
 ['] J-MUTATE CATCH OC-POISON-ERROR S" GPIO fault copied on idle mutation" CHECK
 JC OC-ERROR@ -7793 S" GPIO original diagnostic" CHECK J-REACH0 E-COUNT @ 4 S" stopped RUN retains queue" CHECK J-CLEAN ;
: TEST-J-RECORD-CORRUPTION ( -- )
 5 0 DO J-COLD J-ADD
  I CASE
   0 OF JK2 J-SLOT OCS>RECORD + OBR>OWNER + ! ENDOF
   1 OF 99 J-SLOT OCS>RECORD + OBR>GENERATION + ! ENDOF
   2 OF 2 J-SLOT OCS>RECORD + OBR>SEQUENCE + ! ENDOF
   3 OF 1 J-SLOT OCS>RECORD + OBR>STAMP + ! ENDOF
   4 OF 1 J-SLOT OCS>RECORD + OBR>CLOCK + ! ENDOF
  ENDCASE
  ['] J-REACH0 CATCH OC-PAYLOAD-ERROR S" corrupted immutable record rejected" CHECK
  JK OB-SEQUENCE@ 0 S" corrupted record never applies" CHECK JC OC-POISONED? TRUE S" corruption poisons owner" CHECK
  J-SLOT OCS>POPPED + @ 1 S" record corruption still has genuine pop proof" CHECK
  JC OC-CANCEL JC OC-USED 0 S" known popped corrupt slot canceled at explicit stop" CHECK J-CLEAN
 LOOP ;
: TEST-J-STALE-ID ( -- )
 J-COLD J-ADD J-SLOT OCS>EVENT + 1 SWAP +!
 ['] J-REACH0 CATCH OC-PAYLOAD-ERROR S" stale ID cannot impersonate current dispatch" CHECK
 J-SLOT OCS>POPPED + @ 0 S" stale ID cannot obtain known pop proof" CHECK
 ['] J-CANCEL CATCH OC-PAYLOAD-ERROR S" unknown cancel false does not release stale slot" CHECK
 JC OC-USED 1 S" uncertain stale slot lifetime retained" CHECK
 J-COLD J-ADD J-SLOT OCS>EVENT + @ E-CANCEL TRUE S" fixture externally removes actual event" CHECK
 ['] J-CANCEL CATCH OC-PAYLOAD-ERROR S" missing event rejected before slot reuse" CHECK JC OC-USED 1 S" unknown missing slot retained" CHECK ;
: TEST-J-CLOCK-BOUNDARY ( -- )
 J-COLD 0 JK OB-NATIVE-STEP DROP 1 72 JB OTB-ADDRESS!
 J-SLOT OCS>STAMP + @ 18028 S" original72 stamp floor" CHECK
 J-SLOT OCS>RECORD + OBR>CLOCK + @ 72 S" record retains72 not inverse71" CHECK
 18028 J-REACH JK OB-NOW@ 72 S" delivery uses original clock" CHECK
 JK OB-PHASE@ OPH-TICKS@ 1 S" CPU raw precedes coincident native72" CHECK
 72 JK OB-NATIVE-STEP DROP JK OB-PHASE@ OPH-TICKS@ 2 S" explicit native72 exactly once" CHECK ;
: J-INLINE ( value port -- ) 2DROP 0 J-SLOT OC-FIRE ;
: J-CPU-RUN ( -- ) 100 MAIN-CPU CPU-RUN ;
: TEST-J-INLINE-LIFETIME ( -- )
 J-COLD J-ADD $D3 MAIN-RAM C! 0 MAIN-RAM 1+ C!
 MAIN-CPU CPU-SELECT ['] J-INLINE PORT-OUT-XT ! CPU-FLUSH
 ['] J-CPU-RUN CATCH OC-PAYLOAD-ERROR S" actual CPU inline cannot pop scheduler notification" CHECK
 J-SLOT OCS>POPPED + @ 0 S" actual inline leaves pop proof false" CHECK
 E-COUNT @ 1 S" actual event not consumed by inline" CHECK J-CLEAN
 \ Only whole-machine queue reset permits discarding uncertain old contexts.
 E-RESET MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT SCHED-INIT
 J-COLD J-ADD J-REACH0 JK OB-SEQUENCE@ 1 S" explicit whole cold rebuild uses only new events" CHECK ;
: J-ABORT-FAIL { bus -- }
 ['] OC-HOOK-ABORT bus OTB>JABORT + ! bus OC-HOOK-ABORT -7794 THROW ;
: J-LATE-PREFAIL { bus -- token error }
 ['] OC-HOOK-RESERVE bus OTB>JRESERVE + ! bus OC-HOOK-RESERVE
 0 JT OPT>SCALE + ! 0 JT OPT>DEADLINE-A + ! ;
: J-LATE-ABORTFAIL { bus -- token error }
 bus J-LATE-PREFAIL ['] J-ABORT-FAIL bus OTB>JABORT + ! ;
: TEST-J-PRE-RAW-ABORT ( -- )
 J-COLD ['] J-LATE-PREFAIL JB OTB>JRESERVE + !
 ['] J-ADD CATCH -9100 S" injected preRAW timer error preserved through real abort" CHECK
 JC OC-USED 0 S" real abort releases confirmed reserved event" CHECK E-COUNT @ 0 S" aborted event gone" CHECK
 JB OTB-POISONED? FALSE S" completed abort has no publication poison" CHECK
 JO OPN-ADDRESS@ 0 S" preRAW failure never applies address" CHECK
 0 JT OPT-DEADLINE@ 0 S" failed injected expiry remains unconsumed" CHECK
 JC OC-SEQUENCE@ 0 S" aborted preRAW reservation consumes no raw sequence" CHECK
 JPHASE OPH-INDEX@ 0 S" phase prediction not committed on timer failure" CHECK J-CLEAN
 J-COLD ['] J-LATE-ABORTFAIL JB OTB>JRESERVE + !
 ['] J-ADD CATCH -9100 S" abort proxy throw does not replace initial timer cause" CHECK
 JB OTB-POISONED? TRUE S" unexpected abort return poisons" CHECK
 JB OTB-ERROR@ -9100 S" primary timer diagnostic kept" CHECK
 JB OTB-JOURNAL-PHASE@ OTB-J-RESERVED S" front retains uncertain abort token metadata" CHECK
 JB OTB-JOURNAL-TOKEN@ 0<> TRUE S" uncertain abort diagnostic retains nonzero token" CHECK
 JC OC-USED 0 S" actual cancel side effect not rolled back" CHECK J-CLEAN ;
: TEST-J-SOURCE-GENERATIONS ( -- )
 3 0 DO J-COLD J-ADD
  I CASE 0 OF 1 JB OTB>GENERATION + ! ENDOF 1 OF 2 JK OB>EPOCH + ! ENDOF 2 OF 1 JK OB>GENERATION + ! ENDOF ENDCASE
  ['] J-REACH0 CATCH OC-STATE-ERROR S" changed source identity rejected at actual delivery" CHECK
  JK OB-SEQUENCE@ 0 S" changed identity applies no old raw" CHECK JC OC-POISONED? TRUE S" changed identity failstop" CHECK
  J-SLOT OCS>POPPED + @ 1 S" actual LASTID proves pop before source identity check" CHECK
  J-SLOT OCS>STATE + @ OC-COMMITTED S" identity failure preserves unapplied committed slot" CHECK J-CLEAN
 LOOP ;
: J-REACH1NS ( -- ) 1 J-REACH ;
: TEST-J-DISPATCH-KEYS ( -- )
 J-COLD J-ADD E-DEVICE-DUE E-QUEUE E-CLASS + !
 ['] J-REACH0 CATCH OC-PAYLOAD-ERROR S" actual wrong LASTCLASS cannot prove pop" CHECK
 J-SLOT OCS>POPPED + @ 0 S" class mismatch leaves pop proof false" CHECK
 J-COLD J-ADD 1 E-QUEUE E-DEVICE + !
 ['] J-REACH0 CATCH OC-PAYLOAD-ERROR S" actual wrong device cannot impersonate MAIN" CHECK
 J-SLOT OCS>POPPED + @ 0 S" device mismatch leaves pop proof false" CHECK
 J-COLD J-ADD 1 E-QUEUE E-TIME + !
 ['] J-REACH1NS CATCH OC-PAYLOAD-ERROR S" actual wrong occurrence stamp rejected" CHECK
 J-SLOT OCS>POPPED + @ 0 S" stamp mismatch leaves pop proof false" CHECK J-CLEAN ;
TEST-J-IMMUTABLE-ORDER TEST-J-TWO-CONTEXTS TEST-J-CLEAN-REJECT TEST-J-TRUSTED-THROW TEST-J-GPIO
TEST-J-RECORD-CORRUPTION TEST-J-STALE-ID TEST-J-CLOCK-BOUNDARY TEST-J-INLINE-LIFETIME TEST-J-PRE-RAW-ABORT TEST-J-SOURCE-GENERATIONS TEST-J-DISPATCH-KEYS TEST-END BYE
