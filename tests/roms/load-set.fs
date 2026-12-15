\ Standard machine-ROM transaction and BASIC-mode tests with artificial files.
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
: GOOD ( -- ) S" good" CASE-ROOT ROM-LOAD-SET ;
: MISSING-KANJI ( -- ) S" missing-kanji" CASE-ROOT ROM-LOAD-SET ;
: MISSING-SUB ( -- ) S" missing-sub" CASE-ROOT ROM-LOAD-SET ;
: SHORT-KANJI ( -- ) S" short-kanji" CASE-ROOT ROM-LOAD-SET ;
: LONG-SUB ( -- ) S" long-sub" CASE-ROOT ROM-LOAD-SET ;
: FR-ONLY ( -- ) S" fr-only" CASE-ROOT ROM-LOAD-SET ;
: KANJI2-ONLY ( -- ) S" kanji2-only" CASE-ROOT ROM-LOAD-SET ;
: FILLED? { address length byte -- flag }
 length 0 ?DO address I + C@ byte <> IF FALSE UNLOOP EXIT THEN LOOP TRUE ;
: CHECK-EMPTY ( -- )
 ROMS-READY? FALSE S" failed machine ROM set is not ready" ASSERT=
 ROM-MAIN-READY? FALSE S" failed machine load invalidates main set" ASSERT=
 ROM-COUNT 0 DO
  I ROM-READY? FALSE S" all image flags are invalidated" ASSERT=
  I ROM-BUFFER I ROM-SIZE 0 FILLED? S" all machine ROM buffers are erased" ASSERT
 LOOP ;
: CHECK-CONTENTS ( -- )
 ROMS-READY? TRUE S" complete machine ROM set is ready" ASSERT=
 ROM-MAIN-READY? TRUE S" main set is ready" ASSERT=
 ROM-COUNT 0 DO
  I ROM-READY? TRUE S" each standard image is ready" ASSERT=
  I ROM-BUFFER I ROM-SIZE I 17 + FILLED? S" each complete image contains its pattern" ASSERT
 LOOP ;
: TEST-LOAD ( -- )
 GOOD CHECK-CONTENTS
 GOOD CHECK-CONTENTS
 ['] MISSING-KANJI CATCH 0<> S" missing level 1 kanji ROM rejected" ASSERT CHECK-EMPTY
 GOOD ['] MISSING-SUB CATCH 0<> S" missing standard disk ROM rejected" ASSERT CHECK-EMPTY
 GOOD ['] SHORT-KANJI CATCH ROM-SIZE-ERROR S" short kanji ROM rejected" ASSERT= CHECK-EMPTY
 GOOD ['] LONG-SUB CATCH ROM-SIZE-ERROR S" oversized disk ROM rejected" ASSERT= CHECK-EMPTY
 GOOD ['] FR-ONLY CATCH 0<> S" FR disk ROM is not a fallback" ASSERT CHECK-EMPTY
 GOOD ['] KANJI2-ONLY CATCH 0<> S" level 2 kanji ROM is not a fallback" ASSERT CHECK-EMPTY
 GOOD CHECK-CONTENTS ;

VARIABLE CLOSES VARIABLE SAW-EARLIER-IMAGES
-4691 CONSTANT TEST-PARTIAL-ERROR
-4692 CONSTANT TEST-LAST-CLOSE-ERROR
: PARTIAL-SUB { destination count fid -- actual ior }
 count 2048 = IF
  ROM-MAIN-READY? ROM-KANJI1 ROM-READY? AND SAW-EARLIER-IMAGES !
  destination 2 fid READ-FILE DUP IF EXIT THEN DROP TEST-PARTIAL-ERROR
 ELSE destination count fid READ-FILE THEN ;
: LAST-CLOSE-ERROR ( fid -- ior )
 CLOSE-FILE DUP IF EXIT THEN
 1 CLOSES +! CLOSES @ ROM-COUNT = IF DROP TEST-LAST-CLOSE-ERROR THEN ;
: TEST-IO-ROLLBACK ( -- )
 GOOD 0 SAW-EARLIER-IMAGES !
 ['] PARTIAL-SUB IS ROM-FILE-READ
 ['] GOOD CATCH TEST-PARTIAL-ERROR S" partial sub-ROM error propagated" ASSERT=
 ['] READ-FILE IS ROM-FILE-READ
 SAW-EARLIER-IMAGES @ TRUE S" rollback after main and kanji finished" ASSERT=
 CHECK-EMPTY
 GOOD 0 CLOSES !
 ['] LAST-CLOSE-ERROR IS ROM-FILE-CLOSE
 ['] GOOD CATCH TEST-LAST-CLOSE-ERROR S" final close error is not machine readiness" ASSERT=
 ['] CLOSE-FILE IS ROM-FILE-CLOSE
 CLOSES @ ROM-COUNT S" final image close was attempted" ASSERT=
 CHECK-EMPTY GOOD CHECK-CONTENTS ;

: BAD-LOW-MODE ( -- ) -1 ROM-MODE! ;
: BAD-HIGH-MODE ( -- ) ROM-MODE-COUNT ROM-MODE! ;
: BAD-MODE-NAME ( -- ) ROM-MODE-COUNT ROM-MODE-NAME 2DROP ;
: TEST-MODES ( -- )
 ROM-MODE@ ROM-MODE-V2 S" module starts in V2" ASSERT=
 ROM-MODE-COUNT 0 DO
  I ROM-MODE!
  ROM-MODE@ I S" selected numeric mode" ASSERT=
  ROM-BASIC-INDEX I ROM-MODE-N = IF ROM-N80 ELSE ROM-N88 THEN S" selected BASIC image" ASSERT=
  ROM-BASIC-BUFFER ROM-BASIC-INDEX ROM-BUFFER S" selected BASIC buffer" ASSERT=
  GOOD ROM-MODE@ I S" loading preserves mode" ASSERT=
  ['] MISSING-SUB CATCH 0<> S" failed reload in selected mode" ASSERT
  ROM-MODE@ I S" failed loading preserves mode" ASSERT=
  CHECK-EMPTY
 LOOP
 ROM-MODE-N ROM-MODE-NAME S" n" S" N name" ASSERT-SAME
 ROM-MODE-V1S ROM-MODE-NAME S" v1s" S" V1S name" ASSERT-SAME
 ROM-MODE-V1H ROM-MODE-NAME S" v1h" S" V1H name" ASSERT-SAME
 ROM-MODE-V2 ROM-MODE-NAME S" v2" S" V2 name" ASSERT-SAME
 ROM-MODE-N ROM-MODE!
 ['] BAD-LOW-MODE CATCH ROM-MODE-ERROR S" negative mode rejected" ASSERT=
 ['] BAD-HIGH-MODE CATCH ROM-MODE-ERROR S" mode upper bound rejected" ASSERT=
 ['] BAD-MODE-NAME CATCH ROM-MODE-ERROR S" mode name upper bound rejected" ASSERT=
 ROM-MODE@ ROM-MODE-N S" rejected mode keeps previous selection" ASSERT=
 ROM-RESET ROM-MODE@ ROM-MODE-N S" ROM reset keeps machine configuration" ASSERT=
 ROM-MODE-V2 ROM-MODE! ;

: TEST-ALL ( -- )
 TEST-MODES TEST-LOAD TEST-IO-ROLLBACK
 DEPTH 0 S" data stack" ASSERT=
 CHECKS @ . ." machine ROM checks, " FAILURES @ . ." failures" CR ;
TEST-ALL FAILURES @ [IF] -4617 THROW [THEN] BYE
