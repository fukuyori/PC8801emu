INCLUDE ./../../src/disk-ppi-main.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-PPI ALSO PC88-IO ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-DISK-PPI-LINK ALSO PC88-DISK-PPI-IO ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MAIN-PPI /PPI ALLOT CREATE SUB-PPI /PPI ALLOT CREATE LINK /DISK-PPI-LINK ALLOT
CREATE SAVED-MAIN /CPU ALLOT CREATE SAVED-SUB /CPU ALLOT
CREATE SAVED-MAIN-LOG 1024 ALLOT CREATE SAVED-SUB-LOG 1024 ALLOT
8192 CONSTANT LOG-CAPACITY
4 CELLS CONSTANT /LOG
CREATE DELIVERIES LOG-CAPACITY /LOG * ALLOT
VARIABLE LOG-COUNT VARIABLE LOGGING VARIABLE PENDING-MAX VARIABLE MAIN-WAIT VARIABLE SUB-WAIT
VARIABLE SUB-WRITES VARIABLE STOP-AFTER VARIABLE POLLS VARIABLE MAX-DELAY VARIABLE DELAYED
VARIABLE FAIL-AT -1 FAIL-AT !
VARIABLE ASM-RAM VARIABLE ASM-PC
: ASM8 ( byte -- ) ASM-RAM @ ASM-PC @ + C! 1 ASM-PC +! ;
: ASM16 ( word -- ) DUP 255 AND ASM8 8 RSHIFT ASM8 ;
: ASM-JR { opcode target | displacement -- }
 opcode ASM8 target ASM-PC @ 1+ - TO displacement
 displacement -128 128 WITHIN TRUE S" artificial branch fits signed displacement" CHECK
 displacement 255 AND ASM8 ;
: MAIN-PROGRAM { | round body high low -- }
 MAIN-RAM ASM-RAM ! 0 ASM-PC !
 $3E ASM8 $91 ASM8 $D3 ASM8 $FF ASM8 \ mode0 A input, B/CH output, CL input
 $21 ASM8 $8000 ASM16 $0E ASM8 0 ASM8 $16 ASM8 4 ASM8
 ASM-PC @ TO round $06 ASM8 0 ASM8 ASM-PC @ TO body
 $79 ASM8 $AA ASM8 $D3 ASM8 $FD ASM8 $3E ASM8 9 ASM8 $D3 ASM8 $FF ASM8
 ASM-PC @ TO high $DB ASM8 $FE ASM8 $E6 ASM8 2 ASM8 $28 high ASM-JR
 $DB ASM8 $FC ASM8 $77 ASM8 $23 ASM8
 $3E ASM8 8 ASM8 $D3 ASM8 $FF ASM8
 ASM-PC @ TO low $DB ASM8 $FE ASM8 $E6 ASM8 2 ASM8 $20 low ASM-JR
 $0C ASM8 $10 body ASM-JR $15 ASM8 $20 round ASM-JR $76 ASM8 ;
: SUB-PROGRAM { | round body high low -- }
 SUB-RAM ASM-RAM ! 0 ASM-PC !
 $3E ASM8 $91 ASM8 $D3 ASM8 $FF ASM8 $21 ASM8 $8000 ASM16 $16 ASM8 4 ASM8
 ASM-PC @ TO round $06 ASM8 0 ASM8 ASM-PC @ TO body
 ASM-PC @ TO high $DB ASM8 $FE ASM8 $E6 ASM8 1 ASM8 $28 high ASM-JR
 $DB ASM8 $FC ASM8 $77 ASM8 $23 ASM8 $EE ASM8 $A5 ASM8 $D3 ASM8 $FD ASM8
 $3E ASM8 11 ASM8 $D3 ASM8 $FF ASM8
 ASM-PC @ TO low $DB ASM8 $FE ASM8 $E6 ASM8 1 ASM8 $20 low ASM-JR
 $3E ASM8 10 ASM8 $D3 ASM8 $FF ASM8 $10 body ASM-JR
 $15 ASM8 $20 round ASM-JR $76 ASM8 ;
: TRACE-DELIVERY { occurrence payload | record -- }
 LOG-COUNT @ LOG-CAPACITY >= IF -7797 THROW THEN
 LOG-COUNT @ FAIL-AT @ = IF -7796 THROW THEN
 occurrence payload (DISK-PPI-DELIVER)
 DELIVERIES LOG-COUNT @ /LOG * + TO record
 occurrence record ! SCHED-NOW @ record CELL+ ! payload record 2 CELLS + !
 SCHED-LAST-ID @ record 3 CELLS + ! 1 LOG-COUNT +! ;
: WRAP-PENDING ( -- )
 E-COUNT @ PENDING-MAX @ MAX PENDING-MAX !
 LOGGING @ IF E-COUNT @ 0 ?DO
  I E-ENTRY E-XT + DUP @ ['] (DISK-PPI-DELIVER) = IF ['] TRACE-DELIVERY SWAP ! ELSE DROP THEN
 LOOP THEN ;
: MAIN-OUT { value port -- }
 value port MAIN-DISK-PPI-OUT WRAP-PENDING MAIN-WAIT @ CYCLES +! ;
: SUB-OUT { value port -- }
 value port SUB-DISK-PPI-OUT WRAP-PENDING SUB-WAIT @ CYCLES +!
 port 255 AND $FD = IF 1 SUB-WRITES +! STOP-AFTER @ SUB-WRITES @ = IF SCHED-STOP THEN THEN ;
: MAIN-IN { port -- value } port 255 AND $FE = IF 1 POLLS +! THEN port MAIN-DISK-PPI-IN ;
: SUB-IN { port -- value } port 255 AND $FE = IF 1 POLLS +! THEN port SUB-DISK-PPI-IN ;
: MACHINE ( -- )
 MAIN-RAM 65536 $CC FILL SUB-RAM 65536 $CC FILL MAIN-PROGRAM SUB-PROGRAM
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH
 MAIN-PPI PPI-INIT SUB-PPI PPI-INIT MAIN-PPI SUB-PPI LINK DISK-PPI-LINK-INIT LINK DISK-PPI-ATTACH
 4 0 DO ['] MAIN-OUT $FC I + MAIN-OUT! ['] SUB-OUT $FC I + SUB-OUT!
 ['] MAIN-IN $FC I + MAIN-IN! ['] SUB-IN $FC I + SUB-IN! LOOP
 0 LOG-COUNT ! 0 PENDING-MAX ! 0 SUB-WRITES ! 0 POLLS ! ;
: PREPARE ( -- ) ['] MACHINE SCHED-RESET ;
: BOTH-HALTED ( -- flag ) MAIN-CPU HALTED R.A - + @ SUB-CPU HALTED R.A - + @ AND 0<> ;
: FINISH { | steps -- }
 0 TO steps
 BEGIN BOTH-HALTED 0= SCHED-STOPPED @ 0= AND steps 300000 < AND WHILE
  SCHED-STEP steps 1+ TO steps
 REPEAT
 steps 300000 < TRUE S" protocol bounded instruction progress" CHECK ;
: DATA-CHECK ( -- )
 BOTH-HALTED TRUE S" both real Z80 programs complete protocol and HALT" CHECK
 1024 0 DO
  SUB-RAM $8000 + I + C@ I 255 AND 4 I 8 RSHIFT - XOR S" SUB receives ordered round-tagged MAIN sequence" CHECK
  MAIN-RAM $8000 + I + C@ I 255 AND 4 I 8 RSHIFT - XOR $A5 XOR S" MAIN receives corresponding XOR response" CHECK
 LOOP
 SUB-WRITES @ 1024 S" exactly one reply per transaction" CHECK
 MAIN-RAM $7FFF + C@ $CC S" main log leading guard" CHECK MAIN-RAM $8400 + C@ $CC S" main log trailing guard" CHECK
 SUB-RAM $7FFF + C@ $CC S" sub log leading guard" CHECK SUB-RAM $8400 + C@ $CC S" sub log trailing guard" CHECK
 E-COUNT @ 0 S" all final handshake notifications delivered" CHECK
 2 0 LINK DISK-PPI-MAILBOX@ 2DROP
 2 MAIN-PPI PPI-OUTPUT@ $F0 AND 0 S" final READY low" CHECK
 2 SUB-PPI PPI-OUTPUT@ $F0 AND 0 S" final ACK low" CHECK
 POLLS @ 4096 >= TRUE S" protocol actually polls both high and low phases" CHECK ;
: SAVE-RESULT ( -- )
 CPU-FLUSH MAIN-CPU SAVED-MAIN /CPU MOVE SUB-CPU SAVED-SUB /CPU MOVE
 MAIN-RAM $8000 + SAVED-MAIN-LOG 1024 MOVE SUB-RAM $8000 + SAVED-SUB-LOG 1024 MOVE ;
: SAME-RESULT ( -- )
 CPU-FLUSH MAIN-CPU /CPU SAVED-MAIN /CPU COMPARE 0 S" tracing preserves complete MAIN CPU result and time" CHECK
 SUB-CPU /CPU SAVED-SUB /CPU COMPARE 0 S" tracing preserves complete SUB CPU result and time" CHECK
 MAIN-RAM $8000 + 1024 SAVED-MAIN-LOG 1024 COMPARE 0 S" tracing preserves MAIN bytes" CHECK
 SUB-RAM $8000 + 1024 SAVED-SUB-LOG 1024 COMPARE 0 S" tracing preserves SUB bytes" CHECK ;
: LOG-CHECK { | previous-time previous-side previous-id time applied payload side port value mask delay -- }
 -1 TO previous-time -1 TO previous-side -1 TO previous-id 0 MAX-DELAY ! 0 DELAYED !
 LOG-COUNT @ 6150 S" six mode publications plus six notifications per full transaction" CHECK
 LOG-COUNT @ 0 DO
  DELIVERIES I /LOG * + DUP @ TO time DUP CELL+ @ TO applied
  DUP 2 CELLS + @ TO payload 3 CELLS + @ { id -- }
  payload DISK-PPI-UNPACK TO side TO port TO mask TO value
  time previous-time >= TRUE S" delivery occurrence is globally ordered" CHECK
  time previous-time = IF side previous-side >= TRUE S" same-time source-device ordering" CHECK
   side previous-side = IF id previous-id > TRUE S" same source keeps registration serial order" CHECK THEN
  THEN
  applied time >= TRUE S" actual application never precedes occurrence" CHECK
  applied time - TO delay delay MAX-DELAY @ MAX MAX-DELAY ! delay IF 1 DELAYED +! THEN
  time TO previous-time side TO previous-side id TO previous-id
 LOOP
 PENDING-MAX @ 3 >= TRUE S" multi-publication event batch was actually pending" CHECK
 DELAYED @ 0> TRUE S" test observes actual deferred delivery" CHECK
 ." protocol log: " LOG-COUNT @ . ." events, " POLLS @ . ." polls, pending-max " PENDING-MAX @ .
 ." max-delay-ns " MAX-DELAY @ . CR ;
: TEST-LONG ( -- )
 0 MAIN-WAIT ! 0 SUB-WAIT ! -1 STOP-AFTER ! FALSE LOGGING ! PREPARE FINISH DATA-CHECK SAVE-RESULT
 TRUE LOGGING ! PREPARE FINISH DATA-CHECK SAME-RESULT LOG-CHECK ;
: TEST-WAIT ( -- )
 17 MAIN-WAIT ! 11 SUB-WAIT ! FALSE LOGGING ! PREPARE FINISH DATA-CHECK SAVE-RESULT
 TRUE LOGGING ! PREPARE FINISH DATA-CHECK SAME-RESULT LOG-CHECK ;
: TEST-STOP-RESUME ( -- )
 37 STOP-AFTER ! PREPARE FINISH
 SCHED-STOPPED @ TRUE S" protocol stops after chosen reply OUT" CHECK
 SUB-WRITES @ 37 S" stop occurs at exact transfer count" CHECK
 E-COUNT @ 0> TRUE S" stop retains in-flight data notification" CHECK
 MAIN-RAM $8000 + 36 + C@ $CC S" stopped response has not been acknowledged or read" CHECK
 SCHED-STEPS @ { stopped-steps -- } E-COUNT @ { pending -- }
 SCHED-NOW @ 1000000 + SCHED-RUN
 SCHED-STEPS @ stopped-steps S" stopped protocol runs no extra CPU instruction" CHECK
 E-COUNT @ pending S" stopped protocol retains exact pending queue" CHECK
 SCHED-CONTINUE -1 STOP-AFTER ! FINISH DATA-CHECK SAME-RESULT LOG-CHECK ;
: TEST-MID-RESET ( -- )
 37 STOP-AFTER ! PREPARE FINISH E-LAST-SERIAL @ { old-id -- }
 E-COUNT @ 0> TRUE S" reset scenario actually has stale pending work" CHECK
 -1 STOP-AFTER ! PREPARE
 E-COUNT @ 0 S" machine reset clears in-flight protocol events" CHECK
 E-LAST-SERIAL @ old-id S" queue reset does not recycle event identities" CHECK
 MAIN-RAM $8000 + C@ $CC S" reset clears previous main response log" CHECK
 SUB-RAM $8000 + C@ $CC S" reset clears previous sub receive log" CHECK
 FINISH DATA-CHECK SAME-RESULT LOG-CHECK
 DELIVERIES 3 CELLS + @ old-id > TRUE S" restarted protocol only uses new event identities" CHECK ;
: TEST-ERROR-RESET ( -- )
 2 FAIL-AT ! PREPARE ['] FINISH CATCH -7796 S" real protocol delivery callback error propagates" CHECK
 LOG-COUNT @ 2 S" failed delivery is not logged successful" CHECK
 SCHED-EVENTS @ 2 S" failed event is not counted successful" CHECK
 E-COUNT @ 3 S" failed popped event leaves later source batch pending" CHECK
 CPU-RUNNING @ 0 S" event exception leaves no CPU execution guard" CHECK
 SCHED-RUNNING @ 0 S" event exception releases scheduler guard" CHECK
 LINK DPL>ORIGIN + @ 0 S" event exception leaves source origin idle" CHECK
 E-LAST-SERIAL @ { old-id -- }
 -1 FAIL-AT ! PREPARE E-COUNT @ 0 S" exception recovery reset removes old pending batch" CHECK
 FINISH DATA-CHECK SAME-RESULT LOG-CHECK
 DELIVERIES 3 CELLS + @ old-id > TRUE S" error recovery cannot replay stale event identity" CHECK ;
TEST-LONG TEST-WAIT TEST-STOP-RESUME TEST-MID-RESET TEST-ERROR-RESET TEST-END BYE
