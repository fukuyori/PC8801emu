INCLUDE ./../../src/scheduler.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-SCHED ALSO PC88-TEST DEFINITIONS DECIMAL
: PREPARE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT SCHED-INIT ;
: TEST-TIE ( -- )
 PREPARE SCHED-NOW @ 0 S" initial scheduler time" CHECK
 SCHED-STEP
 MAIN-CPU CTX-BUS + @ 4 S" tie executes main first" CHECK
 SUB-CPU CTX-BUS + @ 0 S" tie leaves sub pending" CHECK
 SCHED-NOW @ 0 S" committed time waits for both CPUs" CHECK
 SCHED-STEP
 SUB-CPU CTX-BUS + @ 4 S" earlier sub runs next" CHECK
 SCHED-MAIN-NS @ 1001 S" main actual time" CHECK
 SCHED-SUB-NS @ 1000 S" sub actual time" CHECK
 SCHED-NOW @ 1000 S" minimum is committed time" CHECK
 SCHED-STEP SUB-CPU CTX-BUS + @ 8 S" sub earlier than main despite equal initial cycles" CHECK ;
: TEST-DEADLINE ( -- )
 PREPARE 1000000 SCHED-RUN
 SCHED-MAIN-NS @ 1000000 >= TRUE S" main reaches deadline" CHECK
 SCHED-SUB-NS @ 1000000 >= TRUE S" sub reaches deadline" CHECK
 MAIN-CPU CTX-BUS + @ 3996 S" whole main NOP overshoot" CHECK
 SUB-CPU CTX-BUS + @ 4000 S" whole sub NOP target" CHECK
 \ SCHED-STEPS counts CPU batches; tests/time/scheduler-batch.fs checks batches against single steps.
 SCHED-STEPS @ 1997 S" exact CPU batch count" CHECK
 SCHED-STEPS @ { steps -- }
 0 SCHED-RUN 100 SCHED-RUN
 SCHED-STEPS @ steps S" past deadline does not rewind or execute" CHECK ;
: TEST-LONG-INSTRUCTION ( -- )
 PREPARE
 $CD MAIN-RAM C! $34 MAIN-RAM 1+ C! $12 MAIN-RAM 2 + C!
 1 SCHED-RUN
 MAIN-CPU CTX-BUS + @ 17 S" CALL completes despite one ns deadline" CHECK
 SUB-CPU CTX-BUS + @ 4 S" sub independent instruction completion" CHECK
 MAIN-CPU CPU-SELECT R.PC @ $1234 S" main CALL result retained" CHECK
 SCHED-MAIN-NS @ 17 MAIN-HZ T>NS S" main actual overshoot retained" CHECK
 SCHED-SUB-NS @ 1000 S" sub actual overshoot retained" CHECK ;
: WAIT-READ ( address -- ) DROP 3 CYCLES +! ;
: TEST-WAIT-HALT ( -- )
 PREPARE MAIN-CPU CPU-SELECT
 ['] WAIT-READ CONTEND-XT ! CONTEND-PAGES 256 1 FILL CPU-FLUSH
 SCHED-STEP MAIN-CPU CTX-BUS + @ 7 S" wait included in CPU actual cycles" CHECK
 SCHED-MAIN-NS @ 7 MAIN-HZ T>NS S" wait included in ns" CHECK
 PREPARE $76 MAIN-RAM C! $76 SUB-RAM C!
 10000 SCHED-RUN
 MAIN-CPU CPU-SELECT HALTED @ 1 S" main HALT remains halted" CHECK
 SUB-CPU CPU-SELECT HALTED @ 1 S" sub HALT remains halted" CHECK
 SCHED-NOW @ 10000 >= TRUE S" HALT advances virtual time" CHECK ;
: TEST-START-OFFSET ( -- )
 PREPARE MAIN-CPU CPU-SELECT 400 CYCLES ! CPU-FLUSH SCHED-INIT
 SCHED-STEP MAIN-CPU CTX-BUS + @ 400 S" ahead main does not execute" CHECK
 SUB-CPU CTX-BUS + @ 4 S" behind sub chosen" CHECK
 200000 SCHED-RUN SCHED-NOW @ 200000 >= TRUE S" offset CPUs reach deadline" CHECK ;
: TEST-INTERRUPTS ( -- )
 PREPARE MAIN-CPU CPU-SELECT
 1 R.IM ! 1 IFF1 ! 1 IFF2 ! 0 1000 INT-SET CPU-FLUSH
 SUB-CPU CPU-SELECT 0 NMI-SET CPU-FLUSH
 SCHED-STEP MAIN-CPU CPU-SELECT
 CYCLES @ 13 S" interrupt acknowledgement is a scheduling unit" CHECK
 R.PC @ $38 S" main IM1 destination" CHECK
 SCHED-STEP SUB-CPU CPU-SELECT
 CYCLES @ 11 S" sub NMI scheduling unit" CHECK
 R.PC @ $66 S" sub NMI destination" CHECK ;
: BACKWARD-REFRESH ( -- ) SCHED-REFRESH ;
: TEST-RESET-BOUNDARY ( -- )
 PREPARE 1000 SCHED-RUN MAIN-RAM MAIN-CPU CPU-INIT
 ['] BACKWARD-REFRESH CATCH SCHED-STATE-ERROR S" external CPU rewind needs explicit scheduler init" CHECK
 SCHED-INIT SCHED-NOW @ 0 S" explicit rebase after reset" CHECK ;
: BAD-DEADLINE ( -- ) -1 SCHED-RUN ;
: NESTED-INPUT ( port -- byte ) DROP 1 SCHED-RUN 0 ;
: FAILING-INPUT ( port -- byte ) DROP -4567 THROW ;
: RUN-ERROR ( -- ) 10000 SCHED-RUN ;
: INIT-DURING-RUN ( -- ) TRUE SCHED-RUNNING ! SCHED-INIT ;
: TEST-ERRORS ( -- )
 PREPARE ['] BAD-DEADLINE CATCH TIME-RANGE-ERROR S" negative deadline rejected" CHECK
 SCHED-RUNNING @ 0 S" running guard cleared on bad deadline" CHECK
 MAIN-CPU CPU-SELECT $DB MAIN-RAM C! ['] FAILING-INPUT PORT-IN-XT ! CPU-FLUSH
 ['] RUN-ERROR CATCH -4567 S" original CPU exception propagated" CHECK
 SCHED-RUNNING @ 0 S" scheduler guard cleared on CPU exception" CHECK
 CPU-RUNNING @ 0 S" CPU guard cleared on CPU exception" CHECK
 SUB-CPU CTX-BUS + @ 0 S" no later sub instruction after failure" CHECK
 MAIN-CPU CTX-BUS + @ 7 S" failing CPU retains callback cycle marker" CHECK
 SCHED-MAIN-NS @ 0 S" published main time remains last successful boundary" CHECK
 SCHED-STEPS @ 0 S" failed scheduling unit is not counted" CHECK
 SCHED-REFRESH
 SCHED-MAIN-NS @ 7 MAIN-HZ T>NS S" diagnostic refresh reads failed CPU state" CHECK
 SCHED-NOW @ 0 S" diagnostic refresh does not advance pending sub" CHECK
 PREPARE MAIN-CPU CPU-SELECT $DB MAIN-RAM C! ['] NESTED-INPUT PORT-IN-XT ! CPU-FLUSH
 ['] RUN-ERROR CATCH SCHED-STATE-ERROR S" callback cannot reenter scheduler" CHECK
 SCHED-RUNNING @ 0 S" reentry failure clears guard" CHECK
 ['] INIT-DURING-RUN CATCH SCHED-STATE-ERROR S" init forbidden during run" CHECK
 FALSE SCHED-RUNNING ! ;
TEST-TIE TEST-DEADLINE TEST-LONG-INSTRUCTION TEST-WAIT-HALT TEST-START-OFFSET
TEST-INTERRUPTS TEST-RESET-BOUNDARY TEST-ERRORS
TEST-END BYE
