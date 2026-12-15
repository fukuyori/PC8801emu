\ Scheduler-owned artificial READY only; no F8/media/seek/ROM.
INCLUDE ./../../src/fdc-sub.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-SUB-MEMORY ALSO PC88-TIME
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SENSE ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-FDC-SUB ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT CREATE IRQ /FDC-IRQ ALLOT CREATE SENSE /FDC-SENSE ALLOT
CREATE SAVED-IRQ /FDC-IRQ ALLOT CREATE SAVED-CORE /FDC ALLOT CREATE SAVED-SENSE /FDC-SENSE ALLOT
CREATE SAVED-QUEUE E-CAPACITY /EVENT * ALLOT
VARIABLE OWN-ID VARIABLE OTHER-ID VARIABLE ACTION VARIABLE SAVED-CELL VARIABLE SAVED-COUNT
VARIABLE SAVED-ACTIVE VARIABLE SAVED-ERROR
VARIABLE SAVED-AT VARIABLE SAVED-GUARD VARIABLE SAVED-SERIAL
: MAIN-ACK ( -- byte ) $CF ;
: FRESH ( -- )
 SUB-FDC-POLL-ACTIVE? SUB-FDC-POLL-ID@ OR IF SUB-FDC-POLL-STOP THEN
 SUB-FDC-BOUND @ IF SUB-FDC-DETACH THEN
 E-RESET MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE IO-RESET
 MAIN-CPU CPU-SELECT ['] MAIN-ACK INT-ACK-XT ! CPU-FLUSH
 SUB-CPU CPU-SELECT ['] SUB-FIXED-ACK INT-ACK-XT ! CPU-FLUSH
 CORE FDC-INIT CORE IRQ FDC-IRQ-INIT IRQ SENSE FDC-SENSE-INIT SENSE FDC-SENSE-BIND SENSE SUB-FDC-ATTACH
 SCHED-INIT ;
: ARM ( -- ) TRUE 0 SUB-FDC-RESET! FALSE 0 SUB-FDC-RESET! 1 0 SUB-FDC-READY! ;
: CHECK-EVENT { record -- }
 record E-SERIAL + @ SUB-FDC-POLL-ID@ S" event ID owned" CHECK
 record E-TIME + @ SUB-FDC-POLL-TIME@ S" event deadline owned" CHECK
 record E-CLASS + @ E-DEVICE-DUE S" class0 due" CHECK record E-DEVICE + @ 5 S" FDC device5" CHECK
 record E-XT + @ ['] SUB-FDC-POLL-FIRE S" exact callback xt" CHECK record E-PAYLOAD + @ SENSE S" exact borrowed payload" CHECK ;
: TEST-START-STOP ( -- )
 FRESH ARM SUB-FDC-POLL-START
 E-COUNT @ 1 S" exactly one poll queued" CHECK SUB-FDC-POLL-ACTIVE? TRUE S" poll active" CHECK
 SUB-FDC-POLL-TIME@ 100000 S" reset release first100us" CHECK 0 E-ENTRY CHECK-EVENT
 SUB-FDC-POLL-STOP E-COUNT @ 0 S" own event cancelled" CHECK SUB-FDC-POLL-ID@ 0 S" owned ID cleared" CHECK
 SUB-FDC-POLL-TIME@ -1 S" deadline cleared" CHECK SUB-FDC-POLL-ACTIVE? FALSE S" stopped" CHECK
 IRQ FDC-IRQ-NEXT@ 100000 S" stop retains chip phase" CHECK SUB-FDC-POLL-STOP E-COUNT @ 0 S" repeated stop does not change queue" CHECK
 FRESH SUB-FDC-POLL-START E-COUNT @ 0 S" disarmed core queues no phantom event" CHECK SUB-FDC-POLL-ACTIVE? TRUE S" active but disarmed clock allowed" CHECK SUB-FDC-POLL-STOP ;
: OTHER-EVENT ( time payload -- ) 2DROP ;
: TEST-OTHER-EVENT ( -- )
 FRESH ARM 2000000 E-SAMPLE 9 ['] OTHER-EVENT 123 SCHED-EVENT OTHER-ID !
 SUB-FDC-POLL-START SUB-FDC-POLL-ID@ OWN-ID ! E-COUNT @ 2 S" other device coexists" CHECK
 SUB-FDC-POLL-STOP E-COUNT @ 1 S" stop cancels only own ID" CHECK
 0 E-ENTRY E-SERIAL + @ OTHER-ID @ S" unrelated serial retained" CHECK
 0 E-ENTRY E-PAYLOAD + @ 123 S" unrelated payload retained" CHECK
 OTHER-ID @ E-CANCEL TRUE S" unrelated event still cancellable by owner" CHECK ;
: SNAP ( -- )
 IRQ SAVED-IRQ /FDC-IRQ MOVE CORE SAVED-CORE /FDC MOVE SENSE SAVED-SENSE /FDC-SENSE MOVE
 E-QUEUE SAVED-QUEUE E-CAPACITY /EVENT * MOVE E-COUNT @ SAVED-COUNT ! SUB-FDC-POLL-ID@ OWN-ID !
 SUB-FDC-POLL-ACTIVE? SAVED-ACTIVE ! SUB-FDC-POLL-ERROR@ SAVED-ERROR !
 SUB-FDC-POLL-TIME@ SAVED-AT ! SF-GUARD @ SAVED-GUARD ! E-LAST-SERIAL @ SAVED-SERIAL ! ;
: SAME ( -- )
 IRQ /FDC-IRQ SAVED-IRQ /FDC-IRQ COMPARE 0 S" rejection preserves IRQ clock and reasons" CHECK
 CORE /FDC SAVED-CORE /FDC COMPARE 0 S" rejection preserves core" CHECK
 SENSE /FDC-SENSE SAVED-SENSE /FDC-SENSE COMPARE 0 S" rejection preserves Sense" CHECK
 E-QUEUE E-CAPACITY /EVENT * SAVED-QUEUE E-CAPACITY /EVENT * COMPARE 0 S" rejection preserves all queue bytes" CHECK
 E-COUNT @ SAVED-COUNT @ S" queue count unchanged" CHECK SUB-FDC-POLL-ID@ OWN-ID @ S" saved ID unchanged" CHECK
 SUB-FDC-POLL-ACTIVE? SAVED-ACTIVE @ S" active ownership unchanged" CHECK
 SUB-FDC-POLL-ERROR@ SAVED-ERROR @ S" error diagnostic unchanged" CHECK
 SUB-FDC-POLL-TIME@ SAVED-AT @ S" owned deadline unchanged" CHECK
 SF-GUARD @ SAVED-GUARD @ S" adapter guard unchanged" CHECK E-LAST-SERIAL @ SAVED-SERIAL @ S" event serial unchanged" CHECK ;
: MUTATE ( -- ) ACTION @ CASE
 0 OF $FA SUB-FDC-STATUS-IN DROP ENDOF
 1 OF $FB SUB-FDC-DATA-IN DROP ENDOF
 2 OF 8 $FB SUB-FDC-DATA-OUT ENDOF
 3 OF TRUE 0 SUB-FDC-RESET! ENDOF
 4 OF 2 0 SUB-FDC-READY! ENDOF
 5 OF SENSE SUB-FDC-ATTACH ENDOF
 6 OF SUB-FDC-DETACH ENDOF
 7 OF SUB-FDC-POLL-START ENDOF
 ENDCASE ;
: TEST-LIFETIME-EXCLUSION ( -- )
 FRESH ARM SUB-FDC-POLL-START SNAP
 8 5 DO I ACTION ! ['] MUTATE CATCH SUB-FDC-LIFETIME-ERROR S" activepoll lifetime changes cleanreject" CHECK SAME LOOP
 SUB-FDC-POLL-STOP ;
: TEST-PROOF { | record slot -- }
 FRESH ARM SUB-FDC-POLL-START 0 E-ENTRY TO record
 6 0 DO record I CELLS + TO slot slot @ SAVED-CELL !
  slot @ 1+ slot ! SNAP
  ['] SUB-FDC-POLL-STOP CATCH SUB-FDC-LIFETIME-ERROR S" every record identity field is checked before cancel" CHECK SAME
  SAVED-CELL @ slot !
 LOOP
 IRQ FIRQ>NEXT + @ SAVED-CELL ! 123456 IRQ FIRQ>NEXT + ! SNAP
 ['] SUB-FDC-POLL-STOP CATCH SUB-FDC-LIFETIME-ERROR S" current core deadline must match immutable event" CHECK SAME
 SAVED-CELL @ IRQ FIRQ>NEXT + ! SUB-FDC-POLL-STOP ;
: BYTE! ( value addr -- ) SUB-RAM + C! ;
: HALT-PROGRAM ( -- ) $FB 0 BYTE! $76 1 BYTE! $3E 2 BYTE! $5A 3 BYTE! $76 4 BYTE! ;
: TEST-HALT-IRQ ( -- )
 FRESH ARM HALT-PROGRAM SUB-IO-ATTACH SUB-FDC-POLL-START SUB-FDC-POLL-ID@ OWN-ID !
 99999 SCHED-RUN IRQ FDC-IRQ-PENDING@ 0 S" no READY IRQ before poll" CHECK
 SUB-CPU CPU-SELECT HALTED @ 1 S" SUB remains halted waiting IRQ" CHECK R.A @ $FF S" following LD not executed before IRQ" CHECK
 150000 SCHED-RUN SUB-CPU CPU-SELECT R.A @ $5A S" asynchronous READY IRQ releases HALT without a port read" CHECK
 R.SP @ 65535 S" fixed IM0 NOP does not push stack" CHECK INT-ACK-XT @ ['] SUB-FIXED-ACK S" ACK owner retained" CHECK
 IRQ FDC-IRQ-PENDING@ 1 S" READY reason retained until SIS" CHECK IRQ FDC-IRQ-LEVEL@ 1 S" ACK does not clear FDC IRQ" CHECK
 SUB-FDC-POLL-TIME@ 1124000 S" next poll phase exact" CHECK E-COUNT @ 1 S" callback rearmed exactly one event" CHECK 0 E-ENTRY CHECK-EVENT
 SUB-FDC-POLL-ID@ OWN-ID @ <> TRUE S" popped reservation replaced by fresh serial" CHECK
 SCHED-LAST-AT @ 100000 S" scheduler occurrence first100us" CHECK SCHED-LAST-DEVICE @ 5 S" scheduler device5" CHECK
 SF-GUARD @ 0 S" adapter guard cleaned after callback" CHECK SUB-FDC-POLL-ERROR@ 0 S" no poll diagnostic error" CHECK
 CPU-FLUSH MAIN-CPU CTX-ACK + @ ['] MAIN-ACK S" MAIN ACK untouched" CHECK
 MAIN-CPU CTX-INTERRUPTS + 2 CELLS + @ NEVER S" MAIN interrupt range untouched" CHECK
 SUB-FDC-POLL-STOP IRQ FDC-IRQ-LEVEL@ 1 S" stopping poll retains line and service" CHECK ;
: WRONG-FIRE ( -- ) SUB-FDC-POLL-TIME@ SENSE SUB-FDC-POLL-FIRE ;
: WRONG-CALLBACK ( time payload -- )
 2DROP SNAP SUB-FDC-POLL-ACTIVE? SAVED-ACTIVE ! SUB-FDC-POLL-ERROR@ SAVED-ERROR !
 ['] WRONG-FIRE CATCH SUB-FDC-LIFETIME-ERROR S" different popped event cannot impersonate poll" CHECK SAME
 SUB-FDC-POLL-ACTIVE? SAVED-ACTIVE @ S" stale call preserves active ownership" CHECK
 SUB-FDC-POLL-ERROR@ SAVED-ERROR @ S" stale call does not replace current error state" CHECK ;
: TEST-STALE-CALLBACK ( -- )
 FRESH ARM HALT-PROGRAM SUB-FDC-POLL-START
 50000 E-DEVICE-DUE 9 ['] WRONG-CALLBACK 0 SCHED-EVENT DROP
 150000 SCHED-RUN IRQ FDC-IRQ-PENDING@ 1 S" genuine poll still executes after rejected callback" CHECK
 SUB-FDC-POLL-TIME@ 1124000 S" genuine next deadline preserved" CHECK SUB-FDC-POLL-STOP ;
: RUN-POLL ( -- ) 150000 SCHED-RUN ;
: STEP-TO-POLL ( -- ) BEGIN SCHED-NOW @ 150000 < WHILE SCHED-STEP REPEAT ;
: TEST-OWNED-FAILURE ( -- )
 FRESH ARM HALT-PROGRAM SUB-FDC-POLL-START E-LAST-SERIAL @ SAVED-SERIAL !
 TIME-MAX E-LAST-SERIAL !
 ['] RUN-POLL CATCH E-SERIAL-ERROR S" synthetic serial exhaustion after committed poll" CHECK
 SCHED-STOPPED @ TRUE S" owned callback error stops scheduler diagnostically" CHECK
 SUB-FDC-POLL-ACTIVE? FALSE S" failed callback leaves poll inactive" CHECK SUB-FDC-POLL-ID@ 0 S" popped event not replayed" CHECK
 SUB-FDC-POLL-ERROR@ E-SERIAL-ERROR S" original poll error retained" CHECK
 IRQ FDC-IRQ-PENDING@ 1 S" committed READY reason not rolled back" CHECK IRQ FDC-IRQ-NEXT@ 1124000 S" committed chip cursor retained" CHECK
 SF-GUARD @ 0 S" failed owned callback cleans adapter guard" CHECK
 SAVED-SERIAL @ E-LAST-SERIAL ! SUB-FDC-POLL-STOP ;
: TEST-POPPED-PROOF-FAILURE { | record owned deadline -- }
 4 0 DO
  FRESH ARM HALT-PROGRAM SUB-FDC-POLL-START
  SUB-FDC-POLL-ID@ TO owned SUB-FDC-POLL-TIME@ TO deadline 0 E-ENTRY TO record
  I CASE
   0 OF 0 record E-PAYLOAD + ! ENDOF
   1 OF deadline 1+ record E-TIME + ! ENDOF
   2 OF E-CPU-NOTIFY record E-CLASS + ! ENDOF
   3 OF 6 record E-DEVICE + ! ENDOF
  ENDCASE
  ['] STEP-TO-POLL CATCH SUB-FDC-LIFETIME-ERROR S" real popped own event with broken proof diagnosed" CHECK
  E-COUNT @ 0 S" corrupt own event already popped" CHECK
  SCHED-LAST-ID @ owned S" actual popped serial matches stored own token" CHECK
  SUB-FDC-POLL-ID@ owned S" failed proof retains lost reservation ID for diagnosis" CHECK
  SUB-FDC-POLL-TIME@ deadline S" failed proof retains immutable deadline" CHECK
  SUB-FDC-POLL-ACTIVE? FALSE S" failed own POP becomes inactive" CHECK
  SUB-FDC-POLL-ERROR@ SUB-FDC-LIFETIME-ERROR S" failed own POP records original proof error" CHECK
  SCHED-STOPPED @ TRUE S" failed own POP stops global scheduler" CHECK
  IRQ FDC-IRQ-NOW@ 0 S" proof rejected before clock state advances" CHECK
  SF-GUARD @ 0 S" proof failure leaves adapter guard untouched" CHECK
  ['] SUB-FDC-POLL-STOP CATCH SUB-FDC-LIFETIME-ERROR S" lost ID not reported as successfully cancelled" CHECK
  ['] SUB-FDC-POLL-START CATCH SUB-FDC-LIFETIME-ERROR S" retained lost ID prevents rearm" CHECK
  SUB-FDC-POLL-RECOVER deadline S" formal recovery returns lost deadline" CHECK
  owned S" formal recovery returns lost serial" CHECK SUB-FDC-LIFETIME-ERROR S" formal recovery preserves proof error" CHECK
  SUB-FDC-POLL-ID@ 0 S" formal recovery releases absent callback token" CHECK
 LOOP ;
TEST-START-STOP TEST-OTHER-EVENT TEST-LIFETIME-EXCLUSION TEST-PROOF TEST-HALT-IRQ TEST-STALE-CALLBACK TEST-OWNED-FAILURE TEST-POPPED-PROOF-FAILURE
SUB-FDC-POLL-STOP SUB-FDC-DETACH
TEST-END
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
