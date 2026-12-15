\ Main-ROM loader tests. Fixtures are artificial files below repository/.work.
INCLUDE ./../../src/roms.fs
ALSO PC88-ROMS DEFINITIONS DECIMAL
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- )
 ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
: ASSERT-SAME ( a u b v c-addr n -- ) 2>R COMPARE 0= 2R> ASSERT ;
CREATE TEST-BASE 512 ALLOT VARIABLE TEST-BASE#
NEXT-ARG DUP 500 > [IF] -24 THROW [THEN]
DUP TEST-BASE# ! TEST-BASE SWAP MOVE
CREATE TEST-ROOT 1024 ALLOT
: CASE-ROOT { name length -- c-addr u }
 TEST-BASE TEST-ROOT TEST-BASE# @ MOVE
 [CHAR] / TEST-ROOT TEST-BASE# @ + C!
 name TEST-ROOT TEST-BASE# @ 1+ + length MOVE
 TEST-ROOT TEST-BASE# @ 1+ length + ;
: GOOD ( -- ) S" good" CASE-ROOT ROM-LOAD-MAIN ;
: MISSING ( -- ) S" missing" CASE-ROOT ROM-LOAD-MAIN ;
: SHORT ( -- ) S" short" CASE-ROOT ROM-LOAD-MAIN ;
: LONG ( -- ) S" long" CASE-ROOT ROM-LOAD-MAIN ;
: FILLED? { address length byte -- flag }
 length 0 ?DO address I + C@ byte <> IF FALSE UNLOOP EXIT THEN LOOP TRUE ;
: CHECK-MAIN-EMPTY ( -- )
 ROM-MAIN-READY? FALSE S" failed main set is invalid" ASSERT=
 ROM-MAIN-COUNT 0 DO
  I ROM-READY? FALSE S" failed main image flag is false" ASSERT=
  I ROM-BUFFER I ROM-SIZE 0 FILLED? S" failed main buffer is empty" ASSERT
 LOOP ;
: CHECK-MAIN-CONTENTS ( -- )
 ROM-MAIN-READY? TRUE S" six main images are ready" ASSERT=
 ROM-MAIN-COUNT 0 DO
  I ROM-READY? TRUE S" main image flag is true" ASSERT=
  I ROM-BUFFER I ROM-SIZE I 17 + FILLED? S" bank has its own complete pattern" ASSERT
 LOOP
 ROM-KANJI1 ROM-READY? FALSE S" kanji is not loaded here" ASSERT=
 ROM-SUB ROM-READY? FALSE S" disk ROM is not loaded here" ASSERT=
 ROMS-READY? FALSE S" six images do not publish machine readiness" ASSERT= ;
: TEST-MAIN ( -- )
 ROM-RESET GOOD CHECK-MAIN-CONTENTS
 GOOD CHECK-MAIN-CONTENTS
 ['] MISSING CATCH 0<> S" missing main image rejected" ASSERT CHECK-MAIN-EMPTY
 GOOD CHECK-MAIN-CONTENTS
 ['] SHORT CATCH ROM-SIZE-ERROR S" short main image rejected" ASSERT= CHECK-MAIN-EMPTY
 GOOD CHECK-MAIN-CONTENTS
 ['] LONG CATCH ROM-SIZE-ERROR S" oversized main image rejected" ASSERT= CHECK-MAIN-EMPTY
 GOOD CHECK-MAIN-CONTENTS ;
: MISSING-ONE ( -- ) S" missing" CASE-ROOT ROM-EXT1 ROM-LOAD-ONE ;
: TEST-ONE ( -- )
 ROM-RESET S" good" CASE-ROOT ROM-EXT2 ROM-LOAD-ONE
 ROM-COUNT 0 DO I ROM-READY? I ROM-EXT2 = S" only requested image is ready" ASSERT= LOOP
 ROM-EXT2 ROM-BUFFER ROM-EXT2 ROM-SIZE 21 FILLED? S" selected bank contents" ASSERT
 ROM-MAIN-READY? FALSE S" one bank is not a main set" ASSERT=
 GOOD
 ['] MISSING-ONE CATCH 0<> S" missing single reload rejected" ASSERT
 ROM-EXT1 ROM-READY? FALSE S" failed single bank is invalid" ASSERT=
 ROM-EXT1 ROM-BUFFER ROM-EXT1 ROM-SIZE 0 FILLED? S" failed single bank is erased" ASSERT
 ROM-N80 ROM-BUFFER ROM-N80 ROM-SIZE 17 FILLED? S" other single-load buffers are retained" ASSERT
 ROM-MAIN-READY? FALSE S" failed single reload invalidates main readiness" ASSERT=
 GOOD CHECK-MAIN-CONTENTS ;

VARIABLE SAW-EARLIER-BANKS
-4690 CONSTANT PARTIAL-READ-ERROR
: PARTIAL-READ { destination count fid -- actual ior }
 count 8192 = IF
  ROM-N80 ROM-READY? ROM-N88 ROM-READY? AND SAW-EARLIER-BANKS !
  destination 2 fid READ-FILE DUP IF EXIT THEN DROP PARTIAL-READ-ERROR
 ELSE destination count fid READ-FILE THEN ;
: TEST-PARTIAL ( -- )
 GOOD 0 SAW-EARLIER-BANKS !
 ['] PARTIAL-READ IS ROM-FILE-READ
 ['] GOOD CATCH PARTIAL-READ-ERROR S" partial extension read error propagated" ASSERT=
 ['] READ-FILE IS ROM-FILE-READ
 SAW-EARLIER-BANKS @ TRUE S" rollback follows already completed banks" ASSERT=
 CHECK-MAIN-EMPTY
 GOOD CHECK-MAIN-CONTENTS ;

CREATE LONG-ROOT ROM-PATH-CAPACITY ALLOT
CREATE ROOT-NUL 97 C, 0 C, 98 C,
: TOO-LONG ( -- ) LONG-ROOT ROM-PATH-CAPACITY ROM-N80 ROM-PATH 2DROP ;
: NEGATIVE-ROOT ( -- ) LONG-ROOT -1 ROM-N80 ROM-PATH 2DROP ;
: NUL-ROOT ( -- ) ROOT-NUL 3 ROM-N80 ROM-PATH 2DROP ;
: BAD-MAIN-ROOT ( -- ) LONG-ROOT ROM-PATH-CAPACITY ROM-LOAD-MAIN ;
: TEST-PATH ( -- )
 0 0 ROM-N80 ROM-PATH S" pc8801mk2sr/mk2sr_n80.rom" S" empty root is relative" ASSERT-SAME
 S" roms" ROM-N80 ROM-PATH S" roms/pc8801mk2sr/mk2sr_n80.rom" S" root separator added" ASSERT-SAME
 S" roms/" ROM-N80 ROM-PATH S" roms/pc8801mk2sr/mk2sr_n80.rom" S" slash not duplicated" ASSERT-SAME
 LONG-ROOT ROM-PATH-CAPACITY 97 FILL
 [CHAR] \ LONG-ROOT 4 + C!
 LONG-ROOT 5 ROM-N80 ROM-PATH NIP ROM-N80 ROM-NAME NIP 5 +
 S" Windows separator not duplicated" ASSERT=
 LONG-ROOT ROM-PATH-CAPACITY 97 FILL
 LONG-ROOT ROM-PATH-CAPACITY ROM-N80 ROM-NAME NIP - 1- ROM-N80 ROM-PATH NIP
 ROM-PATH-CAPACITY S" exact path capacity accepted" ASSERT=
 ['] TOO-LONG CATCH ROM-PATH-ERROR S" oversized path rejected" ASSERT=
 ['] NEGATIVE-ROOT CATCH -24 S" negative root length rejected" ASSERT=
 ['] NUL-ROOT CATCH ROM-PATH-ERROR S" embedded NUL rejected" ASSERT=
 GOOD ['] BAD-MAIN-ROOT CATCH ROM-PATH-ERROR S" bad reload root rejected" ASSERT=
 CHECK-MAIN-EMPTY ;

: TEST-ALL ( -- )
 TEST-MAIN TEST-ONE TEST-PARTIAL TEST-PATH
 DEPTH 0 S" data stack" ASSERT=
 CHECKS @ . ." main ROM checks, " FAILURES @ . ." failures" CR ;
TEST-ALL FAILURES @ [IF] -4615 THROW [THEN] BYE
