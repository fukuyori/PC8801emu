INCLUDE ./../../src/headless-run.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-SCHED ALSO PC88-HOST ALSO PC88-HEADLESS-RUN ALSO PC88-TEST DEFINITIONS DECIMAL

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
: BAD-INITIALIZER ( -- ) 0 0 HEADLESS-RUN DROP ;
: BAD-DEADLINE ( -- ) ['] INIT-HALTED -1 HEADLESS-RUN DROP ;
: TEST-ARGUMENTS ( -- )
 ['] BAD-INITIALIZER CATCH HEADLESS-RUN-ARGUMENT-ERROR S" null initializer rejected" CHECK
 ['] BAD-DEADLINE CATCH TIME-RANGE-ERROR S" negative deadline rejected" CHECK ;

TEST-DEADLINE TEST-FAILURE TEST-QUANTUM TEST-ARGUMENTS TEST-END BYE
