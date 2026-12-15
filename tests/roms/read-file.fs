\ Strict binary-file tests with artificial fixtures, never machine ROMs.
\ Run through scripts/test-rom-read.py; its final argument is the fixture folder.
INCLUDE ./../../src/roms.fs
ALSO PC88-ROMS DEFINITIONS DECIMAL
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- )
 ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
CREATE TEST-ROOT 512 ALLOT VARIABLE TEST-ROOT#
NEXT-ARG DUP 500 > [IF] -24 THROW [THEN]
DUP TEST-ROOT# ! TEST-ROOT SWAP MOVE
CREATE TEST-PATH 1024 ALLOT
: FIXTURE { name length -- c-addr u }
 TEST-ROOT TEST-PATH TEST-ROOT# @ MOVE
 [CHAR] / TEST-PATH TEST-ROOT# @ + C!
 name TEST-PATH TEST-ROOT# @ 1+ + length MOVE
 TEST-PATH TEST-ROOT# @ 1+ length + ;
CREATE GUARDED 12 ALLOT
CREATE EXPECTED 0 C, 26 C, 13 C, 10 C, 255 C, 128 C, 65 C, 0 C,
: DATA ( -- addr ) GUARDED 2 + ;
VARIABLE OPENS VARIABLE CLOSES VARIABLE READS VARIABLE SIZES VARIABLE LAST-FID
-4697 CONSTANT TEST-READ-ERROR
-4698 CONSTANT TEST-CLOSE-ERROR
-4699 CONSTANT TEST-SIZE-ERROR
: TRACK-OPEN ( c-addr u fam -- fid ior )
 OPEN-FILE DUP 0= IF 1 OPENS +! OVER LAST-FID ! THEN ;
: TRACK-CLOSE ( fid -- ior ) 1 CLOSES +! CLOSE-FILE ;
: TRACK-READ ( addr count fid -- actual ior ) 1 READS +! READ-FILE ;
: SHORT-READ { destination count fid -- actual ior }
 destination count 2 MIN fid TRACK-READ ;
: ERROR-READ { destination count fid -- actual ior }
 READS @ IF 1 READS +! 0 TEST-READ-ERROR EXIT THEN
 destination count fid SHORT-READ ;
: EOF-READ ( addr count fid -- actual ior ) DROP 2DROP 0 0 ;
: ERROR-SIZE ( fid -- ud ior ) DROP 0 0 TEST-SIZE-ERROR ;
: HUGE-SIZE ( fid -- ud ior ) DROP 8 1 0 ;
: CHANGED-SIZE ( fid -- ud ior )
 1 SIZES +! SIZES @ 1 = IF FILE-SIZE ELSE DROP 7 0 0 THEN ;
: EXTRA-READ { destination count fid -- actual ior }
 READS @ IF 1 READS +! 17 destination C! 1 0 EXIT THEN
 destination count fid TRACK-READ ;
: ERROR-CLOSE ( fid -- ior ) TRACK-CLOSE DUP IF EXIT THEN DROP TEST-CLOSE-ERROR ;
: RESET-TEST ( -- )
 GUARDED 12 90 FILL
 0 OPENS ! 0 CLOSES ! 0 READS ! 0 SIZES ! 0 LAST-FID !
 ['] TRACK-OPEN IS ROM-FILE-OPEN ['] FILE-SIZE IS ROM-FILE-SIZE
 ['] TRACK-READ IS ROM-FILE-READ ['] TRACK-CLOSE IS ROM-FILE-CLOSE ;
: EXACT ( -- ) S" exact.bin" FIXTURE DATA 8 ROM-READ-EXACT ;
: SHORT ( -- ) S" short.bin" FIXTURE DATA 8 ROM-READ-EXACT ;
: LONG ( -- ) S" long.bin" FIXTURE DATA 8 ROM-READ-EXACT ;
: MISSING ( -- ) S" absent.bin" FIXTURE DATA 8 ROM-READ-EXACT ;
: EMPTY ( -- ) S" empty.bin" FIXTURE DATA 0 ROM-READ-EXACT ;
: NEGATIVE ( -- ) S" exact.bin" FIXTURE DATA -1 ROM-READ-EXACT ;
: BAD-DESTINATION ( -- ) S" exact.bin" FIXTURE -1 8 ROM-READ-EXACT ;
: PROBE-SIZE ( -- ) LAST-FID @ FILE-SIZE THROW 2DROP ;
: CHECK-CLOSED ( -- )
 OPENS @ CLOSES @ S" every opened file was closed" ASSERT=
 ['] PROBE-SIZE CATCH 0<> S" native file handle is no longer valid" ASSERT ;
: CHECK-GUARDS ( -- )
 GUARDED C@ 90 S" lower guard 0" ASSERT=
 GUARDED 1+ C@ 90 S" lower guard 1" ASSERT=
 GUARDED 10 + C@ 90 S" upper guard 0" ASSERT=
 GUARDED 11 + C@ 90 S" upper guard 1" ASSERT= ;
: TEST-SUCCESS ( -- )
 RESET-TEST EXACT
 DATA 8 EXPECTED 8 COMPARE 0= S" binary data including CR LF Ctrl-Z is unchanged" ASSERT
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST ['] SHORT-READ IS ROM-FILE-READ EXACT
 DATA 8 EXPECTED 8 COMPARE 0= S" partial reads fill the complete buffer" ASSERT
 READS @ 4 >= S" partial read required multiple calls" ASSERT
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST EMPTY
 DATA C@ 90 S" empty file does not write destination" ASSERT=
 CHECK-CLOSED CHECK-GUARDS ;
: TEST-SIZE-FAILURES ( -- )
 RESET-TEST ['] SHORT CATCH ROM-SIZE-ERROR S" short file rejected" ASSERT=
 READS @ 0 S" short size rejected before reading" ASSERT=
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST ['] LONG CATCH ROM-SIZE-ERROR S" oversized file rejected" ASSERT=
 READS @ 0 S" oversized size rejected before reading" ASSERT=
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST ['] HUGE-SIZE IS ROM-FILE-SIZE
 ['] EXACT CATCH ROM-SIZE-ERROR S" nonzero high size cell rejected" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] EXTRA-READ IS ROM-FILE-READ
 ['] EXACT CATCH ROM-SIZE-ERROR S" appended byte after initial size check rejected" ASSERT=
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST ['] CHANGED-SIZE IS ROM-FILE-SIZE
 ['] EXACT CATCH ROM-SIZE-ERROR S" changed final size rejected" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] MISSING CATCH 0<> S" missing file rejected" ASSERT
 OPENS @ 0 S" missing file was not opened" ASSERT=
 CLOSES @ 0 S" missing file is not closed as a valid handle" ASSERT=
 RESET-TEST ['] NEGATIVE CATCH -24 S" negative requested length rejected" ASSERT=
 OPENS @ 0 S" invalid requested size rejected before open" ASSERT= ;
: TEST-IO-FAILURES ( -- )
 RESET-TEST ['] ERROR-SIZE IS ROM-FILE-SIZE
 ['] EXACT CATCH TEST-SIZE-ERROR S" size I/O error propagated" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] ERROR-READ IS ROM-FILE-READ
 ['] EXACT CATCH TEST-READ-ERROR S" error after a partial read propagated" ASSERT=
 CHECK-CLOSED CHECK-GUARDS
 RESET-TEST ['] EOF-READ IS ROM-FILE-READ
 ['] EXACT CATCH ROM-SIZE-ERROR S" premature zero-byte read rejected" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] ERROR-CLOSE IS ROM-FILE-CLOSE
 ['] EXACT CATCH TEST-CLOSE-ERROR S" close error is not success" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] ERROR-READ IS ROM-FILE-READ ['] ERROR-CLOSE IS ROM-FILE-CLOSE
 ['] EXACT CATCH TEST-READ-ERROR S" original I/O error takes precedence" ASSERT=
 CHECK-CLOSED
 RESET-TEST ['] BAD-DESTINATION CATCH 0<> S" thrown invalid destination is propagated" ASSERT
 CHECK-CLOSED ;
: TEST-RETRY ( -- )
 RESET-TEST
 64 0 DO ['] SHORT CATCH ROM-SIZE-ERROR S" repeated size failure" ASSERT= CHECK-CLOSED LOOP
 EXACT CHECK-CLOSED
 DATA 8 EXPECTED 8 COMPARE 0= S" success after repeated failures" ASSERT ;
: TEST-ALL ( -- )
 TEST-SUCCESS TEST-SIZE-FAILURES TEST-IO-FAILURES TEST-RETRY
 ROMS-READY? FALSE S" raw reads do not publish ROM readiness" ASSERT=
 DEPTH 0 S" data stack" ASSERT=
 CHECKS @ . ." strict file checks, " FAILURES @ . ." failures" CR ;
TEST-ALL FAILURES @ [IF] -4613 THROW [THEN] BYE
