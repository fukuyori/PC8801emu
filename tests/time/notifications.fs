INCLUDE ./../../src/scheduler.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE LOG-VALUES 32 CELLS ALLOT
CREATE LOG-TIMES 32 CELLS ALLOT
CREATE LOG-APPLIED 32 CELLS ALLOT
VARIABLE LOG-COUNT VARIABLE MAIN-LATCH VARIABLE SUB-LATCH
: RECORD { time value -- }
 CPU-RUNNING @ 0 S" callback occurs outside CPU execution" CHECK
 value LOG-COUNT @ CELLS LOG-VALUES + !
 time LOG-COUNT @ CELLS LOG-TIMES + !
 SCHED-NOW @ LOG-COUNT @ CELLS LOG-APPLIED + ! 1 LOG-COUNT +! ;
: APPLY-MAIN ( time value -- ) DUP MAIN-LATCH ! RECORD ;
: APPLY-SUB ( time value -- ) DUP SUB-LATCH ! RECORD ;
: MAIN-OUT { value port -- } CYCLES @ MAIN-CPU ['] APPLY-SUB value SCHED-NOTIFY DROP ;
: SUB-OUT { value port -- } CYCLES @ SUB-CPU ['] APPLY-MAIN value SCHED-NOTIFY DROP ;
: WAIT-MAIN-OUT ( value port -- ) MAIN-OUT 20 CYCLES +! ;
: MAIN-IN ( port -- value ) DROP MAIN-LATCH @ ;
: SUB-IN ( port -- value ) DROP SUB-LATCH @ ;
: PREPARE ( -- )
 E-RESET MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 0 LOG-COUNT ! 0 MAIN-LATCH ! 0 SUB-LATCH ! SCHED-INIT ;
: SETUP-PORTS ( -- )
 MAIN-CPU CPU-SELECT 11 R.A ! ['] MAIN-OUT PORT-OUT-XT ! ['] MAIN-IN PORT-IN-XT ! CPU-FLUSH
 SUB-CPU CPU-SELECT 22 R.A ! ['] SUB-OUT PORT-OUT-XT ! ['] SUB-IN PORT-IN-XT ! CPU-FLUSH ;
: OUT-PROGRAM ( ram -- ) $D3 OVER C! 0 OVER 1+ C! $DB SWAP 2 + C! ;
: TEST-BIDIRECTIONAL ( -- )
 PREPARE MAIN-RAM OUT-PROGRAM SUB-RAM OUT-PROGRAM SETUP-PORTS
 SCHED-STEP
 LOG-COUNT @ 0 S" main notification waits for sub frontier" CHECK
 SUB-LATCH @ 0 S" queued output is not immediately visible" CHECK
 E-COUNT @ 1 S" main OUT queued one event" CHECK
 SCHED-STEP
 LOG-COUNT @ 2 S" both arrived notifications applied" CHECK
 MAIN-LATCH @ 22 S" sub to main output applied" CHECK
 SUB-LATCH @ 11 S" main to sub output applied" CHECK
 LOG-VALUES @ 22 S" sub earlier occurrence applied first despite later CPU execution" CHECK
 LOG-VALUES CELL+ @ 11 S" main later occurrence applied second" CHECK
 LOG-TIMES @ 1750 S" sub occurrence from callback marker" CHECK
 LOG-TIMES CELL+ @ 1752 S" main occurrence from callback marker" CHECK
 LOG-APPLIED @ 2750 S" application waits for both CPU endpoints" CHECK
 SCHED-LAST-AT @ 1752 S" last occurrence retained" CHECK
 SCHED-LAST-APPLIED @ 2750 S" last actual application retained" CHECK
 SCHED-EVENTS @ 2 S" successful event count" CHECK
 SCHED-STEP SUB-CPU CPU-SELECT R.A @ 11 S" sub subsequent IN reads delivered value" CHECK
 SCHED-STEP MAIN-CPU CPU-SELECT R.A @ 22 S" main subsequent IN reads delivered value" CHECK ;
: TEST-CLASS-AND-BOUND ( -- )
 PREPARE
 100 E-SAMPLE 0 ['] RECORD 3 SCHED-EVENT DROP
 100 E-CPU-NOTIFY 0 ['] RECORD 2 SCHED-EVENT DROP
 100 E-DEVICE-DUE 0 ['] RECORD 1 SCHED-EVENT DROP
 99 SCHED-RUN LOG-COUNT @ 0 S" CPU overshoot does not deliver beyond requested deadline" CHECK
 E-COUNT @ 3 S" overshoot retains events" CHECK
 100 SCHED-RUN LOG-COUNT @ 3 S" exact deadline dispatches without further CPU work" CHECK
 LOG-VALUES @ 1 S" device before CPU notification" CHECK
 LOG-VALUES CELL+ @ 2 S" CPU notification before sample" CHECK
 LOG-VALUES 2 CELLS + @ 3 S" sample last" CHECK
 PREPARE 0 E-DEVICE-DUE 0 ['] RECORD 9 SCHED-EVENT DROP
 0 SCHED-RUN LOG-COUNT @ 1 S" origin event dispatched at zero deadline" CHECK
 SCHED-STEPS @ 0 S" no CPU instruction needed at origin" CHECK ;
: TEST-WAIT ( -- )
 PREPARE MAIN-RAM OUT-PROGRAM SETUP-PORTS
 MAIN-CPU CPU-SELECT ['] WAIT-MAIN-OUT PORT-OUT-XT ! CPU-FLUSH
 3000 SCHED-RUN LOG-COUNT @ 1 S" waiting main notification eventually delivered" CHECK
 LOG-TIMES @ 1752 S" callback wait does not move occurrence marker" CHECK
 MAIN-CPU CTX-BUS + @ 31 S" wait retained in main completion cycles" CHECK
 LOG-APPLIED @ 2000 S" sub arrival determines delayed application" CHECK ;
: CHAIN { time payload -- }
 time payload RECORD time E-DEVICE-DUE 0 ['] RECORD payload 1+ SCHED-EVENT DROP ;
: TEST-CHAIN ( -- )
 PREPARE 0 E-DEVICE-DUE 0 ['] CHAIN 5 SCHED-EVENT DROP 0 SCHED-RUN
 LOG-COUNT @ 2 S" callback can append same-key later-serial event" CHECK
 LOG-VALUES CELL+ @ 6 S" appended callback receives its own payload" CHECK ;
: TEST-ATOMIC-LIMIT ( -- )
 PREPARE $DB MAIN-RAM C! SUB-RAM OUT-PROGRAM SETUP-PORTS
 SCHED-STEP SCHED-STEP
 MAIN-CPU CPU-SELECT R.A @ 0 S" instruction-atomic earlier-executed read cannot see later-dispatched write" CHECK
 MAIN-LATCH @ 22 S" earlier timestamped sub write eventually applied" CHECK
 LOG-TIMES @ 1750 S" sub write occurrence precedes main read marker 1752" CHECK
 LOG-APPLIED @ 2750 S" write applied only after both instruction boundaries" CHECK ;
: BACKDATED ( -- ) 0 E-DEVICE-DUE 0 ['] RECORD 0 SCHED-EVENT DROP ;
: REVERSE-CLASS ( -- ) 100 E-DEVICE-DUE 0 ['] RECORD 0 SCHED-EVENT DROP ;
: REVERSE-DEVICE ( -- ) 100 E-SAMPLE 0 ['] RECORD 0 SCHED-EVENT DROP ;
: BAD-SOURCE ( -- ) 7 123 ['] RECORD 0 SCHED-NOTIFY DROP ;
: FAIL-CALLBACK ( time payload -- ) 2DROP -4570 THROW ;
: REENTER-CALLBACK ( time payload -- ) 2DROP 1000 SCHED-RUN ;
: WRONG-SOURCE ( value port -- ) 2DROP CYCLES @ SUB-CPU ['] RECORD 0 SCHED-NOTIFY DROP ;
: RUN-1000 ( -- ) 1000 SCHED-RUN ;
: BAD-CHAIN { time payload -- } time E-DEVICE-DUE 0 ['] RECORD payload SCHED-EVENT DROP ;
: TEST-ERRORS ( -- )
 PREPARE 100 E-SAMPLE 1 ['] RECORD 8 SCHED-EVENT DROP 100 SCHED-RUN
 ['] BACKDATED CATCH SCHED-ORDER-ERROR S" past enqueue rejected" CHECK
 ['] REVERSE-CLASS CATCH SCHED-ORDER-ERROR S" same-time earlier class rejected" CHECK
 ['] REVERSE-DEVICE CATCH SCHED-ORDER-ERROR S" same-time earlier device rejected" CHECK
 E-COUNT @ 0 S" rejected enqueue leaves queue empty" CHECK
 ['] BAD-SOURCE CATCH -8802 S" unknown source CPU rejected" CHECK
 0 E-DEVICE-DUE 0 ['] RECORD 3 E-ADD DROP
 ['] RUN-1000 CATCH SCHED-ORDER-ERROR S" raw queue backdating rejected before pop" CHECK
 E-COUNT @ 1 S" rejected raw event remains available for diagnosis" CHECK
 SCHED-RUNNING @ 0 S" order failure clears guard" CHECK
 PREPARE 0 E-SAMPLE 0 ['] BAD-CHAIN 0 SCHED-EVENT DROP
 ['] RUN-1000 CATCH SCHED-ORDER-ERROR S" callback cannot append earlier class at same time" CHECK
 E-COUNT @ 0 S" failed callback enqueue did not publish invalid event" CHECK
 PREPARE
 0 E-DEVICE-DUE 0 ['] FAIL-CALLBACK 0 SCHED-EVENT { failed-id -- }
 0 E-DEVICE-DUE 1 ['] RECORD 4 SCHED-EVENT DROP
 ['] RUN-1000 CATCH -4570 S" event callback error propagated" CHECK
 E-COUNT @ 1 S" failed event consumed and later event remains" CHECK
 SCHED-EVENTS @ 0 S" failed callback not counted successful" CHECK
 SCHED-LAST-ID @ failed-id S" failed callback identity retained" CHECK
 SCHED-LAST-AT @ 0 S" failed callback occurrence retained" CHECK
 SCHED-LAST-APPLIED @ 0 S" failed callback application retained" CHECK
 SCHED-RUNNING @ 0 S" callback failure clears scheduler guard" CHECK
 SCHED-STEPS @ 0 S" no CPU executes after callback failure" CHECK
 PREPARE
 0 E-DEVICE-DUE 0 ['] REENTER-CALLBACK 0 SCHED-EVENT DROP
 0 E-DEVICE-DUE 1 ['] RECORD 4 SCHED-EVENT DROP
 ['] RUN-1000 CATCH SCHED-STATE-ERROR S" event callback cannot reenter scheduler" CHECK
 E-COUNT @ 1 S" reentry failure leaves later event pending" CHECK
 SCHED-RUNNING @ 0 S" event reentry failure clears guard" CHECK
 PREPARE MAIN-RAM OUT-PROGRAM
 MAIN-CPU CPU-SELECT ['] WRONG-SOURCE PORT-OUT-XT ! CPU-FLUSH
 ['] RUN-1000 CATCH SCHED-STATE-ERROR S" CPU callback cannot claim other valid source CPU" CHECK
 E-COUNT @ 0 S" wrong source does not enqueue notification" CHECK
 SCHED-RUNNING @ 0 S" wrong source failure clears guard" CHECK
 E-RESET ;
TEST-BIDIRECTIONAL TEST-CLASS-AND-BOUND TEST-WAIT TEST-CHAIN TEST-ATOMIC-LIMIT TEST-ERRORS TEST-END BYE
