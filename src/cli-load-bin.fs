\ Load a binary only into RAM visible through the current MAIN mapping. New MIT code.
[UNDEFINED] PC88-CLI [IF] INCLUDE ./cli.fs [THEN]
[UNDEFINED] PC88-MEMORY [IF] INCLUDE ./memory.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-CLI-LOAD-BIN
ALSO Z80 ALSO PC88-CPU ALSO PC88-CLI ALSO PC88-MEMORY ALSO PC88-CLI-LOAD-BIN DEFINITIONS

-9396 CONSTANT CLI-BIN-LENGTH-ERROR
-9397 CONSTANT CLI-BIN-RANGE-ERROR
-9398 CONSTANT CLI-BIN-TARGET-ERROR
1024 CONSTANT CLI-BIN-PATH-CAPACITY
CREATE CLI-BIN-EXTRA 1 ALLOT

: CLI-BIN-CHECK-PATH { path length -- }
 length 0= length 0< OR length CLI-BIN-PATH-CAPACITY > OR IF CLI-PATH-ERROR THROW THEN
 length 0 ?DO path I + C@ 0= IF CLI-PATH-ERROR THROW THEN LOOP ;
: CLI-BIN-FILE-SIZE { fid | low high -- bytes }
 fid FILE-SIZE THROW TO high TO low
 high IF CLI-BIN-LENGTH-ERROR THROW THEN
 low 0= IF CLI-BIN-LENGTH-ERROR THROW THEN
 low ;
: CLI-BIN-RAM-PAGE? { page | virtual read-host write-host -- flag }
 page 8 LSHIFT TO virtual
 page CELLS READ-PAGES + @ virtual + TO read-host
 page CELLS WRITE-PAGES + @ virtual + TO write-host
 read-host write-host =
 read-host MAIN-RAM - 0 65281 WITHIN AND ;
: CLI-BIN-CHECK-RANGE { address bytes | first last -- }
 address 0 $10000 WITHIN 0= bytes 0= OR IF CLI-BIN-RANGE-ERROR THROW THEN
 bytes $10000 address - > IF CLI-BIN-RANGE-ERROR THROW THEN
 ACTIVE-CPU @ MAIN-CPU <> IF CLI-BIN-TARGET-ERROR THROW THEN
 address 8 RSHIFT TO first address bytes + 1- 8 RSHIFT TO last
 last first - 1+ 0 DO
  first I + CLI-BIN-RAM-PAGE? 0= IF CLI-BIN-TARGET-ERROR THROW THEN
 LOOP ;
: (CLI-BIN-READ-FILE) { data bytes fid | offset actual -- }
 0 TO offset
 BEGIN offset bytes < WHILE
  data offset + bytes offset - fid READ-FILE THROW TO actual
  actual 0= IF CLI-BIN-LENGTH-ERROR THROW THEN
  offset actual + TO offset
 REPEAT
 CLI-BIN-EXTRA 1 fid READ-FILE THROW 0<> IF CLI-BIN-LENGTH-ERROR THROW THEN
 fid CLI-BIN-FILE-SIZE bytes <> IF CLI-BIN-LENGTH-ERROR THROW THEN ;
: (CLI-BIN-ALLOCATE) ( bytes -- buffer ) ALLOCATE THROW ;
: CLI-BIN-COPY { source address bytes | page offset chunk destination -- }
 BEGIN bytes WHILE
  address 8 RSHIFT TO page address 255 AND TO offset
  256 offset - bytes MIN TO chunk
  page CELLS WRITE-PAGES + @ address + TO destination
  source destination chunk MOVE
  source chunk + TO source address chunk + TO address bytes chunk - TO bytes
 REPEAT ;
: CLI-BIN-LOAD { path path-length address | fid bytes buffer failure close-error -- }
 path path-length CLI-BIN-CHECK-PATH
 path path-length R/O BIN OPEN-FILE THROW TO fid
 fid ['] CLI-BIN-FILE-SIZE CATCH TO failure
 failure IF DROP fid CLOSE-FILE DROP failure THROW THEN
 TO bytes
 address bytes ['] CLI-BIN-CHECK-RANGE CATCH TO failure
 failure IF 2DROP fid CLOSE-FILE DROP failure THROW THEN
 bytes ['] (CLI-BIN-ALLOCATE) CATCH TO failure
 failure IF DROP fid CLOSE-FILE DROP failure THROW THEN
 TO buffer
 buffer bytes fid ['] (CLI-BIN-READ-FILE) CATCH TO failure
 failure IF
  2DROP DROP buffer FREE DROP fid CLOSE-FILE DROP failure THROW
 THEN
 fid CLOSE-FILE TO close-error
 close-error IF buffer FREE DROP close-error THROW THEN
 buffer address bytes CLI-BIN-COPY
 buffer FREE THROW ;
: CLI-APPLY-BINARY ( -- )
 CLI-LOAD-BIN CLI-LOAD-BIN# @ CLI-LOAD-ADDRESS @ CLI-BIN-LOAD ;

PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
