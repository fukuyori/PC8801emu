INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL

CPU-FLUSH
MAIN-RAM MAIN-CPU CPU-INIT
ACTIVE-CPU @ MAIN-CPU S" main selected after init" CHECK
R.PC @ 0 S" initial PC" CHECK
R.SP @ 65535 S" initial SP" CHECK
$1234 R.PC ! $42 R.A !
MAIN-CPU CPU-SELECT
R.PC @ $1234 S" selecting same CPU keeps live registers" CHECK
SUB-RAM SUB-CPU CPU-INIT
ACTIVE-CPU @ SUB-CPU S" sub selected after init" CHECK
R.PC @ 0 S" sub initialized independently" CHECK
$5678 R.PC ! $99 R.A !
MAIN-CPU CPU-SELECT
R.PC @ $1234 S" main PC restored" CHECK
R.A @ $42 S" main A restored" CHECK
READ-PAGES @ MAIN-RAM S" main backing selected" CHECK
SUB-CPU CPU-SELECT
R.PC @ $5678 S" sub PC restored" CHECK
R.A @ $99 S" sub A restored" CHECK
READ-PAGES @ SUB-RAM S" sub backing selected" CHECK

$ABCD R.PC ! CPU-FLUSH
SUB-CPU CTX-REGS + R.PC R.A - + @ $ABCD S" flush saves live PC" CHECK
MAIN-RAM MAIN-CPU CPU-INIT
R.PC @ 0 S" reinitialization resets main PC" CHECK
IO-CYCLE @ 0 S" initialization resets access time" CHECK
SUB-CPU CPU-SELECT
R.PC @ $ABCD S" reset of other CPU preserves PC" CHECK
TEST-END BYE
