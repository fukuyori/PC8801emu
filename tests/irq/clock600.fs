INCLUDE ./../../src/clock600.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-IRQ ALSO PC88-IRQ-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-CLOCK600 ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE TIMER /CLOCK600 ALLOT TIMER CLOCK600-INIT
CREATE TIMER-SNAPSHOT /CLOCK600 ALLOT VARIABLE OLD-ID
VARIABLE SAVED-SERIAL VARIABLE LATER-CALLS
: PREPARE ( -- )
 TIMER CLOCK600-STOP E-RESET
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH MAIN-IRQ-INIT SCHED-INIT TIMER CLOCK600-INIT ;
: INJECT-CPU-TIME { ns -- }
 MAIN-CPU CPU-SELECT ns MAIN-HZ NS>T-CEIL CYCLES ! CPU-FLUSH
 SUB-CPU CPU-SELECT ns SUB-HZ NS>T-CEIL CYCLES ! CPU-FLUSH ;
: TEST-ABSOLUTE ( -- )
 1 0 CLOCK600-TIME 1666666 S" first absolute deadline" CHECK
 2 0 CLOCK600-TIME 3333333 S" second retains fractional phase" CHECK
 600 0 CLOCK600-TIME 1000000000 S" six hundred edges exactly one second" CHECK
 2160000 0 CLOCK600-TIME 3600000000000 S" one hour has no accumulated rounding" CHECK
 600000000000 0 CLOCK600-TIME 1000000000000000000 S" large index uses double product" CHECK ;
: TEST-CATCHUP ( -- )
 PREPARE 0 TIMER CLOCK600-START E-COUNT @ 1 S" only one future edge queued" CHECK
 TIMER C6>NEXT + @ 1666666 S" initial next edge" CHECK
 1000000000 INJECT-CPU-TIME 1000000000 SCHED-RUN
 TIMER C6>COUNT + @ 600 S" deterministic six hundred deferred edges" CHECK
 TIMER C6>INDEX + @ 601 S" next absolute index" CHECK
 TIMER C6>LAST-AT + @ 1000000000 S" last occurrence exact one second" CHECK
 TIMER C6>LAST-APPLIED + @ 1000000000 S" catchup application time explicitly late" CHECK
 TIMER C6>NEXT + @ 1001666666 S" next occurrence preserves origin" CHECK
 E-COUNT @ 1 S" recurring source remains bounded to one event" CHECK
 MAIN-IRQ IRQ>PENDING + @ 4 S" masked edges coalesce to one clock pending bit" CHECK
 TIMER CLOCK600-STOP
 1 $E6 MAIN-PORT-OUT MAIN-IRQ IRQ-LINE? TRUE S" unmask sees previously emitted edge even after source stop" CHECK ;
: TEST-STOP ( -- )
 PREPARE 0 TIMER CLOCK600-START TIMER C6>EVENT + @ OLD-ID !
 2000000 SCHED-RUN TIMER C6>COUNT + @ 1 S" real CPU run reaches first edge" CHECK
 TIMER CLOCK600-STOP E-COUNT @ 0 S" stop removes next edge" CHECK
 4000000 SCHED-RUN TIMER C6>COUNT + @ 1 S" stopped source emits no more edges" CHECK
 SCHED-NOW @ TIMER CLOCK600-START
 OLD-ID @ E-CANCEL FALSE S" stale identifier cannot cancel restarted source" CHECK
 E-COUNT @ 1 S" restart has one new event" CHECK
 TIMER C6>NEXT + @ SCHED-RUN TIMER C6>COUNT + @ 1 S" restart resets count and uses new origin" CHECK
 TIMER CLOCK600-STOP TIMER CLOCK600-STOP E-COUNT @ 0 S" repeated stop safe" CHECK ;
CREATE TIMER-ISR $3A C, 0 C, $40 C, $3C C, $32 C, 0 C, $40 C, $FB C, $ED C, $4D C,
ALIGN
: TEST-IM2 ( -- )
 PREPARE MAIN-CPU CPU-SELECT
 $8000 R.PC ! $E000 R.SP ! $90 R.I ! 2 R.IM !
 $FB MAIN-RAM $8000 + C! $76 MAIN-RAM $8001 + C!
 $18 MAIN-RAM $8002 + C! $FD MAIN-RAM $8003 + C!
 0 MAIN-RAM $9004 + C! $A0 MAIN-RAM $9005 + C!
 TIMER-ISR MAIN-RAM $A000 + 10 MOVE CPU-FLUSH
 3 $E4 MAIN-PORT-OUT 1 $E6 MAIN-PORT-OUT
 0 TIMER CLOCK600-START 10100000 SCHED-RUN
 TIMER C6>COUNT + @ 6 S" independent source emits six edges by 10.1ms" CHECK
 MAIN-RAM $4000 + C@ 6 S" actual IM2 ISR accepts six 600Hz edges" CHECK
 MAIN-CPU CPU-SELECT HALTED @ 1 S" real CPU returns to HALT between edges" CHECK
 R.SP @ $E000 S" all ISR returns restore stack" CHECK
 TIMER CLOCK600-STOP ;
: STOP-AT-EDGE ( at clock -- ) NIP CLOCK600-STOP ;
: TEST-SAME-TIME-STOP ( -- )
 PREPARE 0 TIMER CLOCK600-START
 TIMER C6>NEXT + @ E-DEVICE-DUE 1 ['] STOP-AT-EDGE TIMER SCHED-EVENT DROP
 2000000 SCHED-RUN
 TIMER C6>COUNT + @ 0 S" earlier device at same timestamp cancels clock edge" CHECK
 E-COUNT @ 0 S" cancellation leaves no recurring callback" CHECK ;
: RESET-BOARD ( -- )
 TIMER CLOCK600-STOP
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH MAIN-IRQ-INIT TIMER CLOCK600-INIT ;
: TEST-RESET ( -- )
 PREPARE 0 TIMER CLOCK600-START TIMER C6>EVENT + @ OLD-ID !
 ['] RESET-BOARD SCHED-RESET
 E-COUNT @ 0 S" machine reset discards old future callbacks" CHECK
 TIMER C6>ACTIVE + @ 0 S" machine initializer stops old source" CHECK
 TIMER C6>COUNT + @ 0 S" machine initializer clears source count" CHECK
 0 TIMER CLOCK600-START OLD-ID @ E-CANCEL FALSE S" old epoch ID cannot cancel new periodic source" CHECK
 TIMER CLOCK600-STOP ;
: NO-EVENT ( at payload -- ) 2DROP ;
: LATER-EVENT ( at payload -- ) 2DROP 1 LATER-CALLS +! ;
: RUN-UNTIL-FAIL ( -- ) 2000000 SCHED-RUN ;
: TEST-RESCHEDULE-FAIL ( -- )
 PREPARE 0 TIMER CLOCK600-START 0 LATER-CALLS !
 TIMER C6>NEXT + @ 1+ E-DEVICE-DUE 3 ['] LATER-EVENT 0 SCHED-EVENT DROP
 E-LAST-SERIAL @ SAVED-SERIAL ! TIME-MAX E-LAST-SERIAL !
 ['] RUN-UNTIL-FAIL CATCH E-SERIAL-ERROR S" recurring callback propagates next registration failure" CHECK
 TIMER C6>ACTIVE + @ FALSE S" failed reschedule leaves source inactive" CHECK
 TIMER C6>EVENT + @ 0 S" failed reschedule leaves no event ID" CHECK
 TIMER C6>NEXT + @ -1 S" failed reschedule leaves no next deadline" CHECK
 TIMER C6>COUNT + @ 1 S" emitted edge count retained after registration failure" CHECK
 TIMER C6>LAST-AT + @ 1666666 S" emitted occurrence retained on failure" CHECK
 TIMER C6>LAST-APPLIED + @ 1666666 >= TRUE S" actual failed application boundary retained" CHECK
 MAIN-IRQ IRQ>PENDING + @ 4 S" emitted IRQ is not rolled back on reschedule failure" CHECK
 LATER-CALLS @ 0 S" later callback does not execute after error" CHECK
 E-COUNT @ 1 S" later callback remains pending after error" CHECK
 SCHED-RUNNING @ 0 S" recurrence failure clears scheduler execution guard" CHECK
 \ No ID was issued while the limit was injected, so restoring this fixture is safe.
 SAVED-SERIAL @ E-LAST-SERIAL ! TIMER CLOCK600-STOP E-RESET ;
: START-FAIL ( -- ) 0 TIMER CLOCK600-START ;
: INIT-ACTIVE ( -- ) TIMER CLOCK600-INIT ;
: BAD-ORIGIN ( -- ) 1 TIME-MAX CLOCK600-TIME DROP ;
: NEGATIVE-INDEX ( -- ) -1 0 CLOCK600-TIME DROP ;
: PAST-START ( -- ) 0 TIMER CLOCK600-START ;
: TEST-FAILURES ( -- )
 PREPARE TIMER TIMER-SNAPSHOT /CLOCK600 MOVE
 E-CAPACITY 0 DO 1 E-DEVICE-DUE 100 ['] NO-EVENT 0 E-ADD DROP LOOP
 ['] START-FAIL CATCH E-FULL-ERROR S" full queue rejects start" CHECK
 TIMER /CLOCK600 TIMER-SNAPSHOT /CLOCK600 COMPARE 0 S" failed start preserves full clock context" CHECK
 E-COUNT @ E-CAPACITY S" failed start preserves event queue" CHECK
 PREPARE 0 TIMER CLOCK600-START
 ['] INIT-ACTIVE CATCH CLOCK600-STATE-ERROR S" init cannot abandon live future callback" CHECK
 E-COUNT @ 1 S" rejected init keeps source queued" CHECK
 TIMER CLOCK600-STOP
 ['] BAD-ORIGIN CATCH TIME-RANGE-ERROR S" deadline addition overflow" CHECK
 ['] NEGATIVE-INDEX CATCH CLOCK600-ARGUMENT-ERROR S" invalid event index" CHECK
 1000 SCHED-RUN ['] PAST-START CATCH CLOCK600-ARGUMENT-ERROR S" past origin rejected" CHECK
 TIMER CLOCK600-INIT TIMER C6>COUNT + @ 0 S" explicit stopped init resets source state" CHECK ;
TEST-ABSOLUTE TEST-CATCHUP TEST-STOP TEST-IM2 TEST-SAME-TIME-STOP TEST-RESET TEST-FAILURES TEST-RESCHEDULE-FAIL
TIMER CLOCK600-STOP E-RESET TEST-END BYE
