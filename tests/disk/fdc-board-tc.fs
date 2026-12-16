INCLUDE ./../../src/fdc-board.fs
INCLUDE ./../support/assert.fs
ALSO PC88-CPU ALSO PC88-FDC ALSO PC88-FDC-BOARD ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CORE /FDC ALLOT
VARIABLE TEST-DEADLINE
ALSO Z80 : RUN-CPU ( limit context -- ) CPU-RUN ; PREVIOUS
ALSO Z80 : SET-SUB-CYCLES { value -- } SUB-CPU CPU-SELECT value CYCLES ! CPU-FLUSH ; PREVIOUS
ALSO PC88-IO
: RESET-IO ( -- ) IO-RESET TRUE IO-TRACE! ;
: ATTACH-SUB-IO ( -- ) SUB-IO-ATTACH ;
: TRACE-COUNT@ ( -- n ) IO-TRACE-COUNT @ ;
: TRACE-PORT@ ( index -- port ) IO-TRACE@ TRACE-PORT + @ ;
: TRACE-HANDLED@ ( index -- flag ) IO-TRACE@ TRACE-HANDLED + @ ;
: CALL-F8-IN ( -- byte ) $F8 SUB-IN-HANDLERS $F8 CELLS + @ EXECUTE ;
PREVIOUS
ALSO PC88-SCHED
: TC-INIT ( -- ) SCHED-INIT ;
: TC-STEP ( -- ) SCHED-STEP ;
: TC-RUN ( deadline -- ) SCHED-RUN ;
: TC-STOP ( -- ) SCHED-STOP ;
: TC-CONTINUE ( -- ) SCHED-CONTINUE ;
: TC-STOPPED? ( -- flag ) SCHED-STOPPED @ ;
: TC-LAST@ ( -- at ) SCHED-LAST-AT @ ;
: TC-NOW@ ( -- now ) SCHED-NOW @ ;
: TC-LAST! ( at -- ) SCHED-LAST-AT ! ;
: TC-RUN-DEADLINE ( -- ) TEST-DEADLINE @ TC-RUN ;
: TC-ORDER-ERROR ( -- n ) SCHED-ORDER-ERROR ;
PREVIOUS
ALSO PC88-EVENTS ALSO PC88-SCHED
: TC-NOOP ( at payload -- ) 2DROP ;
: TC-ADD-DUMMY { at -- } at E-DEVICE-DUE 9 ['] TC-NOOP 0 SCHED-EVENT DROP ;
: TC-FILL-QUEUE ( -- ) E-CAPACITY 0 DO I 1000 + TC-ADD-DUMMY LOOP ;
: TC-QUEUE-RESET ( -- ) E-RESET ;
: TC-QUEUE-COUNT@ ( -- n ) E-COUNT @ ;
: TC-QUEUE-CAPACITY ( -- n ) E-CAPACITY ;
: TC-FULL-ERROR ( -- n ) E-FULL-ERROR ;
PREVIOUS PREVIOUS

: READ-EXECUTE { core -- } 0 TRUE TRUE core FDC-TRANSFER! ;
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT RESET-IO
 FDC-BOARD-INIT CORE FDC-INIT
 ['] READ-EXECUTE FDC-CMD-READ-DATA CORE FDC-HANDLER!
 $46 CORE FDC-DATA! 0 CORE FDC-DATA! 0 CORE FDC-DATA!
 0 CORE FDC-DATA! 1 CORE FDC-DATA! 0 CORE FDC-DATA!
 1 CORE FDC-DATA! $1B CORE FDC-DATA! $FF CORE FDC-DATA!
 CORE FDC-BOARD-FDC! ATTACH-SUB-IO FDC-BOARD-ATTACH ;
: FRESH ( -- )
 FDB-EVENT @ IF FDC-BOARD-TC-CANCEL THEN
 FDB-BOUND @ IF FDC-BOARD-DETACH THEN
 TC-QUEUE-RESET MACHINE TC-INIT ;
: BYTE! ( byte address -- ) SUB-RAM + C! ;
: PROGRAM-TWO-READS ( -- )
 $DB 0 BYTE! $F8 1 BYTE! $DB 2 BYTE! $F8 3 BYTE! $76 4 BYTE! ;
: STEP-UNTIL-READS { count -- }
 100 0 DO TRACE-COUNT@ count >= IF UNLOOP EXIT THEN TC-STEP LOOP
 TRACE-COUNT@ count >= 0= IF -8899 THROW THEN ;
: STEP-UNTIL-EVENT ( -- )
 100 0 DO FDC-BOARD-TC-EVENT@ IF UNLOOP EXIT THEN TC-STEP LOOP
 FDC-BOARD-TC-EVENT@ 0= IF -8899 THROW THEN ;

: TEST-F8-IN-READ-TC ( -- )
 FRESH $DB 0 BYTE! $F8 1 BYTE! $76 2 BYTE!
 SUB-CPU CPU-SELECT 24 SUB-CPU RUN-CPU
 CORE FDC-PHASE@ FDC-PHASE-RESULT S" F8 IN asserts TC and completes active read phase" CHECK
 CORE FDC-TC-HIGH? TRUE S" F8 IN sets the FDC TC input high" CHECK
 CORE FDC-RESULT-REMAINING 7 S" TC creates the normal seven-byte read result" CHECK
 SUB-CPU CPU-SELECT R.A @ 255 S" standard F8 IN returns unmap value FF" CHECK
 TRACE-COUNT@ 1 S" real Z80 IN dispatches one F8 read" CHECK
 0 TRACE-PORT@ $FFF8 S" real Z80 IN retains full port address" CHECK
 0 TRACE-HANDLED@ -1 S" F8 IN is handled by board adapter" CHECK
 FDC-BOARD-DETACH ;

: TEST-TIMED-PULSE-AND-RETRIGGER { | old-id old-deadline deadline -- }
 FRESH PROGRAM-TWO-READS STEP-UNTIL-EVENT
 CORE FDC-TC-HIGH? TRUE S" first F8 read asserts TC" CHECK
 FDC-BOARD-TC-EVENT@ TO old-id FDC-BOARD-TC-DEADLINE@ TO old-deadline
 2 STEP-UNTIL-READS
 FDC-BOARD-TC-EVENT@ old-id <> TRUE S" second F8 read replaces owned timer event" CHECK
 FDC-BOARD-TC-DEADLINE@ old-deadline - 2750 S" second read restarts the pulse 11 SUB T later" CHECK
 FDC-BOARD-TC-DEADLINE@ TO deadline
 TC-STOP deadline TC-RUN
 FDC-BOARD-TC-EVENT@ 0<> TRUE S" STOP retains the pending board event" CHECK
 CORE FDC-TC-HIGH? TRUE S" STOP retains asserted TC" CHECK
 TC-CONTINUE deadline TC-RUN
 FDC-BOARD-TC-EVENT@ 0 S" pulse callback clears its owned event" CHECK
 CORE FDC-TC-HIGH? FALSE S" 50us callback lowers TC" CHECK
 TC-LAST@ deadline S" pulse expires at its exact scheduler deadline" CHECK ;

: TEST-SCHEDULE-FAILURES { | old-id old-deadline -- }
 FRESH SUB-CPU CPU-SELECT CALL-F8-IN DROP
 FDC-BOARD-TC-EVENT@ TO old-id FDC-BOARD-TC-DEADLINE@ TO old-deadline
 CORE FDC-TC-HIGH? TRUE S" first pulse TC is high" CHECK
 TC-QUEUE-CAPACITY 1- 0 DO I 1000 + TC-ADD-DUMMY LOOP
 ['] CALL-F8-IN CATCH TC-FULL-ERROR S" full queue preserves the original scheduling error" CHECK
 FDC-BOARD-TC-EVENT@ old-id S" full queue retains the previous owned timer" CHECK
 FDC-BOARD-TC-DEADLINE@ old-deadline S" failed retrigger retains original deadline" CHECK
 FDC-BOARD-TC-ERROR@ TC-FULL-ERROR S" queue-full cause is retained" CHECK
 CORE FDC-TC-HIGH? TRUE S" failed retrigger leaves existing TC pulse asserted" CHECK
 TC-QUEUE-COUNT@ TC-QUEUE-CAPACITY S" queue-full failure preserves foreign events" CHECK
 FDC-BOARD-TC-CANCEL TC-QUEUE-RESET
 FRESH SUB-CPU CPU-SELECT TC-LAST@ >R 50001 TC-LAST!
 ['] CALL-F8-IN CATCH TC-ORDER-ERROR S" event-order failure is returned unchanged" CHECK
 FDC-BOARD-TC-EVENT@ 0 S" event-order failure creates no event" CHECK
 FDC-BOARD-TC-ERROR@ TC-ORDER-ERROR S" event-order cause is retained" CHECK
 CORE FDC-TC-HIGH? FALSE S" event-order failure leaves TC low" CHECK
 R> TC-LAST! ;

: TEST-CALLBACK-FAILURE { | deadline -- }
 FRESH SUB-CPU CPU-SELECT CALL-F8-IN DROP FDC-BOARD-TC-DEADLINE@ TO deadline
 deadline TEST-DEADLINE !
 0 CORE FDC>MARK + !
 ['] TC-RUN-DEADLINE CATCH FDC-STATE-ERROR S" callback reports invalid borrowed FDC state" CHECK
 FDC-BOARD-TC-EVENT@ 0 S" failed callback clears its popped event owner" CHECK
 FDC-BOARD-TC-ERROR@ FDC-STATE-ERROR S" callback retains original cause" CHECK
 TC-STOPPED? TRUE S" failed callback stops further scheduler progress" CHECK
 FDB-GUARD @ 0 S" failed callback releases board guard" CHECK
 CORE FDC-INIT FDC-BOARD-TC-CANCEL FDC-BOARD-DETACH TC-QUEUE-RESET MACHINE TC-INIT ;

: TEST-TIME-OVERFLOW ( -- )
 FRESH SUB-CPU CPU-SELECT 9223372036854775807 SET-SUB-CYCLES
 ['] CALL-F8-IN CATCH -8840 S" unrepresentable TC deadline reports time range error" CHECK
 FDC-BOARD-TC-ERROR@ -8840 S" time conversion cause is retained" CHECK
 FDC-BOARD-TC-EVENT@ 0 S" overflow creates no event" CHECK
 CORE FDC-TC-HIGH? FALSE S" overflow leaves TC low" CHECK
 FRESH ;

TEST-F8-IN-READ-TC TEST-TIMED-PULSE-AND-RETRIGGER TEST-SCHEDULE-FAILURES TEST-CALLBACK-FAILURE TEST-TIME-OVERFLOW TEST-END BYE
