INCLUDE ./../../src/disk-ppi-main.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-PPI ALSO PC88-IO ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-DISK-PPI-IO ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT CREATE LINK /DISK-PPI-LINK ALLOT
CREATE SAVED-LINK /DISK-PPI-LINK ALLOT CREATE SAVED-MAIN-PPI /PPI ALLOT CREATE SAVED-SUB-PPI /PPI ALLOT
CREATE SAVED-CPU /CPU ALLOT CREATE SAVED-RAM 65536 ALLOT
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH ;
: FRESH ( -- )
 ['] MACHINE SCHED-RESET
 $91 3 0 MAIN-CPU LINK DISK-PPI-WRITE $91 3 0 SUB-CPU LINK DISK-PPI-WRITE
 0 SCHED-RUN IO-TRACE-CLEAR TRUE IO-TRACE! ;
: PROGRAM { ram -- }
 $D3 ram C! $FD ram 1+ C! $DB ram 2 + C! $FC ram 3 + C! $76 ram 4 + C! ;
: REGISTERS { value context -- }
 context CPU-SELECT value R.A ! 0 R.PC ! 777 IO-CYCLE ! CPU-FLUSH ;
: AT-CYCLE { marker context -- } context CPU-SELECT marker CYCLES ! CPU-FLUSH ;
: CHECK-MAIL { port side value -- }
 port side LINK DISK-PPI-MAILBOX@ DROP value S" delivered source mailbox value" CHECK ;
: SNAPSHOT ( -- )
 LINK SAVED-LINK /DISK-PPI-LINK MOVE MAIN-PPI SAVED-MAIN-PPI /PPI MOVE SUB-PPI SAVED-SUB-PPI /PPI MOVE ;
: UNCHANGED ( -- )
 LINK /DISK-PPI-LINK SAVED-LINK /DISK-PPI-LINK COMPARE 0 S" rejected operation preserves link" CHECK
 MAIN-PPI /PPI SAVED-MAIN-PPI /PPI COMPARE 0 S" rejected operation preserves main PPI" CHECK
 SUB-PPI /PPI SAVED-SUB-PPI /PPI COMPARE 0 S" rejected operation preserves sub PPI" CHECK ;
: TEST-INSTRUCTIONS ( -- )
 FRESH MAIN-RAM PROGRAM SUB-RAM PROGRAM 11 MAIN-CPU REGISTERS 22 SUB-CPU REGISTERS
 SCHED-STEP
 MAIN-CPU CTX-BUS + @ 11 S" main real OUT completes eleven T" CHECK
 SUB-CPU CTX-BUS + @ 0 S" main OUT never advances sub CPU counter" CHECK
 E-COUNT @ 1 S" source write queues instead of changing peer synchronously" CHECK
 1 0 0 CHECK-MAIL
 0 IO-TRACE@ TRACE-CYCLES + @ 7 S" main OUT uses port start marker seven T" CHECK
 0 IO-TRACE@ TRACE-PORT + @ $0BFD S" main full16 port retains A high byte" CHECK
 0 IO-TRACE@ TRACE-CPU + @ MAIN-CPU S" trace source main" CHECK
 SCHED-STEP E-COUNT @ 0 S" both CPU arrival boundary delivers both outputs" CHECK
 1 0 11 CHECK-MAIL 1 1 22 CHECK-MAIL
 1 0 LINK DISK-PPI-TIMES@ 2750 S" application waits for shared CPU frontier" CHECK 1752 S" main occurrence uses rate3993600" CHECK
 1 1 LINK DISK-PPI-TIMES@ 2750 S" sub shares delivery frontier" CHECK 1750 S" sub occurrence uses rate4000000" CHECK
 1 IO-TRACE@ TRACE-CYCLES + @ 7 S" sub OUT marker seven T" CHECK
 1 IO-TRACE@ TRACE-PORT + @ $16FD S" sub full16 port alias" CHECK
 SCHED-STEP SUB-CPU CPU-SELECT R.A @ 11 S" sub real IN receives main B mailbox" CHECK
 IO-CYCLE @ 777 S" sub port I/O ignores poisoned memory I/O marker" CHECK
 2 IO-TRACE@ TRACE-CYCLES + @ 18 S" sub subsequent IN marker eighteen T" CHECK
 SCHED-STEP MAIN-CPU CPU-SELECT R.A @ 22 S" main real IN receives sub B mailbox" CHECK
 IO-CYCLE @ 777 S" main port I/O ignores memory I/O marker" CHECK
 3 IO-TRACE@ TRACE-CYCLES + @ 18 S" main subsequent IN marker eighteen T" CHECK
 MAIN-CPU CTX-BUS + @ 22 S" main cumulative cycles independent" CHECK
 SUB-CPU CTX-BUS + @ 22 S" sub cumulative cycles independent" CHECK
 LINK DPL>ORIGIN + @ 0 S" real I/O releases origin scope" CHECK ;
: SENTINEL-IN ( port -- byte ) DROP 66 ;
: SENTINEL-OUT ( byte port -- ) 2DROP ;
: TEST-ALL-PORTS ( -- )
 FRESH
 ['] SENTINEL-IN $FB MAIN-IN! ['] SENTINEL-IN $FB SUB-IN!
 ['] SENTINEL-OUT $FB MAIN-OUT! ['] SENTINEL-OUT $FB SUB-OUT!
 LINK DISK-PPI-ATTACH
 MAIN-IN-HANDLERS $FB CELLS + @ ['] SENTINEL-IN S" attach preserves adjacent main IN device" CHECK
 MAIN-OUT-HANDLERS $FB CELLS + @ ['] SENTINEL-OUT S" attach preserves adjacent main OUT device" CHECK
 SUB-IN-HANDLERS $FB CELLS + @ ['] SENTINEL-IN S" attach preserves adjacent sub IN device" CHECK
 SUB-OUT-HANDLERS $FB CELLS + @ ['] SENTINEL-OUT S" attach preserves adjacent sub OUT device" CHECK
 100 MAIN-CPU AT-CYCLE 100 SUB-CPU AT-CYCLE
 4 0 DO
  MAIN-IN-HANDLERS $FC I + CELLS + @ ['] MAIN-DISK-PPI-IN S" all four main IN slots attached" CHECK
  MAIN-OUT-HANDLERS $FC I + CELLS + @ ['] MAIN-DISK-PPI-OUT S" all four main OUT slots attached" CHECK
  SUB-IN-HANDLERS $FC I + CELLS + @ ['] SUB-DISK-PPI-IN S" all four sub IN slots attached" CHECK
  SUB-OUT-HANDLERS $FC I + CELLS + @ ['] SUB-DISK-PPI-OUT S" all four sub OUT slots attached" CHECK
 LOOP
 256 0 DO
  I 8 LSHIFT $FC OR MAIN-PORT-IN 0 S" MAIN A aliases all high bytes" CHECK
  I 8 LSHIFT $FD OR SUB-PORT-IN 0 S" SUB B output reads local zero via all high aliases" CHECK
  I 8 LSHIFT $FE OR MAIN-PORT-IN 0 S" MAIN C aliases all high bytes" CHECK
  I 8 LSHIFT $FF OR SUB-PORT-IN $91 S" SUB control aliases all high bytes" CHECK
 LOOP ;
: REVERSE-MACHINE ( -- ) MACHINE MAIN-PPI PPI-INIT SUB-PPI PPI-INIT
 $82 MAIN-PPI PPI-MODE! $82 SUB-PPI PPI-MODE!
 MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH ;
: TEST-REAL-REVERSE ( -- )
 ['] REVERSE-MACHINE SCHED-RESET
 MAIN-RAM PROGRAM SUB-RAM PROGRAM $FC MAIN-RAM 1+ C! $FD MAIN-RAM 3 + C!
 $FC SUB-RAM 1+ C! $FD SUB-RAM 3 + C!
 $55 MAIN-CPU REGISTERS $AA SUB-CPU REGISTERS TRUE IO-TRACE!
 SCHED-STEP SCHED-STEP SCHED-STEP SCHED-STEP
 SUB-CPU CPU-SELECT R.A @ $55 S" real SUB IN FD receives MAIN OUT FC" CHECK
 MAIN-CPU CPU-SELECT R.A @ $AA S" real MAIN IN FD receives SUB OUT FC" CHECK
 0 IO-TRACE@ TRACE-PORT + @ $55FC S" real OUT FC full port alias" CHECK
 2 IO-TRACE@ TRACE-PORT + @ $AAFD S" real IN FD full port alias" CHECK ;
: TEST-MODE-BSR ( -- )
 FRESH MAIN-CPU CPU-SELECT
 $3E MAIN-RAM C! $91 MAIN-RAM 1+ C! $D3 MAIN-RAM 2 + C! $FF MAIN-RAM 3 + C!
 $3E MAIN-RAM 4 + C! 9 MAIN-RAM 5 + C! $D3 MAIN-RAM 6 + C! $FF MAIN-RAM 7 + C!
 $DB MAIN-RAM 8 + C! $FE MAIN-RAM 9 + C! CPU-FLUSH
 20000 SCHED-RUN
 MAIN-PPI PPI-CONTROL@ $91 S" real OUT FF accepts mode control" CHECK
 2 MAIN-PPI PPI-OUTPUT@ 16 S" real OUT FF BSR sets just C4" CHECK
 2 0 1 CHECK-MAIL
 MAIN-CPU CPU-SELECT R.A @ 16 S" real IN FE preserves own C upper output" CHECK ;
: TEST-ATOMIC-LIMIT ( -- )
 FRESH $DB MAIN-RAM C! $FC MAIN-RAM 1+ C! SUB-RAM PROGRAM
 0 MAIN-CPU REGISTERS 22 SUB-CPU REGISTERS SCHED-STEP SCHED-STEP
 MAIN-CPU CPU-SELECT R.A @ 0 S" earlier executed main IN cannot see later scheduled sub OUT" CHECK
 1 1 22 CHECK-MAIL
 1 1 LINK DISK-PPI-TIMES@ 2750 S" delayed apply at shared boundary" CHECK 1750 S" sub OUT actually precedes main IN1752ns" CHECK
 0 IO-TRACE@ TRACE-CYCLES + @ 7 S" early read marker retained, no rewind" CHECK ;
: WAIT-MAIN-OUT ( byte port -- ) MAIN-DISK-PPI-OUT 20 CYCLES +! ;
: STOP-MAIN-OUT ( byte port -- ) MAIN-DISK-PPI-OUT SCHED-STOP ;
: TEST-WAIT-STOP ( -- )
 FRESH MAIN-RAM PROGRAM 33 MAIN-CPU REGISTERS
 ['] WAIT-MAIN-OUT $FD MAIN-OUT! 8000 SCHED-RUN
 1 0 LINK DISK-PPI-TIMES@ SWAP 1752 S" WAIT does not move original port occurrence" CHECK
 1752 >= TRUE S" WAIT notification applies after occurrence" CHECK
 MAIN-CPU CTX-BUS + @ 31 >= TRUE S" WAIT extends actual source CPU endpoint" CHECK
 FRESH MAIN-RAM PROGRAM 44 MAIN-CPU REGISTERS
 ['] STOP-MAIN-OUT $FD MAIN-OUT! SCHED-STEP
 SCHED-STOPPED @ TRUE S" source callback requests scheduler stop" CHECK
 E-COUNT @ 1 S" stop retains queued mailbox notification" CHECK
 MAIN-CPU CTX-BUS + @ 11 S" stop still completes OUT instruction" CHECK
 SUB-CPU CTX-BUS + @ 0 S" stop prevents extra peer CPU step" CHECK
 SCHED-CONTINUE 3000 SCHED-RUN E-COUNT @ 0 S" continue delivers original retained event" CHECK 1 0 44 CHECK-MAIL ;
: BAD-MAIN-OUT ( byte port -- ) MAIN-DISK-PPI-OUT ;
: BAD-SUB-OUT ( byte port -- ) SUB-DISK-PPI-OUT ;
: RUN-SUB ( -- ) 1 SUB-CPU CPU-RUN ;
: RUN-MAIN ( -- ) 1 MAIN-CPU CPU-RUN ;
: READ-MAIN ( -- ) $FC MAIN-DISK-PPI-IN DROP ;
: NULL-ATTACH ( -- ) 0 DISK-PPI-ATTACH ;
: WRONG-PORT ( -- ) $FB MAIN-DISK-PPI-IN DROP ;
: TEST-GUARDS ( -- )
 FRESH MAIN-CPU CPU-SELECT CPU-FLUSH MAIN-CPU SAVED-CPU /CPU MOVE MAIN-RAM SAVED-RAM 65536 MOVE SNAPSHOT
 SUB-RAM PROGRAM 99 SUB-CPU REGISTERS ['] BAD-MAIN-OUT PORT-OUT-XT ! CPU-FLUSH
 ['] RUN-SUB CATCH -8803 S" sub running cannot enter main source handler" CHECK UNCHANGED
 MAIN-CPU /CPU SAVED-CPU /CPU COMPARE 0 S" rejected cross-source access preserves complete main context" CHECK
 MAIN-RAM 65536 SAVED-RAM 65536 COMPARE 0 S" rejected cross-source access preserves all main RAM" CHECK
 CPU-RUNNING @ 0 S" failed CPU port guard clears CPU execution flag" CHECK
 FRESH SUB-CPU CPU-SELECT CPU-FLUSH SUB-CPU SAVED-CPU /CPU MOVE SUB-RAM SAVED-RAM 65536 MOVE SNAPSHOT
 MAIN-RAM PROGRAM 101 MAIN-CPU REGISTERS ['] BAD-SUB-OUT PORT-OUT-XT ! CPU-FLUSH
 ['] RUN-MAIN CATCH -8803 S" main running cannot enter sub source handler" CHECK UNCHANGED
 SUB-CPU /CPU SAVED-CPU /CPU COMPARE 0 S" rejected inverse source preserves complete sub context" CHECK
 SUB-RAM 65536 SAVED-RAM 65536 COMPARE 0 S" rejected inverse source preserves all sub RAM" CHECK
 FRESH SNAPSHOT ['] NULL-ATTACH CATCH DISK-PPI-STATE-ERROR S" null attach rejected before handler changes" CHECK UNCHANGED
 MAIN-IN-HANDLERS $FC CELLS + @ ['] MAIN-DISK-PPI-IN S" failed attach preserves main handler" CHECK
 SUB-IN-HANDLERS $FC CELLS + @ ['] SUB-DISK-PPI-IN S" failed attach preserves sub handler" CHECK
 SUB-CPU CPU-SELECT SNAPSHOT 0 DISK-PPI-BOUND !
 ['] READ-MAIN CATCH LINK DISK-PPI-BOUND ! DISK-PPI-STATE-ERROR S" unbound handler rejects before CPU selection" CHECK UNCHANGED
 ACTIVE-CPU @ SUB-CPU S" unbound main read does not switch idle sub context" CHECK ;
: NO-EVENT ( occurrence payload -- ) 2DROP ;
: RUN-STEP ( -- ) SCHED-STEP ;
: TEST-CPU-NOTIFY-FAILURE ( -- )
 FRESH MAIN-RAM PROGRAM $5A MAIN-CPU REGISTERS
 E-CAPACITY 0 DO 1000000000 E-SAMPLE 0 ['] NO-EVENT I E-ADD DROP LOOP
 ['] RUN-STEP CATCH E-FULL-ERROR S" real OUT propagates full notification queue failure" CHECK
 1 MAIN-PPI PPI-OUTPUT@ $5A S" failed real OUT retains committed source latch" CHECK
 MAIN-CPU CTX-BUS + @ 7 S" failed port callback retains partial instruction marker" CHECK
 SUB-CPU CTX-BUS + @ 0 S" failed main source does not advance sub counter" CHECK
 CPU-RUNNING @ 0 S" CPU execution guard cleared after real callback failure" CHECK
 SCHED-RUNNING @ 0 S" scheduler guard cleared after real callback failure" CHECK
 LINK DPL>ORIGIN + @ 0 S" source origin cleared after real callback failure" CHECK
 MAIN-PPI PPI>NOTIFYING + @ 0 S" core notification guard cleared after real callback failure" CHECK
 E-COUNT @ E-CAPACITY S" failed source does not discard older queued work" CHECK
 FRESH SNAPSHOT
 ['] WRONG-PORT CATCH PPI-ARGUMENT-ERROR S" direct handler rejects non-FC..FF port before selection" CHECK UNCHANGED ;
: TEST-REATTACH-RESET ( -- )
 FRESH 100 MAIN-CPU AT-CYCLE 77 $FD MAIN-PORT-OUT SNAPSHOT
 E-COUNT @ 1 S" pending I/O before reattach" CHECK
 IO-RESET LINK DISK-PPI-ATTACH UNCHANGED E-COUNT @ 1 S" I/O reattach retains pending payload" CHECK
 30000 SCHED-RUN 1 0 77 CHECK-MAIL
 MAIN-CPU CPU-SELECT 88 $FD MAIN-PORT-OUT
 ['] MACHINE SCHED-RESET
 E-COUNT @ 0 S" machine reset clears old pending event before baseline" CHECK
 1 0 255 CHECK-MAIL MAIN-PPI PPI-CONTROL@ $9B S" machine reset rebuilds cold PPI" CHECK
 MAIN-IN-HANDLERS $FC CELLS + @ ['] MAIN-DISK-PPI-IN S" machine reset reinstalls port handlers" CHECK ;
TEST-INSTRUCTIONS TEST-ALL-PORTS TEST-REAL-REVERSE TEST-MODE-BSR TEST-ATOMIC-LIMIT TEST-WAIT-STOP TEST-GUARDS TEST-CPU-NOTIFY-FAILURE TEST-REATTACH-RESET
TEST-END BYE
