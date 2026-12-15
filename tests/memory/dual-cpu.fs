INCLUDE ./../../src/io.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-IO ALSO PC88-TEST DEFINITIONS DECIMAL

CREATE SUB-READ-SNAPSHOT 256 CELLS ALLOT
CREATE SUB-WRITE-SNAPSHOT 256 CELLS ALLOT
CREATE SUB-RAM-SNAPSHOT 65536 ALLOT
CREATE MAIN-CONTEXT-SNAPSHOT /CPU ALLOT
CREATE SUB-CONTEXT-SNAPSHOT /CPU ALLOT
CREATE SUB-DELTAS 20 , 21 , 21 , 21 , 16 ,
CREATE SUB-PCS $9002 , $9004 , $9007 , $900A , $9000 ,
CREATE SUB-PROGRAM $DB C, $23 C, $D3 C, $24 C, $3A C, 0 C, $10 C,
 $32 C, 1 C, $10 C, $C3 C, 0 C, $90 C,
VARIABLE SUB-PHASE VARIABLE SUB-EXPECTED-CYCLES
VARIABLE MAIN-SENT VARIABLE SUB-SENT
: MAIN-WAIT ( address -- ) DROP 1 CYCLES +! ;
: SUB-WAIT ( address -- ) DROP 2 CYCLES +! ;
: MAIN-INPUT ( port -- byte ) DROP 3 CYCLES +! $11 ;
: SUB-INPUT ( port -- byte ) DROP 5 CYCLES +! $22 ;
: MAIN-OUTPUT ( byte port -- ) DROP MAIN-SENT ! 4 CYCLES +! ;
: SUB-OUTPUT ( byte port -- ) DROP SUB-SENT ! 6 CYCLES +! ;
: STEP ( context -- ) DUP CPU-SELECT CYCLES @ 1+ SWAP CPU-RUN ;
: SUB-HOOKS ( -- )
 SUB-CPU CPU-SELECT $9000 R.PC ! $E000 R.SP !
 ['] SUB-WAIT CONTEND-XT ! CONTEND-PAGES 256 1 FILL CPU-FLUSH
 0 SUB-PHASE ! 0 SUB-EXPECTED-CYCLES ! ;
: PREPARE ( -- )
 ROM-RESET ROM-COUNT 0 DO I ROM-BUFFER I ROM-SIZE I $20 + FILL TRUE I ROM-READY-ADDR ! LOOP
 ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 SUB-RAM 65536 $6A FILL SUB-RAM SUB-CPU CPU-INIT
 \ IN A,(23); OUT (24),A; LD A,(1000); LD (1001),A; JP 9000.
 SUB-PROGRAM SUB-RAM $9000 + 13 MOVE
 0 SUB-RAM $1001 + C!
 SUB-RAM SUB-RAM-SNAPSHOT 65536 MOVE
 READ-PAGES SUB-READ-SNAPSHOT 256 CELLS MOVE
 WRITE-PAGES SUB-WRITE-SNAPSHOT 256 CELLS MOVE
 256 0 DO
  READ-PAGES I CELLS + @ SUB-RAM S" initial sub read identity page" CHECK
  WRITE-PAGES I CELLS + @ SUB-RAM S" initial sub write identity page" CHECK
 LOOP
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 ['] MAIN-INPUT $23 MAIN-IN! ['] SUB-INPUT $23 SUB-IN!
 ['] MAIN-OUTPUT $24 MAIN-OUT! ['] SUB-OUTPUT $24 SUB-OUT!
 SUB-HOOKS MAIN-CPU CPU-SELECT
 ['] MAIN-WAIT CONTEND-XT ! CONTEND-PAGES 256 1 FILL CPU-FLUSH ;
: CHECK-SUB ( -- )
 READ-PAGES 256 CELLS SUB-READ-SNAPSHOT 256 CELLS COMPARE 0 S" complete sub read table unchanged" CHECK
 WRITE-PAGES 256 CELLS SUB-WRITE-SNAPSHOT 256 CELLS COMPARE 0 S" complete sub write table unchanged" CHECK
 SUB-RAM 65536 SUB-RAM-SNAPSHOT 65536 COMPARE 0 S" complete sub RAM unchanged by main or sub loop" CHECK
 CONTEND-XT @ ['] SUB-WAIT S" sub wait callback independent" CHECK
 PORT-IN-XT @ ['] SUB-PORT-IN S" sub IN callback independent" CHECK
 PORT-OUT-XT @ ['] SUB-PORT-OUT S" sub OUT callback independent" CHECK
 R.SP @ $E000 S" sub SP independent" CHECK ;
: INTERLEAVE ( -- )
 CPU-FLUSH MAIN-CPU MAIN-CONTEXT-SNAPSHOT /CPU MOVE
 SUB-CPU STEP
 SUB-PHASE @ CELLS SUB-DELTAS + @ SUB-EXPECTED-CYCLES +!
 CYCLES @ SUB-EXPECTED-CYCLES @ S" exact sub T states with memory and port waits" CHECK
 R.PC @ SUB-PHASE @ CELLS SUB-PCS + @ S" sub instruction progression" CHECK
 SUB-PHASE @ 0= IF R.A @ $22 S" sub IN result" CHECK THEN
 SUB-PHASE @ 1 = IF SUB-SENT @ $22 S" sub OUT result" CHECK THEN
 SUB-PHASE @ 2 = IF R.A @ $6A S" sub real memory load" CHECK THEN
 SUB-PHASE @ 3 = IF
  $6A SUB-RAM-SNAPSHOT $1001 + C!
  SUB-RAM $1001 + C@ $6A S" sub real memory store" CHECK
 THEN
 CHECK-SUB
 MAIN-CPU /CPU MAIN-CONTEXT-SNAPSHOT /CPU COMPARE 0 S" complete main context unchanged by sub execution" CHECK
 SUB-PHASE @ 1+ 5 MOD SUB-PHASE ! ;
: MAIN-OPERAND ( opcode operand -- )
 { opcode operand -- }
 MAIN-CPU CPU-SELECT $9000 R.PC !
 opcode MAIN-RAM $9000 + C!
 operand 255 AND MAIN-RAM $9001 + C!
 operand 8 RSHIFT MAIN-RAM $9002 + C! ;
: M-READ ( address -- byte )
 $3A SWAP MAIN-OPERAND CYCLES @ { before -- }
 MAIN-CPU STEP CYCLES @ before - 17 S" main load memory wait timing" CHECK
 R.A @ { value -- } INTERLEAVE value ;
: M-WRITE ( byte address -- )
 $32 SWAP MAIN-OPERAND R.A ! CYCLES @ { before -- }
 MAIN-CPU STEP CYCLES @ before - 17 S" main store memory wait timing" CHECK INTERLEAVE ;
: M-OUT ( byte port -- )
 $D3 SWAP MAIN-OPERAND R.A ! CYCLES @ { before -- }
 MAIN-CPU STEP CYCLES @ before - 13 S" main memory port wait timing" CHECK INTERLEAVE ;

: TEST-BANKS ( -- )
 PREPARE
 $1000 M-READ $21 S" main reads artificial BASIC ROM" CHECK
 $77 $1000 M-WRITE MAIN-RAM $1000 + C@ $77 S" real store reaches ROM backing RAM" CHECK
 $1000 M-READ $21 S" main backing store leaves ROM visible" CHECK
 $33 $31 M-OUT $1000 M-READ $77 S" real OUT31 reveals backing RAM" CHECK
 $31 $31 M-OUT $10 $70 M-OUT
 $8000 M-READ $77 S" window reads physical main RAM" CHECK
 $88 $8001 M-WRITE MAIN-RAM $1001 + C@ $88 S" window store reaches main backing" CHECK
 0 $71 M-OUT $6000 M-READ $22 S" extended ROM bank zero" CHECK
 $81 $32 M-OUT $6000 M-READ $23 S" extended ROM bank one" CHECK
 $80 $32 M-OUT $55 $F000 M-WRITE TEXT-RAM C@ $55 S" real store reaches Text RAM" CHECK
 $90 $32 M-OUT $66 $F000 M-WRITE MAIN-RAM $F000 + C@ $66 S" TMODE reveals underlying main RAM" CHECK
 $F0 $70 M-OUT $80 $32 M-OUT
 $F000 M-READ $55 S" direct CPU read sees Text RAM" CHECK
 $8000 M-READ $66 S" window bypasses Text RAM mapping" CHECK
 0 $5D M-OUT $99 $C000 M-WRITE $C000 M-READ $99 S" real GVRAM plane access" CHECK
 GRAPHICS-RAM /GVRAM-PLANE + C@ $99 S" only red plane selected" CHECK
 TEXT-RAM C@ $55 S" GVRAM access preserves Text RAM" CHECK
 MAIN-RAM $F000 + C@ $66 S" GVRAM access preserves main RAM" CHECK
 0 $5F M-OUT $F000 M-READ $55 S" main bank restores Text RAM" CHECK ;

: TEST-IO-WAITS ( -- )
 $DB $23 MAIN-OPERAND CYCLES @ { before -- }
 MAIN-CPU STEP R.A @ $11 S" main real IN independent result" CHECK
 CYCLES @ before - 16 S" main IN memory plus port waits" CHECK INTERLEAVE
 $D3 $24 MAIN-OPERAND $44 R.A ! CYCLES @ TO before
 MAIN-CPU STEP MAIN-SENT @ $44 S" main real OUT independent value" CHECK
 CYCLES @ before - 17 S" main OUT memory plus port waits" CHECK INTERLEAVE ;

: TEST-RESET ( -- )
 SUB-CPU CPU-SELECT CPU-FLUSH SUB-CPU SUB-CONTEXT-SNAPSHOT /CPU MOVE
 MAIN-MEMORY-INIT
 SUB-CPU /CPU SUB-CONTEXT-SNAPSHOT /CPU COMPARE 0 S" main reset preserves complete sub context" CHECK
 PORT-IN-XT @ ['] NO-PORT-IN S" main reset detaches I/O" CHECK
 CONTEND-XT @ ['] NO-CONTEND S" main reset clears only main wait hook" CHECK
 MAIN-IO-ATTACH
 $DB $23 MAIN-OPERAND MAIN-CPU STEP
 R.A @ $11 S" main reattach uses retained custom handler" CHECK
 CYCLES @ 14 S" main reset removed memory waits but keeps handler wait" CHECK
 INTERLEAVE
 MAIN-CPU CPU-SELECT CPU-FLUSH MAIN-CPU MAIN-CONTEXT-SNAPSHOT /CPU MOVE
 SUB-RAM SUB-CPU CPU-INIT
 MAIN-CPU /CPU MAIN-CONTEXT-SNAPSHOT /CPU COMPARE 0 S" sub reset preserves complete main context" CHECK
 PORT-IN-XT @ ['] NO-PORT-IN S" sub reset detaches I/O" CHECK
 SUB-IO-ATTACH SUB-HOOKS
 INTERLEAVE ;

TEST-BANKS TEST-IO-WAITS TEST-RESET TEST-END BYE
