INCLUDE ./../../src/fdc-board.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-FDC ALSO PC88-FDC-BOARD ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT

: FOREIGN-OUT ( value port -- ) 2DROP ;
: FRESH ( -- )
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT IO-RESET
 FDC-BOARD-INIT CORE FDC-INIT CORE FDC-BOARD-FDC! SUB-IO-ATTACH ;
: F8-OUT ( value port -- )
 SUB-OUT-HANDLERS $F8 CELLS + @ EXECUTE ;
: BYTE! ( byte address -- ) SUB-RAM + C! ;

: TEST-MOTOR-LATCH ( -- )
 FRESH FDC-BOARD-ATTACH
 $A5 $05F8 F8-OUT 1 FDC-BOARD-MOTOR@ S" F8 bit0 enables drive0 motor" CHECK
 $02 $F8 F8-OUT 2 FDC-BOARD-MOTOR@ S" F8 bit1 enables drive1 motor and clears bit0" CHECK
 $FF $12F8 F8-OUT 3 FDC-BOARD-MOTOR@ S" low port alias accepts both motor bits only" CHECK
 $FC $00F8 F8-OUT 0 FDC-BOARD-MOTOR@ S" clearing motor bits stops both motors" CHECK
 SUB-OUT-HANDLERS $F8 CELLS + @ ['] FOREIGN-OUT <> TRUE S" attach owns only SUB F8 OUT" CHECK
 MAIN-OUT-HANDLERS $F8 CELLS + @ 0 S" attach leaves MAIN F8 unmapped" CHECK
 FDC-BOARD-ATTACH FDC-BOARD-MOTOR@ 0 S" repeated attach preserves latch" CHECK
 IO-RESET SUB-IO-ATTACH FDC-BOARD-ATTACH
 SUB-OUT-HANDLERS $F8 CELLS + @ ['] FOREIGN-OUT <> TRUE S" explicit IO reset permits clean board reattach" CHECK
 FDC-BOARD-DETACH SUB-OUT-HANDLERS $F8 CELLS + @ 0 S" detach restores prior empty slot" CHECK ;

: TEST-REAL-OUT ( -- )
 FRESH FDC-BOARD-ATTACH
 $3E 0 BYTE! $03 1 BYTE! $D3 2 BYTE! $F8 3 BYTE! $76 4 BYTE!
 SUB-CPU CPU-SELECT TRUE IO-TRACE! 30 SUB-CPU CPU-RUN
 FDC-BOARD-MOTOR@ 3 S" real Z80 OUT F8 sets both motor latches" CHECK
 IO-TRACE-COUNT @ 1 S" real Z80 instruction dispatches one port write" CHECK
 0 IO-TRACE@ TRACE-PORT + @ $03F8 S" real Z80 OUT preserves full port address" CHECK
 0 IO-TRACE@ TRACE-HANDLED + @ -1 S" F8 motor output is handled" CHECK
 SUB-CPU CPU-SELECT HALTED @ 1 S" diagnostic Z80 program reaches HALT" CHECK
 FDC-BOARD-DETACH ;

: TEST-OWNER-AND-RESET ( -- )
 FRESH ['] FOREIGN-OUT $F8 SUB-OUT! ['] FDC-BOARD-ATTACH CATCH
 FDC-BOARD-OWNER-ERROR S" foreign handler rejected" CHECK
 SUB-OUT-HANDLERS $F8 CELLS + @ ['] FOREIGN-OUT S" rejected attach preserves foreign handler" CHECK
 0 $F8 SUB-OUT! FDC-BOARD-ATTACH
 ['] FOREIGN-OUT $F8 SUB-OUT! FDC-BOARD-DETACH
 SUB-OUT-HANDLERS $F8 CELLS + @ ['] FOREIGN-OUT S" detach preserves replacement handler" CHECK
 0 $F8 SUB-OUT! FDC-BOARD-DETACH FDC-BOARD-INIT
 FDC-BOARD-MOTOR@ 0 S" explicit board reset clears motor latches" CHECK ;

TEST-MOTOR-LATCH TEST-REAL-OUT TEST-OWNER-AND-RESET TEST-END BYE
