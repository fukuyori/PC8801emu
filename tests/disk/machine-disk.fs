\ Disk 8255 assembly inside the headless initializer. Synthetic programs only.
INCLUDE ./../../src/machine-disk.fs
INCLUDE ./../../src/headless-run.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-HEADLESS-RUN ALSO PC88-MACHINE-DISK
ALSO PC88-TEST DEFINITIONS DECIMAL

\ MAIN: set its 8255 mode, write a byte to port FDH, HALT.
CREATE MAIN-CODE $3E C, $91 C, $D3 C, $FF C, $3E C, $5A C, $D3 C, $FD C, $76 C,
\ SUB: set its 8255 mode, wait, read port FCH into 4000H, HALT.
CREATE SUB-CODE $3E C, $91 C, $D3 C, $FF C, $06 C, $00 C, $10 C, $FE C,
 $DB C, $FC C, $32 C, $00 C, $40 C, $76 C,

: INIT-DISK ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-CODE MAIN-RAM 9 MOVE SUB-CODE SUB-RAM 14 MOVE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH MACHINE-DISK-RESET ;

: TEST-LINK ( -- )
 ['] INIT-DISK 2000000 HEADLESS-RUN 0 S" disk link run succeeds" CHECK
 SUB-RAM $4000 + C@ $5A S" SUB port FCH reads MAIN port FDH byte" CHECK
 ['] INIT-DISK 2000000 HEADLESS-RUN 0 S" second disk link run succeeds" CHECK
 SUB-RAM $4000 + C@ $5A S" second run repeats the transfer" CHECK ;

TEST-LINK TEST-END BYE
