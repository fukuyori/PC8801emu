\ Optional local-only check. Reads the user's disk.rom; never emits ROM bytes.
INCLUDE ./../../src/sub-memory.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-SUB-MEMORY ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE ORIGINAL SUB-ROM-BYTES ALLOT
S" roms" ROM-SUB ROM-LOAD-ONE
ROM-SUB ROM-BUFFER ORIGINAL SUB-ROM-BYTES MOVE
SUB-MEMORY-INIT
: CHECK-LOCAL ( -- )
 SUB-ROM-BYTES 0 DO
  I READ ORIGINAL I + C@ S" local unmodified disk ROM maps byte exactly" CHECK
  $AA I WRITE
 LOOP
 ROM-SUB ROM-BUFFER SUB-ROM-BYTES ORIGINAL SUB-ROM-BYTES COMPARE 0 S" local ROM memory remains unpatched" CHECK
 $7DF READ ORIGINAL $7DF + C@ S" MAME hack byte 7DF is not replaced" CHECK
 $7E0 READ ORIGINAL $7E0 + C@ S" MAME hack byte 7E0 is not replaced" CHECK
 $800 READ 255 S" unloaded ROM region is FF" CHECK ;
CHECK-LOCAL TEST-END BYE
