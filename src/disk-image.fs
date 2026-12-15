\ ZIP container metadata for disk images. New code under MIT; see LICENSE.
\ Sigma's public ZIP API is the runtime host/container service, not a native
\ CPU/FDC emulator. API/source baseline: Forth Sigma 0.15.3, fixed revision
\ 1ebef4af1f6ae4713af9ce15a7d7a2860543969a, src/extension/zip.fs (MIT).
REQUIRE-EXTENSION
[UNDEFINED] PC88-D88 [IF] INCLUDE ./d88.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-DISK-IMAGE
ALSO EXTENSION ALSO PC88-D88 ALSO PC88-DISK-IMAGE DEFINITIONS

-4650 CONSTANT DISK-ZIP-STATE-ERROR
-4651 CONSTANT DISK-ZIP-LIMIT-ERROR
-4652 CONSTANT DISK-ZIP-INDEX-ERROR
-4653 CONSTANT DISK-ZIP-NOT-FOUND
-4654 CONSTANT DISK-ZIP-AMBIGUOUS
-4655 CONSTANT DISK-ZIP-DATA-ERROR
8388608 CONSTANT DISK-ZIP-DEFAULT-LIMIT
0 CONSTANT DISK-ZIP>MARK
1 CELLS CONSTANT DISK-ZIP>ARCHIVE-LIMIT
2 CELLS CONSTANT DISK-ZIP>ENTRY-LIMIT
3 CELLS CONSTANT DISK-ZIP>HANDLE
4 CELLS CONSTANT DISK-ZIP>TABLE
5 CELLS CONSTANT DISK-ZIP>COUNT
6 CELLS CONSTANT DISK-ZIP>DATA
7 CELLS CONSTANT DISK-ZIP>DATA-SIZE
8 CELLS CONSTANT DISK-ZIP>LOADED
9 CELLS CONSTANT DISK-ZIP>SELECTED
10 CELLS CONSTANT DISK-ZIP>BUNDLE
DISK-ZIP>BUNDLE D88-BUNDLE-BYTES + CONSTANT DISK-ZIP>IMAGE
DISK-ZIP>IMAGE D88-CONTEXT-BYTES + CONSTANT DISK-ZIP-CONTEXT-BYTES

: DISK-ZIP-REQUIRE ( context -- context )
 DUP DISK-ZIP>MARK + @ OVER <> IF DISK-ZIP-STATE-ERROR THROW THEN ;
: DISK-ZIP-OPEN? ( context -- flag ) DISK-ZIP-REQUIRE DISK-ZIP>HANDLE + @ 0<> ;
: DISK-ZIP-REQUIRE-OPEN ( context -- context )
 DISK-ZIP-REQUIRE DUP DISK-ZIP-OPEN? 0= IF DISK-ZIP-STATE-ERROR THROW THEN ;
: DISK-ZIP-INIT { context -- }
 context DISK-ZIP>MARK + @ context = IF
  context DISK-ZIP>HANDLE + @ context DISK-ZIP>TABLE + @ OR
  context DISK-ZIP>DATA + @ OR IF DISK-ZIP-STATE-ERROR THROW THEN
 THEN
 context DISK-ZIP-CONTEXT-BYTES ERASE context context DISK-ZIP>MARK + !
 DISK-ZIP-DEFAULT-LIMIT context DISK-ZIP>ARCHIVE-LIMIT + !
 DISK-ZIP-DEFAULT-LIMIT context DISK-ZIP>ENTRY-LIMIT + !
 -1 context DISK-ZIP>SELECTED + ! ;
: DISK-ZIP-LIMITS! { archive entry context -- }
 context DISK-ZIP-REQUIRE DROP
 context DISK-ZIP-OPEN? IF DISK-ZIP-STATE-ERROR THROW THEN
 archive 22 < entry 688 < OR archive $FFFFFFFE > OR entry $FFFFFFFE > OR
 IF DISK-ZIP-LIMIT-ERROR THROW THEN
 archive context DISK-ZIP>ARCHIVE-LIMIT + ! entry context DISK-ZIP>ENTRY-LIMIT + ! ;
: DISK-ZIP-LIMITS@ ( context -- archive entry )
 DISK-ZIP-REQUIRE DUP DISK-ZIP>ARCHIVE-LIMIT + @ SWAP DISK-ZIP>ENTRY-LIMIT + @ ;
: DISK-ZIP-FREE-FIELD ( field -- ior )
 DUP @ SWAP 0 SWAP ! ?DUP IF FREE ELSE 0 THEN ;
: DISK-ZIP-RESET-VIEWS ( context -- )
 DUP DISK-ZIP>BUNDLE + D88-BUNDLE-RESET DISK-ZIP>IMAGE + D88-RESET ;
: DISK-ZIP-DISCARD-DATA { context -- }
 context DISK-ZIP-REQUIRE DROP
 context DISK-ZIP-RESET-VIEWS
 FALSE context DISK-ZIP>LOADED + ! -1 context DISK-ZIP>SELECTED + !
 0 context DISK-ZIP>DATA-SIZE + !
 context DISK-ZIP>DATA + DISK-ZIP-FREE-FIELD THROW ;
: DISK-ZIP-CLOSE { context | handle table-error data-error close-error -- }
 context DISK-ZIP-REQUIRE DROP
 context DISK-ZIP-RESET-VIEWS
 context DISK-ZIP>TABLE + DISK-ZIP-FREE-FIELD TO table-error
 context DISK-ZIP>DATA + DISK-ZIP-FREE-FIELD TO data-error
 0 context DISK-ZIP>COUNT + ! 0 context DISK-ZIP>DATA-SIZE + !
 FALSE context DISK-ZIP>LOADED + ! -1 context DISK-ZIP>SELECTED + !
 context DISK-ZIP>HANDLE + @ TO handle 0 context DISK-ZIP>HANDLE + !
 0 TO close-error handle IF handle ZIP-CLOSE TO close-error THEN
 table-error THROW data-error THROW close-error THROW ;

\ ZIP-SIZE is an untrusted claim. The archive itself is bounded before ZIP-OPEN
\ because that public word allocates its directory internally. This assumes a
\ stable file during preflight/open/read; it is not a defense against concurrent
\ external replacement. Both limits are resource policy, not D88 format limits.
: DISK-ZIP-CHECK-SIZE { fid limit -- bytes }
 fid FILE-SIZE THROW 0<> IF DROP DISK-ZIP-LIMIT-ERROR THROW THEN
 DUP 22 < OVER limit > OR IF DISK-ZIP-LIMIT-ERROR THROW THEN ;
: DISK-ZIP-CHECK-ARCHIVE { path length limit | fid failure size close-error -- }
 path length R/O BIN OPEN-FILE THROW TO fid
 fid limit ['] DISK-ZIP-CHECK-SIZE CATCH TO failure
 failure IF 2DROP ELSE TO size THEN
 fid CLOSE-FILE TO close-error failure THROW close-error THROW ;
: DISK-ZIP-CANDIDATE? { name length -- flag }
 length 4 < IF FALSE EXIT THEN
 name length 4 - + { suffix -- }
 suffix C@ [CHAR] . = suffix 1+ C@ 32 OR [CHAR] d = AND
 suffix 2 + C@ [CHAR] 8 = AND suffix 3 + C@ [CHAR] 8 = AND ;
: DISK-ZIP-OPEN-BODY { path length context | handle entries table count -- }
 path length context DISK-ZIP>ARCHIVE-LIMIT + @ DISK-ZIP-CHECK-ARCHIVE
 path length ZIP-OPEN THROW TO handle handle context DISK-ZIP>HANDLE + !
 handle ZIP-COUNT TO entries 0 TO count
 entries IF
  entries CELLS ALLOCATE THROW TO table table context DISK-ZIP>TABLE + !
  entries 0 DO
   I handle ZIP-NAME DISK-ZIP-CANDIDATE? IF
    I table count CELLS + ! count 1+ TO count
   THEN
  LOOP
 THEN count context DISK-ZIP>COUNT + ! ;
: DISK-ZIP-OPEN { path length context | failure cleanup-error -- }
 context DISK-ZIP-REQUIRE DROP
 context DISK-ZIP-OPEN? IF DISK-ZIP-STATE-ERROR THROW THEN
 path length context ['] DISK-ZIP-OPEN-BODY CATCH TO failure
 failure IF
  DROP 2DROP context ['] DISK-ZIP-CLOSE CATCH TO cleanup-error
  cleanup-error IF DROP THEN failure THROW
 THEN ;
: DISK-ZIP-COUNT ( context -- count ) DISK-ZIP-REQUIRE-OPEN DISK-ZIP>COUNT + @ ;
: DISK-ZIP-ENTRY { index context -- entry }
 context DISK-ZIP-REQUIRE-OPEN DROP
 index 0 context DISK-ZIP-COUNT WITHIN 0= IF DISK-ZIP-INDEX-ERROR THROW THEN
 context DISK-ZIP>TABLE + @ index CELLS + @ ;
: DISK-ZIP-NAME { index context -- c-addr u }
 index context DISK-ZIP-ENTRY context DISK-ZIP>HANDLE + @ ZIP-NAME ;
: DISK-ZIP-SIZE { index context -- bytes }
 index context DISK-ZIP-ENTRY context DISK-ZIP>HANDLE + @ ZIP-SIZE ;

\ Entry names match exactly as full ZIP names, while candidate extensions alone
\ are case-insensitive. Duplicate full names must not silently pick the first.
\ Empty selection is automatic only when exactly one candidate exists.
: DISK-ZIP-CHOOSE { name length context | candidates matches chosen -- index }
 context DISK-ZIP-COUNT TO candidates
 length 0< IF -24 THROW THEN
 length 0= IF
  candidates 0= IF DISK-ZIP-NOT-FOUND THROW THEN
  candidates 1 <> IF DISK-ZIP-AMBIGUOUS THROW THEN 0 EXIT
 THEN
 0 TO matches
 candidates 0 ?DO
  I context DISK-ZIP-NAME name length COMPARE 0= IF
   I TO chosen matches 1+ TO matches
  THEN
 LOOP
 matches 0= IF DISK-ZIP-NOT-FOUND THROW THEN
 matches 1 <> IF DISK-ZIP-AMBIGUOUS THROW THEN chosen ;
: DISK-ZIP-READ-BODY { index context | entry size data actual -- }
 index context DISK-ZIP-ENTRY TO entry
 index context DISK-ZIP-SIZE TO size
 size context DISK-ZIP>ENTRY-LIMIT + @ > IF DISK-ZIP-LIMIT-ERROR THROW THEN
 size 1 MAX ALLOCATE THROW TO data data context DISK-ZIP>DATA + !
 data size entry context DISK-ZIP>HANDLE + @ ZIP-READ THROW TO actual
 actual size <> IF DISK-ZIP-DATA-ERROR THROW THEN
 actual context DISK-ZIP>DATA-SIZE + ! index context DISK-ZIP>SELECTED + !
 TRUE context DISK-ZIP>LOADED + ! ;
\ A new read invalidates all borrowed bytes from the previous read, even when
\ selection or reading fails. The archive and its candidate list remain open.
: DISK-ZIP-READ-INDEX { index context | failure -- }
 context DISK-ZIP-REQUIRE-OPEN DROP context DISK-ZIP-DISCARD-DATA
 index context ['] DISK-ZIP-READ-BODY CATCH TO failure
 failure IF 2DROP context DISK-ZIP-DISCARD-DATA failure THROW THEN ;
: DISK-ZIP-READ { name length context | index -- }
 context DISK-ZIP-REQUIRE-OPEN DROP context DISK-ZIP-DISCARD-DATA
 name length context DISK-ZIP-CHOOSE TO index index context DISK-ZIP-READ-INDEX ;
: DISK-ZIP-LOADED? ( context -- flag ) DISK-ZIP-REQUIRE DISK-ZIP>LOADED + @ 0<> ;
: DISK-ZIP-REQUIRE-DATA ( context -- context )
 DISK-ZIP-REQUIRE-OPEN DUP DISK-ZIP-LOADED? 0= IF DISK-ZIP-STATE-ERROR THROW THEN ;
: DISK-ZIP-DATA ( context -- addr bytes )
 DISK-ZIP-REQUIRE-DATA DUP DISK-ZIP>DATA + @ SWAP DISK-ZIP>DATA-SIZE + @ ;
: DISK-ZIP-SELECTED-INDEX ( context -- index )
 DISK-ZIP-REQUIRE-DATA DISK-ZIP>SELECTED + @ ;

\ Views live inside the caller-owned ZIP context. Never free or initialize them
\ independently. All borrowed addresses expire on read/discard/close/failure.
: DISK-ZIP-BUNDLE ( context -- bundle )
 DISK-ZIP-REQUIRE-DATA DISK-ZIP>BUNDLE + D88-REQUIRE-BUNDLE ;
: DISK-ZIP-IMAGE ( context -- image-context )
 DISK-ZIP-REQUIRE-DATA DISK-ZIP>IMAGE + D88-REQUIRE-HEADER ;
: DISK-ZIP-PARSE-BODY { context -- }
 context DISK-ZIP-DATA context DISK-ZIP>BUNDLE + D88-PARSE-BUNDLE ;
: DISK-ZIP-PARSE-BUNDLE { context | failure -- }
 context DISK-ZIP-REQUIRE-DATA DROP context DISK-ZIP-RESET-VIEWS
 context ['] DISK-ZIP-PARSE-BODY CATCH TO failure
 failure IF DROP context DISK-ZIP-DISCARD-DATA failure THROW THEN ;
: DISK-ZIP-SELECT-BODY { index context -- }
 index context DISK-ZIP-BUNDLE context DISK-ZIP>IMAGE + D88-SELECT-IMAGE ;
: DISK-ZIP-SELECT-IMAGE { index context | failure -- }
 context DISK-ZIP-REQUIRE-DATA DROP context DISK-ZIP>IMAGE + D88-RESET
 index context ['] DISK-ZIP-SELECT-BODY CATCH TO failure
 failure IF 2DROP context DISK-ZIP-DISCARD-DATA failure THROW THEN ;
: DISK-ZIP-SECTORS-BODY ( context -- ) DISK-ZIP-IMAGE D88-VALIDATE-SECTORS ;
: DISK-ZIP-VALIDATE-SECTORS { context | failure -- }
 context DISK-ZIP-REQUIRE-DATA DROP
 context ['] DISK-ZIP-SECTORS-BODY CATCH TO failure
 failure IF DROP context DISK-ZIP-DISCARD-DATA failure THROW THEN ;
\ Every bundle header is checked; sector validation stays an explicit operation.
: DISK-ZIP-LOAD { name length image-index context -- }
 name length context DISK-ZIP-READ context DISK-ZIP-PARSE-BUNDLE
 image-index context DISK-ZIP-SELECT-IMAGE ;
: DISK-ZIP-LOAD-INDEX { candidate image-index context -- }
 candidate context DISK-ZIP-READ-INDEX context DISK-ZIP-PARSE-BUNDLE
 image-index context DISK-ZIP-SELECT-IMAGE ;

PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
