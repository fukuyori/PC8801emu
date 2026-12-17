INCLUDE ./../../src/headless-run.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-HOST ALSO PC88-HEADLESS-RUN ALSO PC88-TEST DEFINITIONS DECIMAL

: INIT-HALTED ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 $76 MAIN-RAM C! $76 SUB-RAM C!
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT ;
: THROW-IN ( port -- byte ) DROP -4567 THROW ;
: INIT-FAIL-IN ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 $DB MAIN-RAM C! $55 MAIN-RAM 1+ C!
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 MAIN-CPU CPU-SELECT ['] THROW-IN PORT-IN-XT ! CPU-FLUSH ;
: TEST-DEADLINE ( -- )
 ['] INIT-HALTED 1000000 HEADLESS-RUN 0 S" bounded headless run succeeds" CHECK
 HOST-CLOCK 0 S" emulation deadline does not require a host device clock" CHECK
 HEADLESS-RESULT-ERROR @ 0 S" success result has no error" CHECK
 HEADLESS-RESULT-CPU @ HEADLESS-CPU-UNKNOWN S" success has no failing CPU" CHECK
 HEADLESS-RESULT-NS @ 1000000 >= TRUE S" both CPUs reach requested deadline" CHECK
 MAIN-CPU CTX-BUS + @ 3996 >= TRUE S" main HALT advances through deadline" CHECK
 SUB-CPU CTX-BUS + @ 4000 >= TRUE S" sub HALT advances through deadline" CHECK
 SCHED-RUNNING @ 0 S" headless run releases scheduler guard" CHECK
 CPU-RUNNING @ 0 S" headless run releases CPU guard" CHECK ;
: TEST-FAILURE ( -- )
 ['] INIT-FAIL-IN 1000000 HEADLESS-RUN -4567 S" original CPU exception is returned" CHECK
 HEADLESS-RESULT-ERROR @ -4567 S" error snapshot retains original exception" CHECK
 HEADLESS-RESULT-CPU @ 0 S" error snapshot identifies MAIN CPU" CHECK
 HEADLESS-RESULT-PC @ 2 S" error snapshot records failing PC" CHECK
 HEADLESS-RESULT-CYCLES @ 7 S" error snapshot records failing cycle" CHECK
 HEADLESS-RESULT-NS @ 7 MAIN-HZ T>NS S" error snapshot records CPU virtual timestamp" CHECK
 SCHED-RUNNING @ 0 S" error path releases scheduler guard" CHECK
 CPU-RUNNING @ 0 S" error path releases CPU guard" CHECK
 SCHED-REFRESH SCHED-MAIN-NS @ 7 MAIN-HZ T>NS S" failed instruction time remains diagnosable" CHECK ;
VARIABLE SEEN-QUANTUM
: INIT-SEE-QUANTUM ( -- ) SCHED-QUANTUM-NS @ SEEN-QUANTUM ! INIT-HALTED ;
: TEST-QUANTUM ( -- )
 123 SCHED-QUANTUM-NS !
 ['] INIT-SEE-QUANTUM 100000 HEADLESS-RUN 0 S" quantum run succeeds" CHECK
 SEEN-QUANTUM @ HEADLESS-QUANTUM-NS S" headless run uses product quantum" CHECK
 SCHED-QUANTUM-NS @ 123 S" headless run restores previous quantum" CHECK
 ['] INIT-FAIL-IN 100000 HEADLESS-RUN DROP
 SCHED-QUANTUM-NS @ 123 S" failed headless run restores previous quantum" CHECK
 0 SCHED-QUANTUM-NS ! ;
: FAIL-IN-START ( -- ) -4321 THROW ;
VARIABLE START-FIRED VARIABLE START-READY
: START-EVENT ( time payload -- ) START-FIRED ! DROP ;
: STARTER ( -- )
 SCHED-READY @ START-READY !
 500000 2 0 ['] START-EVENT 77 SCHED-EVENT DROP ;
: INIT-EVENT ( -- )
 INIT-HALTED 400000 2 0 ['] START-EVENT 11 SCHED-EVENT DROP ;
: TEST-STARTER ( -- )
 0 START-FIRED ! 0 START-READY !
 ['] INIT-HALTED ['] STARTER 1000000 HEADLESS-RUN-STARTED 0 S" started run succeeds" CHECK
 START-READY @ TRUE S" starter runs with scheduler ready" CHECK
 START-FIRED @ 77 S" event registered by starter is dispatched" CHECK
 0 START-FIRED !
 ['] INIT-EVENT 1000000 HEADLESS-RUN SCHED-STATE-ERROR S" scheduler event in initializer is rejected" CHECK
 START-FIRED @ 0 S" rejected initializer event is not dispatched" CHECK
 123 SCHED-QUANTUM-NS !
 ['] INIT-HALTED ['] FAIL-IN-START 1000000 HEADLESS-RUN-STARTED -4321 S" starter exception is returned" CHECK
 HEADLESS-RESULT-ERROR @ -4321 S" starter exception is kept in result" CHECK
 SCHED-RUNNING @ 0 S" starter failure releases scheduler guard" CHECK
 SCHED-QUANTUM-NS @ 123 S" starter failure restores previous quantum" CHECK
 0 SCHED-QUANTUM-NS ! ;
: BAD-INITIALIZER ( -- ) 0 0 HEADLESS-RUN DROP ;
: BAD-DEADLINE ( -- ) ['] INIT-HALTED -1 HEADLESS-RUN DROP ;
: TEST-ARGUMENTS ( -- )
 ['] BAD-INITIALIZER CATCH HEADLESS-RUN-ARGUMENT-ERROR S" null initializer rejected" CHECK
 ['] BAD-DEADLINE CATCH TIME-RANGE-ERROR S" negative deadline rejected" CHECK ;

TEST-DEADLINE TEST-FAILURE TEST-QUANTUM TEST-STARTER TEST-ARGUMENTS TEST-END BYE
