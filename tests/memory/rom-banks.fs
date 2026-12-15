INCLUDE ./../../src/memory.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-TEST DEFINITIONS DECIMAL
: ARTIFICIAL-ROMS ( -- )
 ROM-COUNT 0 DO I ROM-BUFFER I ROM-SIZE I $20 + FILL TRUE I ROM-READY-ADDR ! LOOP ;
: VERIFY-BANKS ( -- )
 ARTIFICIAL-ROMS ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 GFX-CONTROL @ $31 S" default graphics control" CHECK
 MISC-CONTROL @ $80 S" default misc control" CHECK
 EXT-ROM-CONTROL @ $FF S" default extension control" CHECK
 4 0 DO
  I $80 OR MAIN-MISC! $FE MAIN-EXT!
  $5FFF READ $21 S" base ROM before extension" CHECK
  $6000 READ I $22 + S" extension first byte" CHECK
  $7FFF READ I $22 + S" extension last byte" CHECK
  $8000 READ 0 S" RAM after extension" CHECK
  I $A0 + $6000 WRITE
  $6000 READ I $22 + S" extension write keeps ROM visible" CHECK
  MAIN-RAM $6000 + C@ I $A0 + S" extension backing write" CHECK
 LOOP
 $FF MAIN-EXT! $6000 READ $21 S" internal extension disabled" CHECK
 $FE MAIN-EXT! $35 MAIN-GFX!
 0 READ $20 S" N-BASIC selected" CHECK $6000 READ $20 S" extension hidden in N-BASIC" CHECK
 $33 MAIN-GFX! $6000 READ $A3 S" RAM mode overrides internal extension" CHECK
 $31 MAIN-GFX! $6000 READ $25 S" extension bank retained across modes" CHECK
 $181 MAIN-MISC! MISC-CONTROL @ $81 S" misc control byte mask" CHECK
 $6000 READ $23 S" bank selection low two bits" CHECK
 $1FF MAIN-EXT! EXT-ROM-CONTROL @ $FF S" extension control byte mask" CHECK
 $6000 READ $21 S" extension disabled after byte masking" CHECK ;
VERIFY-BANKS TEST-END BYE
