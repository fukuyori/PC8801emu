\ ROM metadata and empty-storage tests. No machine ROM is read.
INCLUDE ./../../src/roms.fs
ALSO PC88-ROMS DEFINITIONS DECIMAL
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- )
 ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
: ASSERT-SAME ( a u b v c-addr n -- ) 2>R COMPARE 0= 2R> ASSERT ;

: TEST-METADATA ( -- )
 ROM-COUNT 8 S" standard ROM count" ASSERT=
 ROM-N80 ROM-NAME S" pc8801mk2sr/mk2sr_n80.rom" S" N-BASIC path" ASSERT-SAME
 ROM-N88 ROM-NAME S" pc8801mk2sr/mk2sr_n88.rom" S" N88-BASIC path" ASSERT-SAME
 ROM-EXT0 ROM-NAME S" pc8801mk2sr/mk2sr_n88_0.rom" S" extension 0 path" ASSERT-SAME
 ROM-EXT1 ROM-NAME S" pc8801mk2sr/n88_1.rom" S" extension 1 path" ASSERT-SAME
 ROM-EXT2 ROM-NAME S" pc8801mk2sr/n88_2.rom" S" extension 2 path" ASSERT-SAME
 ROM-EXT3 ROM-NAME S" pc8801mk2sr/n88_3.rom" S" extension 3 path" ASSERT-SAME
 ROM-KANJI1 ROM-NAME S" pc8801mk2sr/kanji1.rom" S" level 1 kanji path" ASSERT-SAME
 ROM-SUB ROM-NAME S" pc80s31/disk.rom" S" standard disk ROM path" ASSERT-SAME
 ROM-DEFAULT-DIR S" roms" S" default root" ASSERT-SAME
 ROM-N80 ROM-SIZE 32768 S" N-BASIC size" ASSERT=
 ROM-N88 ROM-SIZE 32768 S" N88-BASIC size" ASSERT=
 ROM-EXT0 ROM-SIZE 8192 S" extension 0 size" ASSERT=
 ROM-EXT1 ROM-SIZE 8192 S" extension 1 size" ASSERT=
 ROM-EXT2 ROM-SIZE 8192 S" extension 2 size" ASSERT=
 ROM-EXT3 ROM-SIZE 8192 S" extension 3 size" ASSERT=
 ROM-KANJI1 ROM-SIZE 131072 S" level 1 kanji size" ASSERT=
 ROM-SUB ROM-SIZE 2048 S" disk ROM size" ASSERT= ;

: ZEROED? ( addr u -- flag )
 0 ?DO DUP I + C@ IF DROP FALSE UNLOOP EXIT THEN LOOP DROP TRUE ;
: TEST-STORAGE ( -- )
 ROM-COUNT 1- 0 DO
  I ROM-BUFFER I ROM-SIZE + I 1+ ROM-BUFFER <= S" ROM buffers do not overlap" ASSERT
 LOOP
 ROM-COUNT 0 DO
  I ROM-BUFFER I ROM-SIZE ZEROED? S" ROM storage starts empty" ASSERT
  I ROM-READY? FALSE S" image is not loaded" ASSERT=
 LOOP
 ROM-COUNT 1- ROM-BUFFER ROM-COUNT 1- ROM-SIZE + ROM-STORAGE ROM-BYTES +
 S" storage end" ASSERT=
 ROMS-READY? FALSE S" ROM set is not loaded" ASSERT= ;

: BAD-NAME ( -- ) -1 ROM-NAME 2DROP ;
: BAD-SIZE ( -- ) ROM-COUNT ROM-SIZE DROP ;
: BAD-BUFFER ( -- ) -1 ROM-BUFFER DROP ;
: BAD-READY ( -- ) ROM-COUNT ROM-READY? DROP ;
: TEST-BOUNDS ( -- )
 ['] BAD-NAME CATCH ROM-INDEX-ERROR S" negative ROM name index" ASSERT=
 ['] BAD-SIZE CATCH ROM-INDEX-ERROR S" ROM size upper bound" ASSERT=
 ['] BAD-BUFFER CATCH ROM-INDEX-ERROR S" negative ROM buffer index" ASSERT=
 ['] BAD-READY CATCH ROM-INDEX-ERROR S" ROM ready upper bound" ASSERT= ;

: TEST-RESET ( -- )
 ROM-COUNT 0 DO 255 I ROM-BUFFER C! TRUE I ROM-READY-ADDR ! LOOP
 ROMS-READY? TRUE S" ready flags can represent a loaded set" ASSERT=
 ROM-RESET
 TEST-STORAGE ;

: TEST-ALL ( -- )
 TEST-METADATA TEST-STORAGE TEST-BOUNDS TEST-RESET
 DEPTH 0 S" data stack" ASSERT=
 CHECKS @ . ." ROM layout checks, " FAILURES @ . ." failures" CR ;
TEST-ALL FAILURES @ [IF] -4611 THROW [THEN] BYE
