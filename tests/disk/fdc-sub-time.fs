\ Artificial CPU/READY timing; no F8, ROM, seek or media.
INCLUDE ./../../src/fdc-sub.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-SUB-MEMORY ALSO PC88-TIME
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SENSE ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-FDC-SUB ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT CREATE IRQ /FDC-IRQ ALLOT CREATE SENSE /FDC-SENSE ALLOT
CREATE SAVED-CORE /FDC ALLOT CREATE SAVED-IRQ /FDC-IRQ ALLOT
CREATE RESULT7 0 C, 1 C, 2 C, 3 C, 4 C, 5 C, 6 C,
VARIABLE OLD-ID VARIABLE OTHER-ID
-7733 CONSTANT BACKEND-ERROR
: FRESH ( -- )
 SUB-FDC-POLL-ACTIVE? SUB-FDC-POLL-ID@ OR IF SUB-FDC-POLL-STOP THEN
 SUB-FDC-BOUND @ IF SUB-FDC-DETACH THEN E-RESET
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE IO-RESET
 SUB-CPU CPU-SELECT ['] SUB-FIXED-ACK INT-ACK-XT ! CPU-FLUSH
 CORE FDC-INIT CORE IRQ FDC-IRQ-INIT IRQ SENSE FDC-SENSE-INIT SENSE FDC-SENSE-BIND SENSE SUB-FDC-ATTACH
 SUB-IO-ATTACH SCHED-INIT TRUE 0 SUB-FDC-RESET! FALSE 0 SUB-FDC-RESET! 1 0 SUB-FDC-READY! SUB-FDC-POLL-START ;
: OWN-RECORD ( -- record ) (SF-POLL-RECORD) ;
: SAME-TIMER ( -- )
 E-COUNT @ 1 S" exactly one timer after successful operation" CHECK
 OWN-RECORD E-SERIAL + @ SUB-FDC-POLL-ID@ S" queue serial matches owned ID" CHECK
 OWN-RECORD E-TIME + @ IRQ FDC-IRQ-NEXT@ S" deadline follows actual core NEXT" CHECK
 OWN-RECORD E-XT + @ ['] SUB-FDC-POLL-FIRE S" owned callback preserved" CHECK
 OWN-RECORD E-PAYLOAD + @ SENSE S" borrowed payload preserved" CHECK ;
: OLD-CANCELLED ( -- )
 E-COUNT @ 0 ?DO I E-ENTRY E-SERIAL + @ OLD-ID @ = IF -7777 THROW THEN LOOP
 SUB-FDC-POLL-ID@ OLD-ID @ <> TRUE S" exchanged reservation has fresh serial" CHECK ;
: TEST-ZERO-TIME ( -- )
 FRESH SUB-FDC-POLL-ID@ OLD-ID ! $FA SUB-FDC-STATUS-IN $80 S" activepoll status read" CHECK OLD-CANCELLED SAME-TIMER
 SUB-FDC-POLL-ID@ OLD-ID ! $FB SUB-FDC-DATA-IN 255 S" activepoll empty FIFO read" CHECK OLD-CANCELLED SAME-TIMER
 SUB-FDC-POLL-ID@ OLD-ID ! 8 $FB SUB-FDC-DATA-OUT OLD-CANCELLED SAME-TIMER
 $FB SUB-FDC-DATA-IN $80 S" activepoll no-pending SIS remains invalid80" CHECK SAME-TIMER
 IRQ FDC-IRQ-NOW@ 0 S" repeated same zero timestamp does not invent time" CHECK ;
: BYTE! ( byte addr -- ) SUB-RAM + C! ;
: PORT-PROGRAM { opcode port value -- }
 \ LD A,n7 + INC BC6 +95*NOP4 =393T, immediate port starts at400T.
 $3E 0 BYTE! value 1 BYTE! 3 2 BYTE! opcode 98 BYTE! port 99 BYTE! $76 100 BYTE! ;
: TEST-LAZY-STATUS ( -- )
 FRESH $DB $FA 0 PORT-PROGRAM SUB-FDC-POLL-ID@ OLD-ID ! 408 SUB-CPU CPU-RUN
 SUB-CPU CPU-SELECT R.A @ $80 S" real FA status returned while old due timer cancelled" CHECK
 IRQ FDC-IRQ-NOW@ 100000 S" port-start marker exact400T" CHECK IRQ FDC-IRQ-PENDING@ 1 S" lazy advance samples old due READY once" CHECK
 IRQ FDC-IRQ-LEVEL@ 1 S" FA does not clear service" CHECK SUB-FDC-POLL-TIME@ 1124000 S" future phase unchanged by lateness" CHECK
 OLD-CANCELLED SAME-TIMER SCHED-NOW @ 0 S" SUB ran ahead of global minimum" CHECK
 150000 SCHED-RUN SCHED-EVENTS @ 0 S" cancelled old deadline not dispatched later" CHECK
 IRQ FDC-IRQ-PENDING@ 1 S" old due sample not duplicated" CHECK SAME-TIMER ;
: TEST-LAZY-FIFO ( -- )
 FRESH $DB $FB 0 PORT-PROGRAM 408 SUB-CPU CPU-RUN SUB-CPU CPU-SELECT
 R.A @ 255 S" real empty FIFO read FF" CHECK IRQ FDC-IRQ-PENDING@ 1 S" READY reason stays pending on empty read" CHECK
 IRQ FDC-IRQ-LEVEL@ 0 S" FIFO clears service after same-time lazy READY poll" CHECK SAME-TIMER ;
: TEST-SAME-TIME ( -- )
 FRESH $D3 $FB 8 PORT-PROGRAM 408 SUB-CPU CPU-RUN
 CORE /FDC SAVED-CORE SWAP MOVE IRQ SAVED-IRQ /FDC-IRQ MOVE
 CORE FDC-RESULT-REMAINING 2 S" port-first due poll then SIS publishes real pending result" CHECK
 IRQ FDC-IRQ-PENDING@ 0 S" due READY reason consumed once" CHECK SAME-TIMER
 FRESH $76 0 BYTE! 100000 SCHED-RUN
 SCHED-EVENTS @ 1 S" timer-first case dispatched once before direct FIFO" CHECK
 (SF-CYCLES) SUB-HZ T>NS 100000 S" timer-first direct port uses same exact time" CHECK
 8 $FB SUB-FDC-DATA-OUT
 CORE /FDC SAVED-CORE /FDC COMPARE 0 S" poll-first and port-first whole FDC result state equivalent" CHECK
 IRQ /FDC-IRQ SAVED-IRQ /FDC-IRQ COMPARE 0 S" poll-first and port-first whole IRQ state equivalent" CHECK
 $FB SUB-FDC-DATA-IN $C0 S" same-time SIS status" CHECK $FB SUB-FDC-DATA-IN 0 S" same-time PCN" CHECK SAME-TIMER ;
: TEST-MAIN-AHEAD ( -- )
 FRESH $D3 $FB 8 PORT-PROGRAM 600 MAIN-CPU CPU-RUN
 SCHED-REFRESH SCHED-MAIN-NS @ 150000 > TRUE S" MAIN already ahead of poll deadline" CHECK
 120000 SCHED-RUN
 IRQ FDC-IRQ-NOW@ 100000 S" SUB port processes due poll within crossing instruction" CHECK
 CORE FDC-RESULT-REMAINING 2 S" same-time SIS handled with MAIN ahead" CHECK
 SCHED-EVENTS @ 0 S" lazy event consumed instead of duplicated scheduler delivery" CHECK SAME-TIMER ;
: TEST-RESET-READY ( -- )
 FRESH 200 SUB-CPU CPU-RUN
 SUB-FDC-POLL-ID@ OLD-ID ! 2 50000 SUB-FDC-READY! OLD-CANCELLED SAME-TIMER
 SUB-FDC-POLL-TIME@ 100000 S" READY write keeps original poll phase" CHECK
 TRUE 50000 SUB-FDC-RESET! E-COUNT @ 0 S" asserted reset cancels future timer" CHECK
 SUB-FDC-POLL-ACTIVE? TRUE S" reset leaves active disarmed clock mode" CHECK SUB-FDC-POLL-ID@ 0 S" held reset has no ID" CHECK
 3 50000 SUB-FDC-READY! E-COUNT @ 0 S" held READY input does not arm phantom timer" CHECK
 FALSE 50000 SUB-FDC-RESET! SAME-TIMER SUB-FDC-POLL-TIME@ 150000 S" release from current timestamp restarts100us" CHECK
 200000 SCHED-RUN IRQ FDC-IRQ-PENDING@ 3 S" updated artificial READY inputs sampled asynchronously" CHECK
 SUB-FDC-POLL-TIME@ 1174000 S" next1024us from release-based first poll" CHECK
 TRUE 200000 SUB-FDC-RESET! E-COUNT @ 0 S" later assert cancels replacement timer" CHECK
 SUB-FDC-POLL-STOP SUB-FDC-DETACH SUB-FDC-BOUND @ 0 S" explicit STOP then DETACH lifecycle succeeds" CHECK ;
: OTHER ( at payload -- ) 2DROP ;
: TEST-OTHER-PRESERVED ( -- )
 FRESH 2000000 E-SAMPLE 9 ['] OTHER 456 SCHED-EVENT OTHER-ID !
 $FA SUB-FDC-STATUS-IN DROP E-COUNT @ 2 S" exchange leaves other queued event" CHECK
 SUB-FDC-POLL-STOP E-COUNT @ 1 S" stop after exchange removes only own event" CHECK
 0 E-ENTRY E-SERIAL + @ OTHER-ID @ S" other serial retained" CHECK 0 E-ENTRY E-PAYLOAD + @ 456 S" other payload retained" CHECK
 OTHER-ID @ E-CANCEL DROP ;
: FAIL-BACKEND ( core -- ) DROP BACKEND-ERROR THROW ;
: DO-PARAM ( -- ) 0 $FB SUB-FDC-DATA-OUT ;
: TEST-KNOWN-FAILURE ( -- )
 FRESH ['] FAIL-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER! $A $FB SUB-FDC-DATA-OUT
 ['] DO-PARAM CATCH BACKEND-ERROR S" original backend error kept after cancel" CHECK
 E-COUNT @ 0 S" failed access is not automatically rearmed" CHECK SUB-FDC-POLL-ACTIVE? FALSE S" failed poll integration inactive" CHECK
 SUB-FDC-POLL-ERROR@ BACKEND-ERROR S" original operation error diagnostic" CHECK SCHED-STOPPED @ TRUE S" failed access stops scheduler" CHECK
 CORE FDC-PHASE@ FDC-PHASE-EXECUTION S" collected command retained after backend failure" CHECK
 SF-GUARD @ 0 S" adapter guard cleaned" CHECK CORE FDC>EXECUTING + @ 0 S" backend guard cleaned" CHECK ;
: IRQ-BACKEND { core -- }
 core FDC>EXECUTING + @ TRUE S" activepoll backend under native core guard" CHECK
 SUB-FDC-POLL-ID@ 0 S" old reservation cancelled during legal backend observer" CHECK
 TRUE 0 IRQ FDC-IRQ-SERVICE! RESULT7 7 core FDC-PUBLISH-RESULT ;
: TEST-ACTIVE-BACKEND ( -- )
 FRESH ['] IRQ-BACKEND FDC-CMD-READ-ID CORE FDC-HANDLER!
 $A $FB SUB-FDC-DATA-OUT 0 $FB SUB-FDC-DATA-OUT
 CORE FDC-RESULT-REMAINING 7 S" legal activepoll backend result fixture" CHECK
 IRQ FDC-IRQ-LEVEL@ 1 S" legal activepoll observer reflected backend service" CHECK
 SUB-FDC-POLL-ACTIVE? TRUE S" successful backend keeps poll active" CHECK SAME-TIMER ;
TEST-ZERO-TIME TEST-LAZY-STATUS TEST-LAZY-FIFO TEST-SAME-TIME TEST-MAIN-AHEAD TEST-RESET-READY TEST-OTHER-PRESERVED TEST-KNOWN-FAILURE TEST-ACTIVE-BACKEND
SUB-FDC-POLL-STOP SUB-FDC-DETACH
TEST-END
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BYE
