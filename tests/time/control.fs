INCLUDE ./../../src/scheduler.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-TEST DEFINITIONS DECIMAL
VARIABLE CALLBACKS VARIABLE LAST-TIME VARIABLE LAST-VALUE
VARIABLE OLD-ID
CREATE MAIN-SNAPSHOT /CPU ALLOT
CREATE SUB-SNAPSHOT /CPU ALLOT
CREATE QUEUE-SNAPSHOT E-CAPACITY /EVENT * ALLOT
: INIT-CPUS ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT $E000 R.SP ! CPU-FLUSH
 SUB-RAM SUB-CPU CPU-INIT $E000 R.SP ! CPU-FLUSH ;
: PREPARE ( -- )
 E-RESET INIT-CPUS SCHED-INIT 0 CALLBACKS ! 0 LAST-TIME ! 0 LAST-VALUE ! ;
: RECORD { time value -- }
 time LAST-TIME ! value LAST-VALUE ! 1 CALLBACKS +! ;
: STOP-EVENT ( time payload -- ) RECORD SCHED-STOP ;
: SNAPSHOT ( -- )
 CPU-FLUSH MAIN-CPU MAIN-SNAPSHOT /CPU MOVE SUB-CPU SUB-SNAPSHOT /CPU MOVE
 E-QUEUE QUEUE-SNAPSHOT E-CAPACITY /EVENT * MOVE ;
: UNCHANGED ( -- )
 CPU-FLUSH MAIN-CPU /CPU MAIN-SNAPSHOT /CPU COMPARE 0 S" stopped MAIN context preserved" CHECK
 SUB-CPU /CPU SUB-SNAPSHOT /CPU COMPARE 0 S" stopped SUB context preserved" CHECK
 E-QUEUE E-CAPACITY /EVENT * QUEUE-SNAPSHOT E-CAPACITY /EVENT * COMPARE 0 S" stopped queue preserved" CHECK ;
: TEST-EVENT-STOP ( -- )
 PREPARE 0 E-DEVICE-DUE 0 ['] STOP-EVENT 1 SCHED-EVENT DROP
 0 E-DEVICE-DUE 1 ['] RECORD 2 SCHED-EVENT DROP
 1000 SCHED-RUN
 SCHED-STOPPED @ TRUE S" callback requested stop" CHECK
 CALLBACKS @ 1 S" stopping callback completed" CHECK
 SCHED-EVENTS @ 1 S" stopping callback counted successful" CHECK
 E-COUNT @ 1 S" later callback remains pending" CHECK
 SCHED-STEPS @ 0 S" no CPU after stopping event" CHECK
 SCHED-RUNNING @ 0 S" normal stop releases execution guard" CHECK
 SNAPSHOT SCHED-STEP 10000 SCHED-RUN UNCHANGED
 CALLBACKS @ 1 S" repeated stopped calls do not dispatch" CHECK
 SCHED-CONTINUE SCHED-STOPPED @ FALSE S" explicit continue clears stop" CHECK
 0 SCHED-RUN CALLBACKS @ 2 S" continue dispatches retained event" CHECK
 LAST-VALUE @ 2 S" retained callback payload" CHECK
 1000 SCHED-RUN SCHED-NOW @ 1000 >= TRUE S" continue resumes CPU execution" CHECK
 PREPARE 0 E-DEVICE-DUE 0 ['] STOP-EVENT 1 SCHED-EVENT DROP
 0 E-DEVICE-DUE 1 ['] RECORD 2 SCHED-EVENT DROP
 SCHED-STEP SCHED-STEPS @ 0 S" STEP pre-dispatch stop prevents CPU unit" CHECK
 E-COUNT @ 1 S" STEP stop retains later event" CHECK
 SCHED-CONTINUE SCHED-STEP SCHED-STEPS @ 1 S" STEP resumes one CPU unit after continue" CHECK ;
: STOP-INPUT ( port -- byte )
 DROP CYCLES @ MAIN-CPU ['] RECORD 9 SCHED-NOTIFY DROP
 SCHED-STOP 5 CYCLES +! $5A ;
: TEST-CPU-STOP ( -- )
 PREPARE MAIN-CPU CPU-SELECT $DB MAIN-RAM C!
 ['] STOP-INPUT PORT-IN-XT ! CPU-FLUSH
 100000 SCHED-RUN
 MAIN-CPU CTX-BUS + @ 16 S" CPU stop finishes IN including wait and port cycle" CHECK
 SUB-CPU CTX-BUS + @ 0 S" CPU stop does not run other CPU" CHECK
 MAIN-CPU CPU-SELECT R.PC @ 2 S" stopped current instruction completed" CHECK
 R.A @ $5A S" current input result retained" CHECK
 SCHED-MAIN-NS @ 16 MAIN-HZ T>NS S" stopped instruction overshoot retained" CHECK
 SCHED-STEPS @ 1 S" stopped CPU unit counted successful" CHECK
 E-COUNT @ 1 S" CPU stop leaves notification queued" CHECK
 CALLBACKS @ 0 S" no event dispatch after CPU requested stop" CHECK
 SNAPSHOT SCHED-STEP 100000 SCHED-RUN UNCHANGED
 SCHED-CONTINUE 4000 SCHED-RUN
 CALLBACKS @ 1 S" queued notification delivered after continue" CHECK
 LAST-TIME @ 1752 S" stopped notification retains occurrence marker" CHECK
 LAST-VALUE @ 9 S" stopped notification retains payload" CHECK
 PREPARE MAIN-CPU CPU-SELECT $DB MAIN-RAM C!
 ['] STOP-INPUT PORT-IN-XT ! CPU-FLUSH SCHED-STEP
 MAIN-CPU CTX-BUS + @ 16 S" STEP CPU stop finishes current unit" CHECK
 E-COUNT @ 1 S" STEP CPU stop skips post-dispatch" CHECK ;
: IRQ { time context -- }
 context CPU-SELECT CYCLES @ NEVER INT-SET CPU-FLUSH ;
: NMI { time context -- }
 context CPU-SELECT CYCLES @ NMI-SET CPU-FLUSH ;
: TEST-HALT-WAKE ( -- )
 PREPARE $76 MAIN-RAM C! $76 SUB-RAM C!
 MAIN-CPU CPU-SELECT 1 R.IM ! 1 IFF1 ! 1 IFF2 ! CPU-FLUSH
 4000 SCHED-RUN
 MAIN-CPU CPU-SELECT HALTED @ 1 S" main halted before timed IRQ" CHECK
 SUB-CPU CPU-SELECT HALTED @ 1 S" sub halted before timed NMI" CHECK
 5000 E-DEVICE-DUE 0 ['] IRQ MAIN-CPU SCHED-EVENT DROP
 5000 E-DEVICE-DUE 1 ['] NMI SUB-CPU SCHED-EVENT DROP
 7000 SCHED-RUN
 MAIN-CPU CPU-SELECT HALTED @ 0 S" timed IRQ wakes main HALT" CHECK
 R.PC @ $38 S" main IRQ destination" CHECK
 CYCLES @ 33 S" main HALT and IM1 actual cycles" CHECK
 R.SP @ $DFFE S" main IRQ pushed return" CHECK
 MAIN-RAM $DFFE + C@ 1 S" main returns past HALT opcode" CHECK
 SUB-CPU CPU-SELECT HALTED @ 0 S" timed NMI wakes sub HALT" CHECK
 R.PC @ $66 S" sub NMI destination" CHECK
 CYCLES @ 31 S" sub HALT and NMI actual cycles" CHECK
 R.SP @ $DFFE S" sub NMI pushed return" CHECK
 SUB-RAM $DFFE + C@ 1 S" sub returns past HALT opcode" CHECK
 SCHED-EVENTS @ 2 S" both timed wake events delivered" CHECK ;

: RESET-INITIALIZER ( -- )
 E-COUNT @ 0 S" reset clears old events before initializer" CHECK INIT-CPUS ;
: FAIL-INITIALIZER ( -- )
 MAIN-RAM MAIN-CPU CPU-INIT
 0 E-DEVICE-DUE 0 ['] RECORD 99 E-ADD DROP -4581 THROW ;
: NESTED-INITIALIZER ( -- ) 0 SCHED-RUN ;
: FAIL-RESET ( -- ) ['] FAIL-INITIALIZER SCHED-RESET ;
: NESTED-RESET ( -- ) ['] NESTED-INITIALIZER SCHED-RESET ;
: NULL-RESET ( -- ) 0 SCHED-RESET ;
: CONTROL-RUN ( -- ) 1000 SCHED-RUN ;
: CONTROL-CONTINUE ( -- ) SCHED-CONTINUE ;
: TEST-RESET ( -- )
 PREPARE 1000 E-DEVICE-DUE 0 ['] RECORD 4 SCHED-EVENT OLD-ID !
 MAIN-CPU CPU-SELECT 400 CYCLES ! CPU-FLUSH SCHED-STOP
 ['] RESET-INITIALIZER SCHED-RESET
 SCHED-READY @ TRUE S" successful reset ready" CHECK
 SCHED-STOPPED @ FALSE S" successful reset starts new unstopped epoch" CHECK
 SCHED-NOW @ 0 S" reset rebases CPU times" CHECK
 SCHED-STEPS @ 0 S" reset clears step count" CHECK
 E-COUNT @ 0 S" reset discards old callback" CHECK
 MAIN-CPU CTX-BUS + @ 0 S" initializer reset main CPU" CHECK
 SUB-CPU CTX-BUS + @ 0 S" initializer reset sub CPU" CHECK
 0 E-DEVICE-DUE 0 ['] RECORD 7 SCHED-EVENT OLD-ID @ > TRUE S" reset preserves monotonic event IDs" CHECK
 OLD-ID @ E-CANCEL FALSE S" pre-reset ID cannot cancel new event" CHECK
 0 SCHED-RUN CALLBACKS @ 1 S" only new callback runs after reset" CHECK
 ['] NULL-RESET CATCH SCHED-STATE-ERROR S" null initializer rejected" CHECK
 SCHED-READY @ TRUE S" invalid reset request leaves ready state" CHECK
 E-LAST-SERIAL @ { serial-before -- }
 ['] FAIL-RESET CATCH -4581 S" initializer original error propagated" CHECK
 SCHED-READY @ FALSE S" failed initializer leaves not ready" CHECK
 E-COUNT @ 0 S" failed initializer partial events cleared" CHECK
 E-LAST-SERIAL @ serial-before 1+ S" failed reset cleanup does not rewind consumed serial" CHECK
 SCHED-RUNNING @ 0 S" failed initializer releases guard" CHECK
 ['] CONTROL-RUN CATCH SCHED-STATE-ERROR S" failed reset prevents execution" CHECK
 ['] SCHED-STEP CATCH SCHED-STATE-ERROR S" failed reset prevents single step" CHECK
 ['] CONTROL-CONTINUE CATCH SCHED-STATE-ERROR S" continue cannot make failed reset ready" CHECK
 ['] NESTED-RESET CATCH SCHED-STATE-ERROR S" initializer cannot reenter scheduler" CHECK
 E-COUNT @ 0 S" reentrant initializer leaves queue empty" CHECK
 SCHED-RUNNING @ 0 S" reentrant initializer releases guard" CHECK
 ['] INIT-CPUS SCHED-RESET SCHED-READY @ TRUE S" fresh reset recovers after initializer failure" CHECK ;
: RESET-IN-EVENT ( time payload -- ) 2DROP ['] INIT-CPUS SCHED-RESET ;
: CONTINUE-IN-EVENT ( time payload -- ) 2DROP SCHED-CONTINUE ;
: TEST-CONTROL-REENTRY ( -- )
 PREPARE 0 E-DEVICE-DUE 0 ['] RESET-IN-EVENT 0 SCHED-EVENT DROP
 0 E-DEVICE-DUE 1 ['] RECORD 1 SCHED-EVENT DROP
 ['] CONTROL-RUN CATCH SCHED-STATE-ERROR S" callback cannot reset scheduler" CHECK
 E-COUNT @ 1 S" rejected callback reset does not clear pending queue" CHECK
 SCHED-RUNNING @ 0 S" reset reentry clears guard" CHECK
 PREPARE 0 E-DEVICE-DUE 0 ['] CONTINUE-IN-EVENT 0 SCHED-EVENT DROP
 ['] CONTROL-RUN CATCH SCHED-STATE-ERROR S" callback cannot continue during run" CHECK
 SCHED-RUNNING @ 0 S" continue reentry clears guard" CHECK
 PREPARE 0 E-DEVICE-DUE 0 ['] RECORD 5 SCHED-EVENT DROP SCHED-STOP
 SCHED-INIT E-COUNT @ 1 S" low-level init retains queue" CHECK
 SCHED-STOPPED @ FALSE S" low-level init clears stop for new epoch" CHECK
 0 SCHED-RUN CALLBACKS @ 1 S" retained low-level init event runs" CHECK ;

TEST-EVENT-STOP TEST-CPU-STOP TEST-HALT-WAKE TEST-RESET TEST-CONTROL-REENTRY TEST-END BYE
