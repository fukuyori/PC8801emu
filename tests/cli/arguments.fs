\ Deterministic tests for PC88-CLI. No machine ROM or disk image is required.
INCLUDE ./../../src/roms.fs
INCLUDE ./../../src/cli.fs
ALSO PC88-ROMS ALSO PC88-CLI DEFINITIONS
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- ) ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
CREATE TEST-ARGV 32 2* CELLS ALLOT
VARIABLE TEST-ARGC VARIABLE TEST-ARG#
: TEST-NEXT-ARG ( -- c-addr u )
 TEST-ARG# @ TEST-ARGC @ < IF
  TEST-ARGV TEST-ARG# @ 2* CELLS + 2@ 1 TEST-ARG# +!
 ELSE 0 0 THEN ;
: NO-ARGS ( -- ) 0 TEST-ARGC ! 0 TEST-ARG# ! ;
: ARG+ ( c-addr u -- ) TEST-ARGV TEST-ARGC @ 2* CELLS + 2! 1 TEST-ARGC +! ;
: PARSE-TEST ( -- ) ['] TEST-NEXT-ARG IS CLI-NEXT-ARG CLI-PARSE ;
: BAD? ( -- flag ) ['] PARSE-TEST CATCH 0<> ;
: GOOD-DEFAULT ( -- ) NO-ARGS PARSE-TEST CLI-MODE @ ROM-MODE-V2 S" default v2" ASSERT= ;
: GOOD-OPTIONS ( -- )
 NO-ARGS S" --rom-dir" ARG+ S" C:\roms" ARG+
 S" --mode" ARG+ S" v1h" ARG+
 S" --disk1" ARG+ S" disk.d88" ARG+
 S" --disk1-entry" ARG+ S" game.d88" ARG+
 S" --write" ARG+ S" --headless" ARG+
 S" --load-bin" ARG+ S" demo.bin" ARG+
 S" --load-address" ARG+ S" 0xC000" ARG+
 PARSE-TEST
 CLI-MODE @ ROM-MODE-V1H S" selected v1h" ASSERT=
 CLI-ROM-DIR# @ 7 S" ROM root length" ASSERT=
 CLI-DISK1# @ 8 S" drive 1 path length" ASSERT=
 CLI-DISK1-ENTRY# @ 8 S" drive 1 ZIP entry length" ASSERT=
 CLI-WRITE? @ TRUE S" write enabled" ASSERT=
 CLI-HEADLESS? @ TRUE S" headless enabled" ASSERT=
 CLI-LOAD-ADDRESS @ $C000 S" parsed hexadecimal address" ASSERT= ;
: BAD-UNKNOWN ( -- ) NO-ARGS S" --unknown" ARG+ PARSE-TEST ;
: BAD-MODE ( -- ) NO-ARGS S" --mode" ARG+ S" fast" ARG+ PARSE-TEST ;
: BAD-MISSING ( -- ) NO-ARGS S" --disk1" ARG+ PARSE-TEST ;
: BAD-NEXT-OPTION ( -- ) NO-ARGS S" --disk1" ARG+ S" --write" ARG+ PARSE-TEST ;
: BAD-DUPLICATE ( -- ) NO-ARGS S" --write" ARG+ S" --write" ARG+ PARSE-TEST ;
: BAD-ENTRY ( -- ) NO-ARGS S" --disk1-entry" ARG+ S" member.d88" ARG+ PARSE-TEST ;
: BAD-LOAD-PAIR ( -- ) NO-ARGS S" --load-bin" ARG+ S" demo.bin" ARG+ PARSE-TEST ;
: BAD-ADDRESS ( -- ) NO-ARGS S" --load-bin" ARG+ S" demo.bin" ARG+ S" --load-address" ARG+ S" 0x10000" ARG+ PARSE-TEST ;
: BAD-ADDRESS-DIGIT ( -- ) NO-ARGS S" --load-bin" ARG+ S" demo.bin" ARG+ S" --load-address" ARG+ S" $GG" ARG+ PARSE-TEST ;
: CHECK-BAD ( xt c-addr u -- ) 2>R CATCH 0<> 2R> ASSERT ;
GOOD-DEFAULT GOOD-OPTIONS
' BAD-UNKNOWN S" unknown option rejected" CHECK-BAD
' BAD-MODE S" invalid mode rejected" CHECK-BAD
' BAD-MISSING S" missing value rejected" CHECK-BAD
' BAD-NEXT-OPTION S" option used as missing value rejected" CHECK-BAD
' BAD-DUPLICATE S" duplicate option rejected" CHECK-BAD
' BAD-ENTRY S" ZIP entry without disk rejected" CHECK-BAD
' BAD-LOAD-PAIR S" binary without address rejected" CHECK-BAD
' BAD-ADDRESS S" address above 16-bit RAM rejected" CHECK-BAD
' BAD-ADDRESS-DIGIT S" non-hex address rejected" CHECK-BAD
DEPTH 0 S" stack balanced" ASSERT=
CHECKS @ . .( checks, ) FAILURES @ . .( failures) CR
: FAIL-IF-NEEDED ( -- ) FAILURES @ IF -8899 THROW THEN ;
FAIL-IF-NEEDED
BYE
