\ PC-8801mkIISR standard ROM metadata, empty storage and strict file reader.
\ MIT; see LICENSE. No file is opened by loading this module; ROMs are not patched.
BASE @ DECIMAL
VOCABULARY PC88-ROMS
ALSO PC88-ROMS DEFINITIONS

8 CONSTANT ROM-COUNT
6 CONSTANT ROM-MAIN-COUNT
0 CONSTANT ROM-N80
1 CONSTANT ROM-N88
2 CONSTANT ROM-EXT0
3 CONSTANT ROM-EXT1
4 CONSTANT ROM-EXT2
5 CONSTANT ROM-EXT3
6 CONSTANT ROM-KANJI1
7 CONSTANT ROM-SUB
-4610 CONSTANT ROM-INDEX-ERROR
-4612 CONSTANT ROM-SIZE-ERROR
-4614 CONSTANT ROM-PATH-ERROR
-4616 CONSTANT ROM-MODE-ERROR

0 CONSTANT ROM-MODE-N
1 CONSTANT ROM-MODE-V1S
2 CONSTANT ROM-MODE-V1H
3 CONSTANT ROM-MODE-V2
4 CONSTANT ROM-MODE-COUNT
VARIABLE SELECTED-ROM-MODE
ROM-MODE-V2 SELECTED-ROM-MODE !
: ROM-MODE? ( mode -- mode )
 DUP 0 ROM-MODE-COUNT WITHIN 0= IF ROM-MODE-ERROR THROW THEN ;
: ROM-MODE! ( mode -- ) ROM-MODE? SELECTED-ROM-MODE ! ;
: ROM-MODE@ ( -- mode ) SELECTED-ROM-MODE @ ;
: ROM-MODE-NAME ( mode -- c-addr u )
 ROM-MODE? CASE
  ROM-MODE-N OF S" n" ENDOF
  ROM-MODE-V1S OF S" v1s" ENDOF
  ROM-MODE-V1H OF S" v1h" ENDOF
  ROM-MODE-V2 OF S" v2" ENDOF
 ENDCASE ;

CREATE ROM-SIZES
32768 , 32768 , 8192 , 8192 , 8192 , 8192 , 131072 , 2048 ,
CREATE ROM-OFFSETS
0 , 32768 , 65536 , 73728 , 81920 , 90112 , 98304 , 229376 ,
231424 CONSTANT ROM-BYTES
CREATE ROM-STORAGE ROM-BYTES ALLOT
CREATE ROM-LOADED ROM-COUNT CELLS ALLOT

: ROM-INDEX? ( index -- index )
 DUP 0 ROM-COUNT WITHIN 0= IF ROM-INDEX-ERROR THROW THEN ;
: ROM-DEFAULT-DIR ( -- c-addr u ) S" roms" ;
: ROM-NAME ( index -- c-addr u ) \ relative to ROM-DEFAULT-DIR or --rom-dir
 ROM-INDEX? CASE
  ROM-N80 OF S" pc8801mk2sr/mk2sr_n80.rom" ENDOF
  ROM-N88 OF S" pc8801mk2sr/mk2sr_n88.rom" ENDOF
  ROM-EXT0 OF S" pc8801mk2sr/mk2sr_n88_0.rom" ENDOF
  ROM-EXT1 OF S" pc8801mk2sr/n88_1.rom" ENDOF
  ROM-EXT2 OF S" pc8801mk2sr/n88_2.rom" ENDOF
  ROM-EXT3 OF S" pc8801mk2sr/n88_3.rom" ENDOF
  ROM-KANJI1 OF S" pc8801mk2sr/kanji1.rom" ENDOF
  ROM-SUB OF S" pc80s31/disk.rom" ENDOF
 ENDCASE ;
: ROM-SIZE ( index -- bytes ) ROM-INDEX? CELLS ROM-SIZES + @ ;
: ROM-BUFFER ( index -- addr ) ROM-INDEX? CELLS ROM-OFFSETS + @ ROM-STORAGE + ;
\ Mode selection is metadata, not a CPU mapping or a readiness check. The ROM
\ reset/load operations preserve it, as the selected machine configuration.
: ROM-BASIC-INDEX ( -- index ) ROM-MODE@ ROM-MODE-N = IF ROM-N80 ELSE ROM-N88 THEN ;
: ROM-BASIC-BUFFER ( -- addr ) ROM-BASIC-INDEX ROM-BUFFER ;
: ROM-READY-ADDR ( index -- addr ) ROM-INDEX? CELLS ROM-LOADED + ;
: ROM-READY? ( index -- flag ) ROM-READY-ADDR @ 0<> ;
: ROMS-READY? ( -- flag ) TRUE ROM-COUNT 0 DO I ROM-READY? AND LOOP ;
: ROM-RESET ( -- )
 ROM-STORAGE ROM-BYTES ERASE ROM-LOADED ROM-COUNT CELLS ERASE ;

\ The defaults are the standard binary-file interface. Tests may inject partial
\ reads and failures without relying on host-specific devices or real ROMs.
DEFER ROM-FILE-OPEN   \ ( c-addr u fam -- fid ior )
DEFER ROM-FILE-SIZE   \ ( fid -- ud ior )
DEFER ROM-FILE-READ   \ ( addr bytes fid -- actual ior )
DEFER ROM-FILE-CLOSE  \ ( fid -- ior )
' OPEN-FILE IS ROM-FILE-OPEN
' FILE-SIZE IS ROM-FILE-SIZE
' READ-FILE IS ROM-FILE-READ
' CLOSE-FILE IS ROM-FILE-CLOSE
CREATE ROM-READ-EXTRA 1 ALLOT

: ROM-CHECK-SIZE { expected fid -- }
 fid ROM-FILE-SIZE THROW 0<> SWAP expected <> OR
 IF ROM-SIZE-ERROR THROW THEN ;
: ROM-READ-CONTENTS { destination expected fid | offset actual -- }
 expected fid ROM-CHECK-SIZE
 0 TO offset
 BEGIN offset expected < WHILE
  destination offset + expected offset - fid ROM-FILE-READ THROW TO actual
  actual 0= IF ROM-SIZE-ERROR THROW THEN
  offset actual + TO offset
 REPEAT
 \ Detect data appended after the initial size check without writing beyond dest.
 ROM-READ-EXTRA 1 fid ROM-FILE-READ THROW 0<>
 IF ROM-SIZE-ERROR THROW THEN
 expected fid ROM-CHECK-SIZE ;
: ROM-READ-EXACT { path length destination expected | fid failure close-error -- }
 expected 0< IF -24 THROW THEN
 path length R/O BIN ROM-FILE-OPEN THROW TO fid
 destination expected fid ['] ROM-READ-CONTENTS CATCH TO failure
 failure IF DROP 2DROP THEN \ CATCH restores the three arguments on failure.
 fid ROM-FILE-CLOSE TO close-error
 failure THROW close-error THROW ;

\ Temporary path bytes remain valid until the next ROM-PATH call. Empty root
\ means the current directory; otherwise add one separator unless one exists.
\ The application limit is 1024 bytes, with no embedded NUL and no fallback.
1024 CONSTANT ROM-PATH-CAPACITY
CREATE ROM-PATH-BUFFER ROM-PATH-CAPACITY ALLOT
: ROM-PATH { root length index | name name-length separator total -- c-addr u }
 length 0< IF -24 THROW THEN
 length ROM-PATH-CAPACITY > IF ROM-PATH-ERROR THROW THEN
 index ROM-NAME TO name-length TO name
 length 0 ?DO root I + C@ 0= IF ROM-PATH-ERROR THROW THEN LOOP
 0 TO separator
 length IF
  root length 1- + C@ DUP [CHAR] / = SWAP [CHAR] \ = OR 0=
  IF 1 TO separator THEN
 THEN
 length separator + name-length + TO total
 total ROM-PATH-CAPACITY > IF ROM-PATH-ERROR THROW THEN
 root ROM-PATH-BUFFER length MOVE
 separator IF [CHAR] / ROM-PATH-BUFFER length + C! THEN
 name ROM-PATH-BUFFER length separator + + name-length MOVE
 ROM-PATH-BUFFER total ;

: ROM-INVALIDATE ( index -- )
 DUP ROM-BUFFER OVER ROM-SIZE ERASE FALSE SWAP ROM-READY-ADDR ! ;
: ROM-READ-ONE { root length index -- }
 root length index ROM-PATH index ROM-BUFFER index ROM-SIZE ROM-READ-EXACT ;
: ROM-LOAD-ONE { root length index | failure -- }
 index ROM-INDEX? DROP
 index ROM-INVALIDATE
 root length index ['] ROM-READ-ONE CATCH TO failure
 failure IF DROP 2DROP index ROM-INVALIDATE failure THROW THEN
 TRUE index ROM-READY-ADDR ! ;

\ The six main ROMs are one transaction. A failed reload invalidates and erases
\ the entire main set, including previously loaded banks. Kanji/sub ROMs are not
\ loaded here. Full-machine readiness remains false until all eight are ready.
: ROM-MAIN-RESET ( -- ) ROM-MAIN-COUNT 0 DO I ROM-INVALIDATE LOOP ;
: ROM-MAIN-READY? ( -- flag ) TRUE ROM-MAIN-COUNT 0 DO I ROM-READY? AND LOOP ;
: ROM-READ-MAIN { root length -- }
 ROM-MAIN-COUNT 0 DO root length I ROM-LOAD-ONE LOOP ;
: ROM-LOAD-MAIN { root length | failure -- }
 ROM-MAIN-RESET
 root length ['] ROM-READ-MAIN CATCH TO failure
 failure IF 2DROP ROM-MAIN-RESET failure THROW THEN ;

\ All eight standard images are a single machine-ROM transaction. No machine
\ may boot from a partly loaded set, including a failed reload of a valid set.
\ The configured BASIC mode is preserved on success and failure.
: ROM-READ-SET { root length -- }
 root length ROM-LOAD-MAIN
 root length ROM-KANJI1 ROM-LOAD-ONE
 root length ROM-SUB ROM-LOAD-ONE ;
: ROM-LOAD-SET { root length | failure -- }
 ROM-RESET
 root length ['] ROM-READ-SET CATCH TO failure
 failure IF 2DROP ROM-RESET failure THROW THEN ;

ROM-RESET
PREVIOUS DEFINITIONS
BASE !
