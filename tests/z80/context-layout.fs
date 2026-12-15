INCLUDE ./../../src/z80/context.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-TEST DEFINITIONS DECIMAL
CPU-LAYOUT? TRUE S" pinned workspace layout" CHECK
/CPU 4664 S" context bytes" CHECK
P-AT CELL+ R.A - 200 S" register workspace" CHECK
IO-CYCLE CELL+ CYCLES - 32 S" bus workspace" CHECK
PORT-OUT-XT CELL+ CONTEND-XT - 24 S" port workspace" CHECK
BUS-BYTE CELL+ RUN-LIMIT - 48 S" event workspace" CHECK
CTX-READ-PAGES 304 S" scalar boundary" CHECK
CTX-WRITE-PAGES CTX-READ-PAGES - 2048 S" read page storage" CHECK
CTX-CONTEND-PAGES CTX-WRITE-PAGES - 2048 S" write page storage" CHECK
CTX-ACK CTX-CONTEND-PAGES - 256 S" contention storage" CHECK
CTX-ACK 4656 S" callback stored after existing pages" CHECK
/CPU CTX-ACK - CELL S" callback has one context cell" CHECK
INT-ACK-XT BUS-BYTE CELL+ S" callback follows old event scalars" CHECK
SUB-CPU MAIN-CPU - /CPU >= TRUE S" contexts do not overlap" CHECK
SUB-RAM MAIN-RAM - 65536 >= TRUE S" backing RAM does not overlap" CHECK
ACTIVE-CPU @ 0 S" no selected CPU at load" CHECK
TEST-END BYE
