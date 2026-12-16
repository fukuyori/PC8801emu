\ ROM/mode startup integration using private artificial files in .work only.
INCLUDE ./../../src/system.fs
INCLUDE ./../../src/cli.fs
INCLUDE ./../../src/cli-rom.fs
ALSO Z80 ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-CPU ALSO PC88-CLI ALSO PC88-CLI-ROM DEFINITIONS
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- ) ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
: ASSERT-SAME ( a u b v c-addr n -- ) 2>R COMPARE 0= 2R> ASSERT ;
CREATE GOOD-ROOT 1024 ALLOT VARIABLE GOOD-ROOT#
CREATE BAD-ROOT 1024 ALLOT VARIABLE BAD-ROOT#
: SAVE-PATH { destination length-address | source length -- }
 NEXT-ARG TO length TO source length 1024 > IF -24 THROW THEN
 source destination length MOVE length length-address ! ;
GOOD-ROOT GOOD-ROOT# SAVE-PATH
BAD-ROOT BAD-ROOT# SAVE-PATH
CREATE TEST-ARGV 8 2* CELLS ALLOT
VARIABLE TEST-ARGC VARIABLE TEST-ARG#
: TEST-NEXT-ARG ( -- c-addr u )
 TEST-ARG# @ TEST-ARGC @ < IF TEST-ARGV TEST-ARG# @ 2* CELLS + 2@ 1 TEST-ARG# +! ELSE 0 0 THEN ;
: NO-ARGS ( -- ) 0 TEST-ARGC ! 0 TEST-ARG# ! ;
: ARG+ ( c-addr u -- ) TEST-ARGV TEST-ARGC @ 2* CELLS + 2! 1 TEST-ARGC +! ;
: PARSE-GOOD { mode mode-length -- }
 NO-ARGS S" --rom-dir" ARG+ GOOD-ROOT GOOD-ROOT# @ ARG+
 mode-length IF S" --mode" ARG+ mode mode-length ARG+ THEN
 ['] TEST-NEXT-ARG IS CLI-NEXT-ARG CLI-PARSE ;
: PREPARE-MAIN ( -- )
 MAIN-RAM 65536 $AA FILL MAIN-RAM MAIN-CPU CPU-INIT
 MAIN-CPU CPU-SELECT $1234 R.PC ! $4321 CYCLES ! CPU-FLUSH ;
: ZEROED? { address length -- flag }
 length 0 ?DO address I + C@ IF FALSE UNLOOP EXIT THEN LOOP TRUE ;
: DEFAULT-ROOT? ( -- flag ) CLI-RESET CLI-ROM-ROOT S" roms" COMPARE 0= ;
: TEST-DEFAULT-MODE ( -- )
 S" " PARSE-GOOD PREPARE-MAIN CLI-APPLY-ROM
 ROM-MODE@ ROM-MODE-V2 S" default v2 applied" ASSERT=
 ROMS-READY? TRUE S" complete ROM set required" ASSERT=
 MAIN-RAM 65536 ZEROED? S" RAM cleared by selected-mode setup" ASSERT
 MAIN-CPU CPU-SELECT R.PC @ 0= S" main CPU reset after ROM load" ASSERT
 MAIN-CPU CPU-SELECT CYCLES @ 0= S" main CPU cycle count reset" ASSERT ;
: TEST-SELECTED-MODE ( -- )
 S" v1s" PARSE-GOOD PREPARE-MAIN CLI-APPLY-ROM
 ROM-MODE@ ROM-MODE-V1S S" explicit mode applied" ASSERT=
 MAIN-CPU CPU-SELECT $100 READ 18 S" selected BASIC bank maps after apply" ASSERT= ;
: TEST-FAILED-LOAD ( -- )
 NO-ARGS S" --rom-dir" ARG+ BAD-ROOT BAD-ROOT# @ ARG+
 S" --mode" ARG+ S" v1h" ARG+ ['] TEST-NEXT-ARG IS CLI-NEXT-ARG CLI-PARSE
 ['] CLI-APPLY-ROM CATCH 0<> S" incomplete ROM set rejected" ASSERT
 ROMS-READY? FALSE S" failed set does not leave a partial ROM set ready" ASSERT=
 ROM-MODE@ ROM-MODE-V1S S" failed load does not change selected mode" ASSERT= ;
DEFAULT-ROOT? S" default ROM root" ASSERT
TEST-DEFAULT-MODE TEST-SELECTED-MODE TEST-FAILED-LOAD
DEPTH 0= S" data stack balanced" ASSERT
CHECKS @ . .( CLI ROM setup checks, ) FAILURES @ . .( failures) CR
: FAIL-IF-NEEDED ( -- ) FAILURES @ IF -8899 THROW THEN ;
FAIL-IF-NEEDED
BYE
