INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL

: SETUP ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT $8000 R.PC !
 SUB-RAM SUB-CPU CPU-INIT $8000 R.PC ! ;
: SAVED-PC ( context -- pc ) CTX-REGS + R.PC R.A - + @ ;
: SAVED-CYCLES ( context -- cycles ) CTX-BUS + @ ;
: BROKEN-IN ( port -- byte ) DROP -8844 THROW ;
: RECURSIVE-IN ( port -- byte ) DROP 1 SUB-CPU CPU-RUN 0 ;
: SWITCH-IN ( port -- byte ) DROP SUB-CPU CPU-SELECT 0 ;
: BAD-RUN ( -- ) 100 MAIN-CPU CPU-RUN ;
: PREPARE-IN ( xt -- )
 MAIN-RAM MAIN-CPU CPU-INIT $8000 R.PC !
 $DB MAIN-RAM $8000 + C! $40 MAIN-RAM $8001 + C! PORT-IN-XT ! ;
: TEST-NORMAL ( -- )
 SETUP 5 MAIN-CPU CPU-RUN
 CYCLES @ 8 S" run completes whole instructions" CHECK
 MAIN-CPU SAVED-CYCLES 8 S" run saves exceeded deadline" CHECK
 MAIN-CPU SAVED-PC $8002 S" run saves PC" CHECK
 5 MAIN-CPU CPU-RUN CYCLES @ 8 S" past deadline does not execute" CHECK
 1 SUB-CPU CPU-RUN CYCLES @ 4 S" independent sub deadline" CHECK
 MAIN-CPU CPU-SELECT CYCLES @ 8 S" main live state survives sub run" CHECK ;
: TEST-FAILURE ( -- )
 ['] BROKEN-IN PREPARE-IN ['] BAD-RUN CATCH -8844 S" callback error propagated" CHECK
 CPU-RUNNING @ 0 S" run guard cleared on failure" CHECK
 ACTIVE-CPU @ MAIN-CPU S" failed CPU stays selected" CHECK
 MAIN-CPU SAVED-PC R.PC @ S" failed PC flushed" CHECK
 MAIN-CPU SAVED-CYCLES CYCLES @ S" failed cycles flushed" CHECK
 8 SUB-CPU CPU-RUN CYCLES @ 8 S" other CPU usable after error" CHECK
 MAIN-RAM MAIN-CPU CPU-INIT 4 MAIN-CPU CPU-RUN
 CYCLES @ 4 S" failed CPU can be reset and run" CHECK ;
: TEST-RECURSION ( -- )
 ['] RECURSIVE-IN PREPARE-IN ['] BAD-RUN CATCH -8803 S" nested CPU run rejected" CHECK
 CPU-RUNNING @ 0 S" nested error clears guard" CHECK
 ACTIVE-CPU @ MAIN-CPU S" nested run did not switch CPU" CHECK
 ['] SWITCH-IN PREPARE-IN ['] BAD-RUN CATCH -8803 S" callback CPU switch rejected" CHECK
 CPU-RUNNING @ 0 S" switch error clears guard" CHECK ;
TEST-NORMAL TEST-FAILURE TEST-RECURSION TEST-END BYE
