INCLUDE ./../../src/disk-ppi-link.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-PPI ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT
CREATE MAIN-PPI2 /PPI ALLOT CREATE SUB-PPI2 /PPI ALLOT
CREATE GUARDED $1234 , /DISK-PPI-LINK ALLOT $5678 , GUARDED CELL+ CONSTANT LINK
CREATE LINK2 /DISK-PPI-LINK ALLOT CREATE SAVED /DISK-PPI-LINK ALLOT
CREATE CORE-SAVED /PPI ALLOT CREATE CORE-SAVED2 /PPI ALLOT
VARIABLE TEST-VALUE VARIABLE TEST-MASK VARIABLE BAD-PAYLOAD
: MACHINE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-BIND ;
: PREPARE ( -- ) ['] MACHINE SCHED-RESET ;
: CHECK-MAIL { port side value mask -- }
 port side LINK DISK-PPI-MAILBOX@ mask S" mailbox diagnostic mask" CHECK value S" mailbox diagnostic value" CHECK ;
: TEST-BASELINE ( -- )
 PREPARE
 /DISK-PPI-LINK 240 S" caller context layout" CHECK
 2 0 DO 3 0 DO
  I J I 2 = IF 15 ELSE 255 THEN 0 CHECK-MAIL
  I J LINK DISK-PPI-TIMES@ -1 S" baseline has no application time" CHECK -1 S" baseline has no occurrence" CHECK
 LOOP LOOP
 MAIN-PPI PPI>OBSERVER + @ ['] (DISK-PPI-OBSERVE) S" bind owns main observer" CHECK
 SUB-PPI PPI>OBSERVER + @ ['] (DISK-PPI-OBSERVE) S" bind owns sub observer" CHECK
 3 0 DO I MAIN-PPI PPI-INPUT@ 255 S" baseline never modifies core main pins" CHECK
 I SUB-PPI PPI-INPUT@ 255 S" baseline never modifies core sub pins" CHECK LOOP ;
: PACK-PAIR { value mask port side -- }
 value mask port side DISK-PPI-PACK DISK-PPI-UNPACK
 side S" payload side" CHECK port S" payload port" CHECK
 mask S" payload mask" CHECK value S" payload byte" CHECK ;
: PACK-MASKS { port side -- }
 256 0 DO 256 0 DO J I port side PACK-PAIR LOOP LOOP ;
: TEST-ALL-PACK ( -- ) 2 0 DO 3 0 DO I J PACK-MASKS LOOP LOOP ;
: BAD-UNPACK ( -- ) BAD-PAYLOAD @ DISK-PPI-UNPACK 2DROP 2DROP ;
: BAD-PORT ( -- ) 0 0 3 0 DISK-PPI-PACK DROP ;
: BAD-SIDE ( -- ) 0 0 0 2 DISK-PPI-PACK DROP ;
: BAD-VALUE ( -- ) 256 0 0 0 DISK-PPI-PACK DROP ;
: BAD-MASK ( -- ) 0 -1 0 0 DISK-PPI-PACK DROP ;
: TEST-PAYLOAD-ERRORS ( -- )
 -1 BAD-PAYLOAD ! ['] BAD-UNPACK CATCH DISK-PPI-ARGUMENT-ERROR S" negative payload rejected" CHECK
 $80000 BAD-PAYLOAD ! ['] BAD-UNPACK CATCH DISK-PPI-ARGUMENT-ERROR S" reserved upper bit rejected" CHECK
 6 BAD-PAYLOAD ! ['] BAD-UNPACK CATCH DISK-PPI-ARGUMENT-ERROR S" reserved port3 rejected" CHECK
 ['] BAD-PORT CATCH DISK-PPI-ARGUMENT-ERROR S" pack invalid port" CHECK
 ['] BAD-SIDE CATCH DISK-PPI-ARGUMENT-ERROR S" pack invalid side" CHECK
 ['] BAD-VALUE CATCH DISK-PPI-ARGUMENT-ERROR S" pack does not truncate invalid byte" CHECK
 ['] BAD-MASK CATCH DISK-PPI-ARGUMENT-ERROR S" pack does not truncate invalid mask" CHECK ;
: TEST-DELIVERY ( -- )
 PREPARE $12 TEST-VALUE ! $A5 TEST-MASK !
 TEST-VALUE @ TEST-MASK @ 0 7 MAIN-CPU LINK DISK-PPI-POST DROP
 $34 255 0 7 SUB-CPU LINK DISK-PPI-POST DROP
 $77 TEST-VALUE ! 0 TEST-MASK !
 0 0 255 0 CHECK-MAIL 0 1 255 0 CHECK-MAIL
 0 E-ENTRY E-TIME + @ 1750 S" source CPU rate orders earlier sub timestamp first" CHECK
 0 E-ENTRY E-DEVICE + @ 1 S" sub notification device identity" CHECK
 1 E-ENTRY E-TIME + @ 1752 S" main occurrence uses main clock" CHECK
 1 E-ENTRY E-CLASS + @ E-CPU-NOTIFY S" CPU notification class" CHECK
 LINK DISK-PPI-BIND E-COUNT @ 2 S" same-link rebind preserves queued events" CHECK
 1750 SCHED-RUN
 0 1 $34 255 CHECK-MAIL 0 0 255 0 CHECK-MAIL
 E-COUNT @ 1 S" deadline retains later main event despite instruction overshoot" CHECK
 1752 SCHED-RUN 0 0 $12 $A5 CHECK-MAIL
 0 0 LINK DISK-PPI-TIMES@ 2000 S" delayed application uses global CPU frontier" CHECK 1752 S" immutable event retains occurrence" CHECK
 0 1 LINK DISK-PPI-TIMES@ 2000 S" earlier event can share application frontier" CHECK 1750 S" sub occurrence retained" CHECK
 0 MAIN-PPI PPI-INPUT@ 255 S" A delivery does not update core pins" CHECK
 0 SUB-PPI PPI-INPUT@ 255 S" other A core pins remain unchanged" CHECK ;
: TEST-C-MASK ( -- )
 PREPARE
 MAIN-PPI CORE-SAVED /PPI MOVE SUB-PPI CORE-SAVED2 /PPI MOVE
 256 0 DO
  I I 255 XOR 2 0 MAIN-CPU LINK DISK-PPI-POST DROP 0 SCHED-RUN
  2 0 I 4 RSHIFT I 255 XOR 4 RSHIFT CHECK-MAIL
 LOOP
 2 MAIN-PPI PPI-INPUT@ 255 S" C mailbox does not drive source handshake pins" CHECK
 2 SUB-PPI PPI-INPUT@ 255 S" C mailbox does not drive destination handshake pins" CHECK
 MAIN-PPI /PPI CORE-SAVED /PPI COMPARE 0 S" delivery preserves complete source core" CHECK
 SUB-PPI /PPI CORE-SAVED2 /PPI COMPARE 0 S" delivery preserves complete destination core" CHECK ;
: CUSTOM-MACHINE ( -- )
 MACHINE MAIN-PPI PPI-INIT SUB-PPI PPI-INIT
 $91 MAIN-PPI PPI-MODE! $91 SUB-PPI PPI-MODE!
 $5A 1 MAIN-PPI PPI-WRITE $B0 2 MAIN-PPI PPI-WRITE
 $A5 1 SUB-PPI PPI-WRITE $60 2 SUB-PPI PPI-WRITE
 MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-BIND ;
: HANDSHAKE-MACHINE ( -- )
 MACHINE MAIN-PPI PPI-INIT SUB-PPI PPI-INIT
 $D0 MAIN-PPI PPI-MODE! $B6 SUB-PPI PPI-MODE!
 MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-BIND ;
: TEST-NONDEFAULT ( -- )
 ['] CUSTOM-MACHINE SCHED-RESET
 0 0 255 0 CHECK-MAIL 1 0 $5A 255 CHECK-MAIL 2 0 $0B 15 CHECK-MAIL
 0 1 255 0 CHECK-MAIL 1 1 $A5 255 CHECK-MAIL 2 1 6 15 CHECK-MAIL
 E-COUNT @ 0 S" baseline reads current drives without posting events" CHECK
 ['] HANDSHAKE-MACHINE SCHED-RESET
 MAIN-PPI CORE-SAVED /PPI MOVE SUB-PPI CORE-SAVED2 /PPI MOVE
 0 255 2 0 MAIN-CPU LINK DISK-PPI-POST DROP
 $5A 255 0 0 SUB-CPU LINK DISK-PPI-POST DROP 0 SCHED-RUN
 MAIN-PPI /PPI CORE-SAVED /PPI COMPARE 0 S" mode2 core unchanged by incoming mailbox" CHECK
 SUB-PPI /PPI CORE-SAVED2 /PPI COMPARE 0 S" mode1 core unchanged by incoming mailbox" CHECK ;
: TEST-STOP ( -- )
 PREPARE 55 255 1 0 MAIN-CPU LINK DISK-PPI-POST DROP SCHED-STOP 0 SCHED-RUN
 E-COUNT @ 1 S" STOP retains pending notification" CHECK 1 0 255 0 CHECK-MAIL
 SCHED-CONTINUE 0 SCHED-RUN E-COUNT @ 0 S" CONTINUE delivers original pending event" CHECK 1 0 55 255 CHECK-MAIL
 66 255 1 100 MAIN-CPU LINK DISK-PPI-POST DROP PREPARE
 E-COUNT @ 0 S" machine reset removes old notification before baseline" CHECK
 1 0 255 0 CHECK-MAIL ;
: FOREIGN ( value mask port ppi -- ) 2DROP 2DROP ;
: BIND ( -- ) LINK DISK-PPI-BIND ;
: INIT ( -- ) MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT ;
: REBIND ( -- ) LINK2 DISK-PPI-BIND ;
: CONSTRUCT-SECOND ( -- )
 MAIN-PPI2 PPI-INIT SUB-PPI2 PPI-INIT MAIN-PPI2 SUB-PPI2 LINK2 DISK-PPI-LINK-INIT ;
: SECOND-MACHINE ( -- ) CONSTRUCT-SECOND LINK2 DISK-PPI-BIND ;
: SNAPSHOT ( -- ) LINK SAVED /DISK-PPI-LINK MOVE ;
: UNCHANGED ( -- ) LINK /DISK-PPI-LINK SAVED /DISK-PPI-LINK COMPARE 0 S" failed lifetime operation preserves link" CHECK ;
: TEST-BIND-ERRORS ( -- )
 PREPARE SNAPSHOT
 ['] INIT CATCH DISK-PPI-LIFETIME-ERROR S" cold init while scheduler ready rejected" CHECK UNCHANGED
 TRUE CPU-RUNNING ! ['] BIND CATCH FALSE CPU-RUNNING ! DISK-PPI-LIFETIME-ERROR S" bind during CPU execution rejected" CHECK UNCHANGED
 ['] FOREIGN SUB-PPI PPI-OBSERVE!
 ['] BIND CATCH DISK-PPI-OBSERVER-ERROR S" bind cannot overwrite a foreign observer" CHECK
 MAIN-PPI PPI>OBSERVER + @ ['] (DISK-PPI-OBSERVE) S" failed bind leaves main observer unchanged" CHECK
 SUB-PPI PPI>OBSERVER + @ ['] FOREIGN S" failed bind leaves foreign observer unchanged" CHECK
 PREPARE
 \ Construct second context only in a queue-empty not-ready window; rebind after ready is denied.
 FALSE SCHED-READY ! CONSTRUCT-SECOND SCHED-INIT
 ['] REBIND CATCH DISK-PPI-LIFETIME-ERROR S" different binding denied while scheduler ready" CHECK
 DISK-PPI-BOUND @ LINK S" rejected rebind preserves current singleton" CHECK
 88 255 0 0 MAIN-CPU LINK DISK-PPI-POST DROP FALSE SCHED-READY !
 ['] REBIND CATCH DISK-PPI-LIFETIME-ERROR S" pending events prohibit rebind even if ready flag is false" CHECK
 E-COUNT @ 1 S" rejected rebind retains old pending payload" CHECK
 TRUE SCHED-READY ! 0 SCHED-RUN 0 0 88 255 CHECK-MAIL
 ['] SECOND-MACHINE SCHED-RESET
 DISK-PPI-BOUND @ LINK2 S" cold machine reset permits replacement link" CHECK
 MAIN-PPI PPI>OBSERVER + @ 0 S" replacement releases prior main observer" CHECK
 SUB-PPI PPI>OBSERVER + @ 0 S" replacement releases prior sub observer" CHECK
 PREPARE GUARDED @ $1234 S" leading link guard" CHECK GUARDED CELL+ /DISK-PPI-LINK + @ $5678 S" trailing link guard" CHECK ;
VARIABLE TICKS
: NEXT-T { cpu -- cycles }
 10000 TICKS +! TICKS @ cpu MAIN-CPU = IF MAIN-HZ ELSE SUB-HZ THEN NS>T-CEIL ;
: W { value reg cpu -- } value reg cpu NEXT-T cpu LINK DISK-PPI-WRITE ;
: R { reg cpu -- value } reg cpu NEXT-T cpu LINK DISK-PPI-READ ;
: DELIVER ( -- ) TICKS @ 1000 + SCHED-RUN ;
: SCOPED ( -- ) PREPARE 0 TICKS ! ;
: STANDARD ( -- ) SCOPED $91 3 MAIN-CPU W $91 3 SUB-CPU W DELIVER ;
: TEST-STANDARD ( -- )
 STANDARD
 256 0 DO
  I 1 MAIN-CPU W 0 SUB-CPU R { before -- } DELIVER
  before I 0= IF 0 ELSE I 1- THEN S" receiver sees only previous delivered mailbox before dispatch" CHECK
  0 SUB-CPU R I S" MAIN B crosses to SUB A through delayed mailbox" CHECK
  I 255 XOR 1 SUB-CPU W DELIVER
  0 MAIN-CPU R I 255 XOR S" SUB B crosses to MAIN A" CHECK
  I 2 MAIN-CPU W DELIVER 2 SUB-CPU R DUP 15 AND I 4 RSHIFT S" MAIN C upper maps to SUB C lower only" CHECK
  $F0 AND 2 SUB-PPI PPI-OUTPUT@ $F0 AND S" SUB C upper output remains local latch" CHECK
  I 255 XOR 2 SUB-CPU W DELIVER 2 MAIN-CPU R DUP 15 AND I 255 XOR 4 RSHIFT S" SUB C upper maps to MAIN C lower only" CHECK
  $F0 AND I $F0 AND S" MAIN C upper output remains local latch" CHECK
 LOOP
 LINK DPL>ORIGIN + @ 0 S" normal wrappers release origin guard" CHECK
 3 0 DO I MAIN-PPI PPI-INPUT@ 255 S" scoped link does not modify main physical pins" CHECK
 I SUB-PPI PPI-INPUT@ 255 S" scoped link does not modify sub physical pins" CHECK LOOP
 SCOPED $80 3 MAIN-CPU W $80 3 SUB-CPU W DELIVER
 $12 0 MAIN-CPU W $34 1 SUB-CPU W DELIVER
 0 MAIN-CPU R $12 S" output read sees local latch when both crossed ports output" CHECK
 1 SUB-CPU R $34 S" peer output read sees its own latch, no invented electrical resolution" CHECK ;
: TEST-REVERSE-AB ( -- )
 SCOPED $82 3 MAIN-CPU W $82 3 SUB-CPU W DELIVER
 256 0 DO
  I 0 MAIN-CPU W DELIVER 1 SUB-CPU R I S" MAIN A crosses to SUB input B" CHECK
  I 255 XOR 0 SUB-CPU W DELIVER 1 MAIN-CPU R I 255 XOR S" SUB A crosses to MAIN input B" CHECK
 LOOP ;
CREATE C-UPPER-FREE $F0 , $F0 , $30 , $C0 , 0 , 0 , 0 , 0 ,
CREATE C-LOWER-FREE $0F , 8 , 7 , 0 ,
CREATE C-INITIAL-FLAGS 0 , 0 , $80 , 0 , $80 , $80 , $80 , $80 ,
: EXPECT-C { control received | a b free input flags -- value }
 control $70 AND 4 RSHIFT TO a control 4 AND 0<> 1 AND TO b
 C-UPPER-FREE a CELLS + @ C-LOWER-FREE a 1 > IF 2 ELSE 0 THEN b + CELLS + @ OR TO free
 control 8 AND IF $F0 ELSE 0 THEN control 1 AND IF $0F ELSE 0 THEN OR free AND TO input
 C-INITIAL-FLAGS a CELLS + @ control 6 AND 4 = IF 2 OR THEN TO flags
 received input AND flags OR ;
: TEST-C-READ-ADAPTER ( -- )
 256 128 DO
  SCOPED $A0 255 2 0 SUB-CPU LINK DISK-PPI-POST DROP
  I 3 MAIN-CPU W DELIVER
  2 MAIN-CPU R I $0A EXPECT-C S" all controls replace free input C bits only" CHECK
  2 MAIN-PPI PPI-INPUT@ 255 S" adapter input upper zero never becomes low STB or ACK" CHECK
  MAIN-PPI PPI>INPUT-LATCH + @ 0 S" mailbox read cannot fabricate mode1 or mode2 input latch" CHECK
 LOOP ;
: INPUT-MACHINE ( -- )
 MACHINE MAIN-PPI PPI-INIT SUB-PPI PPI-INIT
 $B0 MAIN-PPI PPI-MODE! $D0 SUB-PPI PPI-MODE!
 $5A MAIN-PPI PPI>INPUT-LATCH + ! 1 MAIN-PPI PPI>IBF + !
 1 MAIN-PPI PPI>INTE + ! 1 MAIN-PPI PPI>INTR + !
 $6B SUB-PPI PPI>INPUT-LATCH + ! 1 SUB-PPI PPI>IBF + !
 1 SUB-PPI PPI>INTE2 + ! 1 SUB-PPI PPI>INTR + !
 MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-BIND ;
: TEST-READ-CONSUME ( -- )
 ['] INPUT-MACHINE SCHED-RESET 0 TICKS !
 0 MAIN-CPU R $5A S" mode1 read uses seeded core latch, not mailbox" CHECK
 E-COUNT @ 1 S" scoped mode1 read notifies C after consuming latch" CHECK
 MAIN-PPI PPI>IBF + @ 0 S" mode1 read clears core IBF" CHECK
 MAIN-PPI PPI>INPUT-LATCH + @ 0 S" mode1 read consumes core latch" CHECK
 0 SUB-CPU R $6B S" mode2 read uses independent seeded core input" CHECK
 E-COUNT @ 2 S" mode2 read also captures its own source origin" CHECK
 DELIVER LINK DPL>ORIGIN + @ 0 S" read paths release origin guard" CHECK ;
: NO-EVENT ( ns payload -- ) 2DROP ;
: FILL-QUEUE { n -- } n 0 DO 0 E-SAMPLE 0 ['] NO-EVENT I E-ADD DROP LOOP ;
: WRITE-FAIL ( -- ) $5A 0 MAIN-CPU W ;
: MODE-FAIL ( -- ) $91 3 MAIN-CPU W ;
: READ-FAIL ( -- ) 0 MAIN-CPU R DROP ;
: RESYNC ( -- ) LINK DISK-PPI-RESYNC ;
: UNSCOPED-WRITE ( -- ) $AA 2 MAIN-PPI PPI-WRITE ;
: TEST-NOTIFY-FAILURE ( -- )
 SCOPED $80 3 MAIN-CPU W DELIVER E-CAPACITY FILL-QUEUE
 ['] WRITE-FAIL CATCH E-FULL-ERROR S" full queue propagates after source write commit" CHECK
 0 MAIN-PPI PPI-OUTPUT@ $5A S" failed notification cannot undo CPU latch write" CHECK
 LINK DPL>ORIGIN + @ 0 S" write failure clears origin guard" CHECK
 MAIN-PPI PPI>NOTIFYING + @ 0 S" write failure clears core notification guard" CHECK
 E-COUNT @ E-CAPACITY S" full queue does not silently evict existing events" CHECK
 SCHED-STOP ['] RESYNC CATCH DISK-PPI-LIFETIME-ERROR S" resync refuses pending events" CHECK
 E-RESET RESYNC 0 0 $5A 255 CHECK-MAIL
 0 0 LINK DISK-PPI-TIMES@ -1 S" resync baseline clears application time" CHECK -1 S" resync baseline has no event occurrence" CHECK
 SCHED-CONTINUE 0 MAIN-CPU R $5A S" wrapper works after explicit stop clear resync recovery" CHECK
 SCOPED E-CAPACITY 2 - FILL-QUEUE
 ['] MODE-FAIL CATCH E-FULL-ERROR S" mode publication may fail after two notifications" CHECK
 MAIN-PPI PPI-CONTROL@ $91 S" partial publication commits whole source mode" CHECK
 E-COUNT @ E-CAPACITY S" two prior mode notifications remain queued" CHECK
 E-CAPACITY 2 - E-ENTRY E-PAYLOAD + @ DISK-PPI-UNPACK
 0 S" first partial notification source" CHECK 0 S" first partial notification A" CHECK 0 S" first A mask" CHECK 255 S" first A value" CHECK
 E-CAPACITY 1- E-ENTRY E-PAYLOAD + @ DISK-PPI-UNPACK
 0 S" second partial notification source" CHECK 1 S" second partial notification B" CHECK 255 S" second B mask" CHECK 0 S" second B value" CHECK
 LINK DPL>ORIGIN + @ 0 S" partial publication clears origin guard" CHECK
 ['] INPUT-MACHINE SCHED-RESET 0 TICKS ! E-CAPACITY FILL-QUEUE
 ['] READ-FAIL CATCH E-FULL-ERROR S" full queue failure also applies to consuming read" CHECK
 MAIN-PPI PPI>IBF + @ 0 S" failed read notification leaves consumed IBF" CHECK
 MAIN-PPI PPI>INPUT-LATCH + @ 0 S" failed read notification leaves consumed input data" CHECK
 0 MAIN-PPI PPI-INTR@ 0 S" failed read notification leaves consumed input IRQ cleared" CHECK
 LINK DPL>ORIGIN + @ 0 S" read failure clears origin guard" CHECK
 PREPARE ['] UNSCOPED-WRITE CATCH DISK-PPI-STATE-ERROR S" unscoped direct core mutation remains rejected" CHECK
 2 MAIN-PPI PPI-OUTPUT@ $AA S" unscoped mutation may have committed before observer rejection" CHECK ;
: TEST-RESYNC-LIMITS ( -- )
 SCOPED SNAPSHOT ['] RESYNC CATCH DISK-PPI-LIFETIME-ERROR S" resync requires explicitly stopped or cold machine" CHECK UNCHANGED
 SCHED-STOP LINK DISK-PPI-RESYNC UNCHANGED SCHED-CONTINUE ;
VARIABLE BAD-CPU VARIABLE BAD-CYCLES
: BAD-ORIGIN ( -- ) 1 2 BAD-CYCLES @ BAD-CPU @ LINK DISK-PPI-WRITE ;
: TEST-ORIGIN-ERRORS ( -- )
 SCOPED MAIN-PPI CORE-SAVED /PPI MOVE SNAPSHOT
 0 BAD-CPU ! 0 BAD-CYCLES ! ['] BAD-ORIGIN CATCH DISK-PPI-ARGUMENT-ERROR S" origin rejects unknown CPU" CHECK UNCHANGED
 MAIN-CPU BAD-CPU ! -1 BAD-CYCLES ! ['] BAD-ORIGIN CATCH TIME-RANGE-ERROR S" negative source cycles fail before core mutation" CHECK UNCHANGED
 MAIN-CPU CPU-SELECT TRUE CPU-RUNNING ! SUB-CPU BAD-CPU ! 0 BAD-CYCLES !
 ['] BAD-ORIGIN CATCH FALSE CPU-RUNNING ! SCHED-STATE-ERROR S" running main cannot claim sub origin" CHECK UNCHANGED
 TRUE LINK DPL>ORIGIN + ! MAIN-CPU BAD-CPU !
 ['] BAD-ORIGIN CATCH DISK-PPI-REENTRY-ERROR S" nested origin wrapper rejected" CHECK
 FALSE LINK DPL>ORIGIN + !
 MAIN-PPI /PPI CORE-SAVED /PPI COMPARE 0 S" all failed origin validations preserve full core" CHECK
 0 MAIN-PPI PPI-OBSERVE!
 ['] BAD-ORIGIN CATCH DISK-PPI-OBSERVER-ERROR S" missing owned observer cannot silently drop source output" CHECK
 LINK DISK-PPI-BIND 1 2 MAIN-CPU W LINK DPL>ORIGIN + @ 0 S" rebinding repairs missing observer" CHECK ;
TEST-BASELINE TEST-ALL-PACK TEST-PAYLOAD-ERRORS TEST-DELIVERY TEST-C-MASK TEST-NONDEFAULT TEST-STOP TEST-BIND-ERRORS
TEST-STANDARD TEST-REVERSE-AB TEST-C-READ-ADAPTER TEST-READ-CONSUME TEST-NOTIFY-FAILURE TEST-RESYNC-LIMITS TEST-ORIGIN-ERRORS
TEST-END BYE
