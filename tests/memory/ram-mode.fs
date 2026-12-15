INCLUDE ./../../src/memory.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-TEST DEFINITIONS DECIMAL
: ARTIFICIAL-ROMS ( -- )
 ROM-COUNT 0 DO I ROM-BUFFER I ROM-SIZE I $20 + FILL TRUE I ROM-READY-ADDR ! LOOP ;
: CHECK-RAM-PAGES ( -- )
 256 0 DO
  READ-PAGES I CELLS + @ MAIN-RAM S" full RAM read mapping" CHECK
  WRITE-PAGES I CELLS + @ MAIN-RAM S" full RAM write mapping" CHECK
 LOOP ;
: CHECK-ROM-PAGES ( -- )
 128 0 DO
  READ-PAGES I CELLS + @ ROM-N88 ROM-BUFFER S" BASIC ROM read mapping" CHECK
  WRITE-PAGES I CELLS + @ MAIN-RAM S" ROM backing write mapping" CHECK
 LOOP ;
: VERIFY-MODE ( -- )
 ARTIFICIAL-ROMS ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 $AB 0 WRITE $CD $7FFF WRITE
 0 READ $21 S" ROM remains visible after backing write" CHECK
 $7FFF READ $21 S" last ROM byte remains visible" CHECK
 $33 MAIN-GFX! CHECK-RAM-PAGES
 0 READ $AB S" first backing byte visible in RAM mode" CHECK
 $7FFF READ $CD S" last backing byte visible in RAM mode" CHECK
 $EF 0 WRITE $12 $7FFF WRITE
 $31 MAIN-GFX! CHECK-ROM-PAGES
 0 READ $21 S" ROM returns after RAM mode" CHECK
 $33 MAIN-GFX! CHECK-RAM-PAGES
 0 READ $EF S" backing write survives switch" CHECK
 $7FFF READ $12 S" backing boundary survives switch" CHECK
 $37 MAIN-GFX! CHECK-RAM-PAGES
 0 READ $EF S" RAM mode overrides N-BASIC selection" CHECK
 $131 MAIN-GFX! GFX-CONTROL @ $31 S" control stores only byte" CHECK
 CPU-FLUSH ;
VERIFY-MODE TEST-END BYE
