INCLUDE ./../../src/memory.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-TEST DEFINITIONS DECIMAL
: PREPARE ( -- )
 ROM-COUNT 0 DO I ROM-BUFFER I ROM-SIZE I $20 + FILL TRUE I ROM-READY-ADDR ! LOOP
 ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 256 0 DO MAIN-RAM I 8 LSHIFT + 256 I FILL LOOP ;
: VERIFY-WINDOW ( -- )
 PREPARE
 $80 MAIN-WINDOW! $8000 READ $80 S" default window is identity" CHECK
 $10 MAIN-WINDOW!
 $8000 READ $10 S" window first byte" CHECK
 $83FF READ $13 S" window last byte" CHECK
 $8400 READ $84 S" byte after window is not remapped" CHECK
 $77 $8000 WRITE MAIN-RAM $1000 + C@ $77 S" window writes physical MAIN behind ROM" CHECK
 $1000 READ $21 S" ordinary address still reads BASIC" CHECK
 $EF MAIN-WINDOW!
 $8000 READ $EF S" window before F000 boundary" CHECK
 $8100 READ $F0 S" window reaches physical MAIN F000" CHECK
 $FF MAIN-WINDOW!
 $8000 READ $FF S" window at last page" CHECK
 $8100 READ 0 S" window wraps at 64KiB" CHECK
 $8300 READ 2 S" window after wrap" CHECK
 MAIN-WINDOW+ WINDOW-BANK @ 0 S" increment wraps bank" CHECK
 $8000 READ 0 S" increment remaps window" CHECK
 $FF MAIN-WINDOW! $33 MAIN-GFX!
 $8000 READ $80 S" RAM mode disables window" CHECK
 $35 MAIN-GFX! $8000 READ $80 S" N-BASIC disables window" CHECK
 $31 MAIN-GFX! $8000 READ $FF S" N88 restores retained window" CHECK
 $1FF MAIN-WINDOW! WINDOW-BANK @ $FF S" window register is a byte" CHECK ;
VERIFY-WINDOW TEST-END BYE
