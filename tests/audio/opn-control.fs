INCLUDE ./../../src/audio/opn-control.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE
ALSO PC88-OPN-TIMED-BUS ALSO PC88-OPN-BACKEND ALSO PC88-OPN-CONTROL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CF /FM ALLOT CREATE CO /OPN ALLOT CREATE CT /OPT ALLOT CREATE CP /OPH ALLOT CREATE CB /OTB ALLOT
CREATE C-ALT /OC ALLOT CREATE CK /OB ALLOT CREATE CC /OC ALLOT CREATE CC-SAVED /OC ALLOT
CREATE CB-SAVED /OTB ALLOT CREATE CK-SAVED /OB ALLOT
CREATE CQ-SAVED E-CAPACITY /EVENT * ALLOT
VARIABLE CSLOT VARIABLE CERROR VARIABLE CSERIAL VARIABLE CCOUNT VARIABLE CFIRE VARIABLE C-BEFORE-SERIAL
: C-NO-DISPATCH ( at payload -- ) 2DROP 1 CFIRE +! ;
: C-FRESH ( -- )
 E-RESET MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT SCHED-INIT
 CF CT OPT-INIT CF CO OPN-INIT CP OPH-INIT CB /OTB ERASE CO CT CP CB OTB-INIT
 CK /OB ERASE 0 0 CK OB-INIT CC /OC ERASE CB CK CC OC-INIT 0 CFIRE ! ;
: C-SAVE ( -- ) CC CC-SAVED /OC MOVE CB CB-SAVED /OTB MOVE CK CK-SAVED /OB MOVE
 E-QUEUE CQ-SAVED E-CAPACITY /EVENT * MOVE E-COUNT @ CCOUNT ! E-LAST-SERIAL @ CSERIAL ! ;
: C-SAME ( -- )
 CC /OC CC-SAVED /OC COMPARE 0 S" control unchanged" CHECK
 CB /OTB CB-SAVED /OTB COMPARE 0 S" front unchanged" CHECK CK /OB CK-SAVED /OB COMPARE 0 S" backend unchanged" CHECK
 E-QUEUE E-CAPACITY /EVENT * CQ-SAVED E-CAPACITY /EVENT * COMPARE 0 S" event bytes unchanged" CHECK
 E-COUNT @ CCOUNT @ S" queue count unchanged" CHECK E-LAST-SERIAL @ CSERIAL @ S" event serial unchanged" CHECK ;
: C-RESERVE ( -- token error ) OB-ADDRESS 45 0 0 ['] C-NO-DISPATCH CC OC-RESERVE ;
: C-GET ( -- ) C-RESERVE CERROR ! CSLOT ! ;
: C-PUBLISH ( -- ) CSLOT @ CC OC-PUBLISH ;
: C-ABORT ( -- ) CSLOT @ CC OC-ABORT ;
: C-CANCEL ( -- ) CC OC-CANCEL ;
: C-COLD-INIT ( -- ) CB CK CC OC-INIT ;
: C-CLEAN ( -- ) CC OC>GUARD + @ 0 S" core guard cleared" CHECK ;
: TEST-C-COLD ( -- )
 C-FRESH /OC 2848 S" context extent" CHECK /OC-SLOT 168 S" slot extent" CHECK
 CC OC-READY? TRUE S" core ready without front hook attachment" CHECK
 CB OTB-JOURNAL-OWNER@ 0 S" no incomplete hooks bound" CHECK CC OC-USED 0 S" cold all slots free" CHECK
 CC OC-SEQUENCE@ 0 S" cold sequence zero" CHECK
 16 0 DO I CC OC-SLOT OCS>STATE + @ OC-FREE S" every cold slot free" CHECK LOOP
 CC (OC-DRIVER-HEALTH?) TRUE S" owner0 manual mode is healthy" CHECK
 C-SAVE CC OC-FRONT@ DROP CC OC-BACKEND@ DROP CC OC-GENERATION@ DROP CC OC-SEQUENCE@ DROP CC OC-USED DROP
 CC OC-READY? DROP CC OC-POISONED? DROP CC OC-ERROR@ DROP C-SAME ;
: TEST-C-RESERVE ( -- )
 C-FRESH C-GET CERROR @ 0 S" core reserve succeeds" CHECK CSLOT @ 0<> TRUE S" reserve token nonzero" CHECK
 CSLOT @ OCS>STATE + @ OC-RESERVED S" slot reserved" CHECK E-COUNT @ 1 S" scheduler slot reserved before raw" CHECK
 CSLOT @ OCS>EVENT + @ E-QUEUE E-SERIAL + @ S" immutable event ID captured" CHECK
 CSLOT @ OCS>RECORD + OBR>OWNER + @ CK S" record backend owner distinct from controller" CHECK
 CSLOT @ OCS>RECORD + OBR>VALUE + @ 45 S" raw value captured" CHECK
 CSLOT @ OCS>RECORD + OBR>SEQUENCE + @ 1 S" proposed sequence1" CHECK
 CC OC-SEQUENCE@ 0 S" reservation does not consume sequence" CHECK
 C-RESERVE OC-STATE-ERROR S" only one unpublished reservation at a time" CHECK 0 S" rejected second token zero" CHECK
 C-PUBLISH CC OC-SEQUENCE@ 1 S" publish consumes sequence once" CHECK CSLOT @ OCS>STATE + @ OC-COMMITTED S" committed slot" CHECK
 CFIRE @ 0 S" reservation/publication do not dispatch" CHECK
 C-CANCEL E-COUNT @ 0 S" cancel removes scheduled record" CHECK CC OC-USED 0 S" canceled slots free" CHECK
 CC OC-READY? FALSE S" cancel leaves stopped" CHECK
 ['] C-RESERVE CATCH OC-STATE-ERROR S" stopped core rejects future reservations" CHECK C-CLEAN ;
: TEST-C-ABORT ( -- )
 C-FRESH C-GET C-ABORT E-COUNT @ 0 S" abort confirms scheduler cancellation" CHECK CC OC-USED 0 S" abort releases slot" CHECK
 CC OC-SEQUENCE@ 0 S" abort preserves sequence" CHECK CC OC-READY? TRUE S" abort alone keeps ready" CHECK
 C-GET C-PUBLISH CSLOT @ OCS>SEQUENCE + @ 1 S" replacement after abort still sequence1" CHECK
 ['] C-ABORT CATCH OC-PAYLOAD-ERROR S" cannot abort committed record" CHECK CC OC-POISONED? TRUE S" invalid abort poisons" CHECK C-CLEAN ;
: TEST-C-CAPACITY ( -- )
 C-FRESH OC-CAPACITY 0 DO C-GET CERROR @ 0 S" ring reserve" CHECK C-PUBLISH LOOP
 CC OC-USED OC-CAPACITY S" all ring slots occupied" CHECK E-COUNT @ OC-CAPACITY S" all have independent E slot" CHECK
 C-SAVE C-RESERVE E-FULL-ERROR S" full ring returns ordinary error" CHECK 0 S" ring full token zero" CHECK C-SAME
 CC OC-POISONED? FALSE S" ring full not poison" CHECK C-CANCEL
 C-FRESH E-CAPACITY 0 DO 1000 E-SAMPLE 99 ['] C-NO-DISPATCH 0 SCHED-EVENT DROP LOOP
 C-SAVE C-RESERVE E-FULL-ERROR S" full shared queue ordinary rejection" CHECK 0 S" full queue token zero" CHECK C-SAME
 CC OC-USED 0 S" failed E reservation releases provisional ring slot" CHECK
 C-FRESH E-LAST-SERIAL @ C-BEFORE-SERIAL ! TIME-MAX E-LAST-SERIAL ! C-SAVE C-RESERVE E-SERIAL-ERROR S" serial exhaustion ordinary rejection" CHECK 0 S" serial token zero" CHECK C-SAME C-BEFORE-SERIAL @ E-LAST-SERIAL ! ;
: TEST-C-CANCEL-PROOF ( -- )
 C-FRESH C-GET CSLOT @ OCS>EVENT + @ E-CANCEL TRUE S" fixture removes event outside controller" CHECK
 ['] C-CANCEL CATCH OC-PAYLOAD-ERROR S" unknown cancel false cannot release slot" CHECK
 CC OC-POISONED? TRUE S" unknown missing event poisons" CHECK CC OC-READY? FALSE S" failed cancel stopped" CHECK
 CC OC-USED 1 S" uncertain slot retained" CHECK CSLOT @ OCS>EVENT + @ 0<> TRUE S" uncertain event diagnostic retained" CHECK C-CLEAN
 C-FRESH C-GET 123 E-QUEUE E-PAYLOAD + !
 ['] C-CANCEL CATCH OC-PAYLOAD-ERROR S" mismatched event identity not canceled" CHECK E-COUNT @ 1 S" unrelated tampered event retained" CHECK
 CC OC-USED 1 S" tampered slot retained" CHECK ;
: TEST-C-PUBLISH-PROOF ( -- )
 C-FRESH C-GET 999 CSLOT @ OCS>GENERATION + !
 ['] C-PUBLISH CATCH OC-PAYLOAD-ERROR S" stale slot generation rejected" CHECK CC OC-POISONED? TRUE S" stale publish poisons" CHECK
 CC OC-SEQUENCE@ 0 S" stale publish never commits" CHECK C-CLEAN ;
: TEST-C-INIT-BOUNDARY ( -- )
 C-FRESH C-GET ['] C-COLD-INIT CATCH OC-STATE-ERROR S" constructor cannot forget pending events" CHECK
 C-CANCEL ['] C-COLD-INIT CATCH OC-STATE-ERROR S" same source generation cannot reset sequence" CHECK
 CF CT OPT-INIT CF CO OPN-INIT CP OPH-INIT CO CT CP CB OTB-INIT 0 1 CK OB-INIT
 CB CK CC OC-INIT CC OC-GENERATION@ 1 S" new cold source identities permit new control generation" CHECK
 C-FRESH 1 CF FM-MODIFIED + ! C-SAVE ['] C-COLD-INIT CATCH OC-STATE-ERROR S" same generation rejected even with dirty source" CHECK C-SAME ;
: TEST-C-ORDER-AND-REENTRY ( -- )
 C-FRESH 0 SCHED-LAST-AT ! E-SAMPLE SCHED-LAST-CLASS ! C-SAVE
 C-RESERVE SCHED-ORDER-ERROR S" no past-class CPU reservation" CHECK 0 S" order rejection token zero" CHECK C-SAME
 C-FRESH 1 CC OC>GUARD + ! ['] C-RESERVE CATCH OC-REENTRY-ERROR S" core reentry rejected" CHECK
 0 CC OC>GUARD + ! C-CLEAN ;
: C-ALT-INIT ( -- ) CB CK C-ALT OC-INIT ;
: C-ALIAS-INIT ( -- ) CB CK CB OC-INIT ;
: C-BAD-RESERVE ( -- token error ) OB-ADDRESS 256 0 0 ['] C-NO-DISPATCH CC OC-RESERVE ;
: TEST-C-COLD-REJECT ( -- )
 C-FRESH C-ALT /OC ERASE 1 CF FM-MODIFIED + !
 ['] C-ALT-INIT CATCH OC-STATE-ERROR S" actual cold dirty default7 required" CHECK
 7 CF FM-MODIFIED + ! 0 CF FM-OPERATORS + FM-OP-EG-ATTEN + !
 ['] C-ALT-INIT CATCH OC-STATE-ERROR S" actual cold attenuation1023 required" CHECK
 C-FRESH C-ALT /OC ERASE 1 CO OPN>BUSY-END + ! ['] C-ALT-INIT CATCH OC-STATE-ERROR S" noncold BUSY rejected" CHECK
 C-FRESH C-SAVE ['] C-ALIAS-INIT CATCH OC-ARGUMENT-ERROR S" typed self marker cannot bypass overlap check" CHECK C-SAME
 C-FRESH C-ALT /OC ERASE MAIN-CPU CPU-SELECT 1 CYCLES ! CPU-FLUSH
 ['] C-ALT-INIT CATCH OC-STATE-ERROR S" actual CPU markers must both be cold" CHECK ;
: TEST-C-SOURCE-INPUTS ( -- )
 C-FRESH C-SAVE C-BAD-RESERVE OC-ARGUMENT-ERROR S" byte invalid ordinary rejection" CHECK 0 S" invalid token zero" CHECK C-SAME
 1 CB OTB>GENERATION + ! C-SAVE C-RESERVE OC-STATE-ERROR S" changed source generation rejected" CHECK 0 S" changed source token zero" CHECK C-SAME
 C-FRESH OB-ADDRESS 1 0 72 ['] C-NO-DISPATCH CC OC-RESERVE CERROR ! CSLOT !
 CERROR @ 0 S" original72 marker reserved" CHECK CSLOT @ OCS>STAMP + @ 18028 S" event stamp floors original marker" CHECK
 CSLOT @ OCS>RECORD + OBR>CLOCK + @ 72 S" record preserves72 rather than reverse-floor71" CHECK C-ABORT
 C-GET 9 CSLOT @ OCS>RECORD + OBR>SEQUENCE + !
 ['] C-PUBLISH CATCH OC-PAYLOAD-ERROR S" changed record sequence rejected before commit" CHECK CC OC-POISONED? TRUE S" changed immutable payload poisons" CHECK ;
: TEST-C-CANCEL-OTHERS ( -- )
 C-FRESH C-GET C-PUBLISH C-GET C-PUBLISH
 1000 E-SAMPLE 99 ['] C-NO-DISPATCH 123 SCHED-EVENT DROP
 C-CANCEL E-COUNT @ 1 S" cancel retains unrelated device event" CHECK
 E-QUEUE E-PAYLOAD + @ 123 S" unrelated payload intact" CHECK
 CC OC-SEQUENCE@ 2 S" stopped cancel does not rewind published sequence" CHECK
 C-FRESH C-GET C-PUBLISH ['] C-PUBLISH CATCH OC-PAYLOAD-ERROR S" double publish rejected" CHECK
 CC OC-SEQUENCE@ 1 S" double publish cannot advance sequence" CHECK
 CC OC-ERROR-EVENT@ CSLOT @ OCS>EVENT + @ S" fault identifies pending scheduler record" CHECK ;
: TEST-C-RAW-COLD ( -- )
 C-FRESH C-ALT /OC ERASE 1 CF 48 + C!
 ['] C-ALT-INIT CATCH OC-STATE-ERROR S" noncold raw register rejected before binding" CHECK ;
: CI-FRESH ( -- ) C-FRESH CC OC-ATTACH ;
: CI-WRITE { value reg at -- } reg at CB OTB-ADDRESS! value at CB OTB-DATA! ;
: CI-REACH { ns -- }
 MAIN-CPU CPU-SELECT ns MAIN-HZ NS>T-CEIL CYCLES ! CPU-FLUSH
 SUB-CPU CPU-SELECT ns SUB-HZ NS>T-CEIL CYCLES ! CPU-FLUSH ns SCHED-RUN ;
: CI-REACH0 ( -- ) 0 CI-REACH ;
: CI-REACH1 ( -- ) 1 MAIN-HZ T>NS CI-REACH ;
: CI-PATCH ( -- )
 34 164 0 CI-WRITE 105 160 0 CI-WRITE 7 176 0 CI-WRITE
 1 48 0 CI-WRITE 31 80 0 CI-WRITE 240 40 0 CI-WRITE ;
: TEST-CI-ATTACH ( -- )
 CI-FRESH CC OC-ATTACHED? TRUE S" real hooks attached" CHECK CC OC-READY? TRUE S" READY2 remains boolean true" CHECK
 CB OTB-JOURNAL-OWNER@ CC S" front owner is controller" CHECK CC OC-ATTACH
 CI-PATCH CC OC-USED 12 S" real address/data reserve separate records" CHECK CK OB-SEQUENCE@ 0 S" frontend does not directly mutate backend" CHECK
 0 CI-REACH CC OC-USED 0 S" delivered records released" CHECK E-COUNT @ 0 S" dispatched queue empty" CHECK
 CK OB-SEQUENCE@ 12 S" all raw records replayed once" CHECK 160 CK OB-FM@ FM-REG@ 105 S" frequency raw replayed" CHECK
 0 CK OB-NATIVE-STEP 0<> TRUE S" native step uses replayed audible patch" CHECK
 CK OB-PHASE@ OPH-TICKS@ 1 S" manual native0 exactly once" CHECK
 0 40 72 CI-WRITE 72 MAIN-HZ T>NS CI-REACH CK OB-SEQUENCE@ 14 S" raw72 delivered before manual native72" CHECK
 CK OB-PHASE@ OPH-TICKS@ 1 S" replay skips only nonnative points" CHECK
 72 CK OB-NATIVE-STEP DROP CK OB-PHASE@ OPH-TICKS@ 2 S" explicit second native tick" CHECK ;
: CI-LAST-SLOT ( -- slot ) 0 CC OC-SLOT ;
: TEST-CI-FAULTS ( -- )
 CI-FRESH 1 1 CB OTB-ADDRESS!
 ['] CI-REACH1 CATCH -9162 S" undriven native0 rejects real replay" CHECK
 CC OC-POISONED? TRUE S" replay order failure poisons controller" CHECK
 CI-LAST-SLOT OCS>POPPED + @ 1 S" real dispatch proves popped" CHECK
 CI-LAST-SLOT OCS>STATE + @ OC-FAULT S" failed backend apply retained" CHECK
 CK OB-DIVERGED? FALSE S" backend preflight order failure did not itself mutate" CHECK
 CC OC-CANCEL CC OC-USED 0 S" known popped failed slot can be discarded during stop" CHECK
 CI-FRESH 1 0 CB OTB-ADDRESS! CI-LAST-SLOT OCS>RECORD + OBR>EPOCH + 1 SWAP +!
 ['] CI-REACH0 CATCH OC-PAYLOAD-ERROR S" corrupted immutable epoch fails actual dispatch" CHECK
 CC OC-POISONED? TRUE S" metadata mismatch poisons" CHECK CK OB-SEQUENCE@ 0 S" corrupt record not replayed" CHECK
 CI-FRESH 1 0 CB OTB-ADDRESS! CI-LAST-SLOT OCS>EVENT + 1 SWAP +!
 ['] CI-REACH0 CATCH OC-PAYLOAD-ERROR S" scheduler LASTID mismatch rejected" CHECK
 CI-LAST-SLOT OCS>POPPED + @ 0 S" invalid LASTID does not forge known-pop proof" CHECK ;
: CI-DIRECT-FIRE ( -- ) 0 CI-LAST-SLOT OC-FIRE ;
: TEST-CI-INLINE-REJECT ( -- )
 CI-FRESH 1 0 CB OTB-ADDRESS!
 ['] CI-DIRECT-FIRE CATCH OC-PAYLOAD-ERROR S" artificial directFIRE rejected" CHECK
 CI-LAST-SLOT OCS>POPPED + @ 0 S" direct call cannot mark popped" CHECK E-COUNT @ 1 S" real event remains queued" CHECK ;
: CI-GPIO-THROW ( value now opn -- ) 2DROP DROP -7780 THROW ;
: CI-OUTPUT ( -- ) 165 0 CB OTB-DATA! ;
: CI-NEXT-RESERVE ( -- ) OB-ADDRESS 1 0 0 ['] C-NO-DISPATCH CC OC-RESERVE 2DROP ;
: TEST-CI-GPIO ( -- )
 C-FRESH ['] CI-GPIO-THROW 0 CB OTB-OUTPUTS! CC OC-ATTACH
 64 7 0 CI-WRITE 14 0 CB OTB-ADDRESS!
 ['] CI-OUTPUT CATCH -7780 S" output fails after real journal publish" CHECK
 CC OC-USED 4 S" committed raw records retained on GPIOthrow" CHECK
 CB OTB-JOURNAL-PHASE@ OTB-J-PUBLISHED S" front knows publication completed" CHECK
 ['] CI-NEXT-RESERVE CATCH OC-POISON-ERROR S" next OC mutation detects front poison" CHECK
 CC OC-POISONED? TRUE S" front fault propagated to controller" CHECK CC OC-ERROR@ -7780 S" original GPIO diagnostic retained" CHECK
 SCHED-STOPPED @ TRUE S" idle-side front fault detection requests global scheduler stop" CHECK
 CI-REACH0 E-COUNT @ 4 S" ordinary RUN after stop leaves all records queued" CHECK
 SCHED-CONTINUE \ deliberate negative: clearing scheduler stop cannot repair poisoned owner
 ['] CI-REACH0 CATCH OC-POISON-ERROR S" retained queue cannot silently replay after front fault" CHECK
 CK OB-SEQUENCE@ 0 S" backend untouched after GPIO failure" CHECK
 CI-LAST-SLOT OCS>STATE + @ OC-COMMITTED S" popped-but-unapplied committed record retained" CHECK ;
: CI-ADDRESS0 ( -- ) 1 0 CB OTB-ADDRESS! ;
: CI-ATTACH ( -- ) CC OC-ATTACH ;
: CI-GPIO-COUNT ( value now opn -- ) 2DROP DROP 1 CFIRE +! ;
: TEST-CI-CAPACITY ( -- )
 CI-FRESH 16 0 DO I 0 CB OTB-ADDRESS! LOOP C-SAVE
 ['] CI-ADDRESS0 CATCH E-FULL-ERROR S" real front reserve honors ring capacity" CHECK C-SAME
 CB OTB-POISONED? FALSE S" ordinary actual ring rejection not front poison" CHECK
 CC OC-POISONED? FALSE S" ordinary actual ring rejection not control poison" CHECK
 CI-REACH0 CC OC-USED 0 S" pending ring can drain normally after rejection" CHECK
 CI-FRESH E-CAPACITY 0 DO 1000 E-SAMPLE 99 ['] C-NO-DISPATCH 0 SCHED-EVENT DROP LOOP C-SAVE
 ['] CI-ADDRESS0 CATCH E-FULL-ERROR S" real front reserve honors global E capacity" CHECK C-SAME ;
: TEST-CI-IDENTITY ( -- )
 CI-FRESH 1 0 CB OTB-ADDRESS! 1 CB OTB>GENERATION + !
 ['] CI-REACH0 CATCH OC-STATE-ERROR S" changed front generation fails real callback" CHECK
 CI-LAST-SLOT OCS>POPPED + @ 1 S" genuine pop proof survives source mismatch" CHECK CK OB-SEQUENCE@ 0 S" old-source raw never applied" CHECK
 CI-FRESH 1 0 CB OTB-ADDRESS! 0 1 CK OB-INIT
 ['] CI-REACH0 CATCH OC-STATE-ERROR S" changed backend identity rejected" CHECK
 CK OB-SEQUENCE@ 0 S" changed backend not replayed" CHECK
 C-FRESH 1 0 CB OTB-ADDRESS! ['] CI-ATTACH CATCH OC-STATE-ERROR S" attach revalidates cold front instead of losing prior raw" CHECK
 CB OTB-JOURNAL-OWNER@ 0 S" failed attach leaves hook owner absent" CHECK ;
: TEST-CI-GPIO-ONCE ( -- )
 C-FRESH ['] CI-GPIO-COUNT 0 CB OTB-OUTPUTS! CC OC-ATTACH
 64 7 0 CI-WRITE 14 0 CB OTB-ADDRESS! 165 0 CB OTB-DATA!
 CFIRE @ 1 S" front GPIO observer invoked once" CHECK
 CI-REACH0 CFIRE @ 1 S" backend replay does not reinvoke GPIO" CHECK
 14 CK OB-OPN@ OPN-SSG-REG@ 165 S" backend raw GPIO latch still retained" CHECK
 CC OC-USED 0 S" GPIO record delivered and released" CHECK ;
: CI-INLINE-OUT ( value port -- ) 2DROP 0 CI-LAST-SLOT OC-FIRE ;
: CI-CPU-RUN ( -- ) 100 MAIN-CPU CPU-RUN ;
: TEST-CI-CPU-INLINE ( -- )
 CI-FRESH 1 0 CB OTB-ADDRESS!
 $D3 MAIN-RAM C! 0 MAIN-RAM 1+ C!
 MAIN-CPU CPU-SELECT ['] CI-INLINE-OUT PORT-OUT-XT ! CPU-FLUSH
 ['] CI-CPU-RUN CATCH OC-PAYLOAD-ERROR S" real CPUinline cannot impersonate scheduler FIRE" CHECK
 CPU-RUNNING @ FALSE S" CPU error guard restored" CHECK
 CI-LAST-SLOT OCS>POPPED + @ 0 S" CPUinline never marks known popped" CHECK
 E-COUNT @ 1 S" CPUinline failure leaves actual queued record" CHECK ;
TEST-C-COLD TEST-C-RESERVE TEST-C-ABORT TEST-C-CAPACITY TEST-C-CANCEL-PROOF TEST-C-PUBLISH-PROOF
TEST-C-INIT-BOUNDARY TEST-C-ORDER-AND-REENTRY TEST-C-COLD-REJECT TEST-C-SOURCE-INPUTS TEST-C-CANCEL-OTHERS TEST-C-RAW-COLD TEST-CI-ATTACH TEST-CI-FAULTS TEST-CI-INLINE-REJECT TEST-CI-GPIO TEST-CI-CAPACITY TEST-CI-IDENTITY TEST-CI-GPIO-ONCE TEST-CI-CPU-INLINE TEST-END BYE
