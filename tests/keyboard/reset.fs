\ Synthetic native snapshot/reset boundary; no real window or private data. MIT.
INCLUDE ./../../src/keyboard-pump.fs
INCLUDE ./../../src/keyboard-io.fs
INCLUDE ./../../src/host-window.fs
INCLUDE ./../../src/keyboard-reset.fs
INCLUDE ./../support/assert.fs
ONLY FORTH DEFINITIONS ALSO PC88-EVENTS
: CLEAR-TEST-QUEUE ( -- ) E-RESET ;
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-SCHED
ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-NATIVE ALSO PC88-KEYBOARD-CONTROL
ALSO PC88-KEYBOARD-PUMP ALSO PC88-KEYBOARD-IO ALSO PC88-HOST-WINDOW
ALSO PC88-KEYBOARD-LIFECYCLE ALSO PC88-KEYBOARD-RESET ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE RT-F /KEYBOARD ALLOT CREATE RT-B /KEYBOARD ALLOT CREATE RT-H /KEYBOARD-HOST ALLOT
CREATE RT-N /KEYBOARD-NATIVE ALLOT CREATE RT-K /KEYBOARD-CONTROL ALLOT CREATE RT-P /KEYBOARD-PUMP ALLOT
CREATE RT-IOB /KEYBOARD-IO ALLOT CREATE RT-W /HOST-WINDOW ALLOT CREATE RT-STAGING 4 ALLOT
CREATE RT-L /KL ALLOT CREATE RT-R /KR ALLOT CREATE RT-MAP 256 ALLOT CREATE RT-BITS 32 ALLOT
CREATE RT-RAW 64 CELLS ALLOT VARIABLE RT-RAW-COUNT VARIABLE RT-RAW-POS VARIABLE RT-ACKS VARIABLE RT-ACK-ERROR
VARIABLE RT-OLD-GEN VARIABLE RT-NATIVE-CALLS VARIABLE RT-SINK-CALLS
: RT-YES ( -- flag ) TRUE ; : RT-NO-OPEN ( width height -- ) 2DROP ; : RT-NO-CLOSE ( -- ) ; : RT-CLOSES ( -- n ) 0 ;
: RT-OLD-SINK ( id pressed host -- ) 2DROP DROP 1 RT-SINK-CALLS +! ;
: RT-FOREIGN-IN ( port -- byte ) DROP $42 ;
: RT-NEXT ( -- scan kind true | false )
 1 RT-NATIVE-CALLS +! RT-RAW-POS @ RT-RAW-COUNT @ >= IF FALSE EXIT THEN
 RT-RAW RT-RAW-POS @ 2* CELLS + DUP @ SWAP CELL+ @ 1 RT-RAW-POS +! TRUE ;
: RT-ADD-RAW ( scan kind -- ) RT-RAW RT-RAW-COUNT @ 2* CELLS + DUP >R CELL+ ! R> ! 1 RT-RAW-COUNT +! ;
: RT-RESYNC ( bitmap -- ) RT-BITS SWAP 32 MOVE RT-RAW-COUNT @ RT-RAW-POS ! 1 RT-ACKS +!
 RT-ACK-ERROR @ IF -7780 THROW THEN ;
: BIT+ ( scan -- ) DUP 3 RSHIFT RT-BITS + SWAP 7 AND 1 SWAP LSHIFT OVER C@ OR SWAP C! ;
: RT-INIT-CPUS ( -- ) MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT MAIN-IO-ATTACH SUB-IO-ATTACH ;
: RT-FRESH ( -- )
 \ All global owners/events here belong to this artificial fixture. Do not use
 \ this disposal shortcut as an application reset or lost-ID recovery API.
 CLEAR-TEST-QUEUE 0 KI-BINDING ! 0 KIO-BINDING ! 0 HW-OWNER ! 0 HW-BINDING !
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE RT-INIT-CPUS IO-RESET MAIN-IO-ATTACH SCHED-INIT
 RT-F KB-INIT RT-B KB-INIT RT-F RT-H KH-INIT KH-COMMON-MAP@ DROP RT-MAP 256 MOVE
 KB-KANA RT-MAP 63 + C! KB-CAPS RT-MAP 64 + C! KB-CTRL RT-MAP 224 + C! KB-CTRL RT-MAP 228 + C!
 KB-SHIFT RT-MAP 225 + C! RT-MAP 256 RT-H KH-MAP! ['] RT-OLD-SINK RT-H KH-SINK! RT-H RT-N KN-INIT
 RT-K /KEYBOARD-CONTROL ERASE RT-P /KEYBOARD-PUMP ERASE RT-F RT-B RT-K KI-INIT
 RT-K RT-N RT-P KIP-INIT KIP-NATIVE RT-P KIP-SOURCE! RT-K RT-IOB KIO-INIT RT-IOB KIO-ATTACH
 RT-W /HOST-WINDOW ERASE 1 1 RT-STAGING 4 RT-W HW-INIT
 ['] RT-YES IS HW-NATIVE-AVAILABLE? ['] RT-NO-OPEN IS HW-NATIVE-OPEN
 ['] RT-NO-CLOSE IS HW-NATIVE-CLOSE ['] RT-CLOSES IS HW-NATIVE-CLOSES RT-W HW-OPEN
 ['] RT-YES IS KN-AVAILABLE? ['] RT-NEXT IS KN-NEXT ['] RT-RESYNC IS KN-RESYNC
 RT-L /KL ERASE RT-P RT-IOB RT-W RT-L KL-INIT RT-R /KR ERASE RT-L RT-R KR-INIT
 RT-BITS 32 ERASE 0 RT-RAW-COUNT ! 0 RT-RAW-POS ! 0 RT-ACKS ! 0 RT-ACK-ERROR ! 0 RT-NATIVE-CALLS ! 0 RT-SINK-CALLS !
 RT-K KI>GENERATION + @ RT-OLD-GEN ! ;
: RT-PREPARE ( -- ) RT-R KR-PREPARE ; : RT-REARM ( -- ) RT-R KR-REARM ;
: RT-GLOBAL-RESET ( -- ) ['] RT-INIT-CPUS SCHED-RESET ;
: RT-HELD-SNAPSHOT ( -- ) 4 BIT+ 224 BIT+ 228 BIT+ 225 BIT+ 63 BIT+ 64 BIT+ ;
: RT-SEED-TOGGLES ( -- ) 0 RT-K KI-MARK! 63 1 RT-H KH-EVENT 63 2 RT-H KH-EVENT 64 1 RT-H KH-EVENT 64 2 RT-H KH-EVENT ;
: RT-MAIN-READ { row -- byte }
 $DB MAIN-RAM C! row MAIN-RAM 1+ C! MAIN-CPU CPU-SELECT 0 R.PC ! CPU-FLUSH
 CYCLES @ 1+ MAIN-CPU CPU-RUN MAIN-CPU CPU-SELECT R.A @ ;
: TEST-CURRENT ( -- )
 RT-FRESH RT-SEED-TOGGLES 5 1 RT-ADD-RAW 5 2 RT-ADD-RAW 64 1 RT-ADD-RAW RT-HELD-SNAPSHOT
 KB-KANA RT-F KB-HELD? TRUE S" pre-reset KANA was on" CHECK KB-CAPS RT-F KB-HELD? TRUE S" pre-reset CAPS was on" CHECK
 RT-PREPARE RT-K KI-PENDING 0 S" old pending notifications cancelled" CHECK RT-P KIP>MODE + @ 0 S" old receipt stopped" CHECK
 RT-ACKS @ 0 S" prepare does not consume native state" CHECK RT-GLOBAL-RESET RT-REARM
 RT-ACKS @ 1 S" one atomic current-state snapshot" CHECK RT-RAW-POS @ RT-RAW-COUNT @ S" all old native history acknowledged" CHECK
 RT-SINK-CALLS @ 0 S" adoption sends no callbacks to restored old sink" CHECK
 RT-R KR-STAGE@ KR-ACTIVE S" reset input is ready" CHECK SCHED-STOPPED @ TRUE S" caller resumes whole machine explicitly" CHECK
 RT-K KI>GENERATION + @ RT-OLD-GEN @ 1+ S" new input generation exactly once" CHECK
 2 RT-F KB-ROW@ $FD S" front reflects current A held" CHECK 8 RT-F KB-ROW@ $3F S" CTRL SHIFT held but KANA off" CHECK
 10 RT-F KB-ROW@ $FF S" CAPS off" CHECK RT-F /KEYBOARD RT-B /KEYBOARD COMPARE 0 S" backend receives complete cloned matrix" CHECK
 2 RT-MAIN-READ $FD S" actual MAIN IN sees A immediately without new press" CHECK
 8 RT-MAIN-READ $3F S" actual MAIN IN sees modifiers and cleared KANA" CHECK
 10 RT-MAIN-READ $FF S" actual MAIN IN sees cleared CAPS" CHECK
 256 RT-P KIP-NATIVE-POLL 0 S" old raw toggle and short tap not replayed" CHECK
 KB-CTRL RT-H KH-COUNT@ 2 S" both physical Ctrl sources reconstructed" CHECK
 63 RT-H KH-HELD? TRUE S" held toggle physical source retained" CHECK
 63 1 RT-ADD-RAW 256 RT-P KIP-NATIVE-POLL DROP KB-KANA RT-F KB-HELD? FALSE S" duplicate held toggle does not re-enable" CHECK
 63 2 RT-ADD-RAW 63 1 RT-ADD-RAW 256 RT-P KIP-NATIVE-POLL DROP KB-KANA RT-F KB-HELD? TRUE S" new press after release toggles on" CHECK
 SCHED-CONTINUE 100000 SCHED-RUN KB-KANA RT-B KB-HELD? TRUE S" new toggle delivered normally" CHECK
 224 2 RT-ADD-RAW 256 RT-P KIP-NATIVE-POLL DROP KB-CTRL RT-F KB-HELD? TRUE S" other Ctrl keeps key down" CHECK
 228 2 RT-ADD-RAW 256 RT-P KIP-NATIVE-POLL DROP SCHED-CONTINUE 200000 SCHED-RUN
 KB-CTRL RT-B KB-HELD? FALSE S" final Ctrl release delivered" CHECK ;
: TEST-FAILED-CHAIN ( -- )
 RT-FRESH RT-SEED-TOGGLES -7781 RT-K KI-FAULT TRUE RT-H KH>FAILED + ! -7782 RT-H KH>LAST-ERROR + !
 RT-HELD-SNAPSHOT RT-PREPARE RT-GLOBAL-RESET RT-REARM RT-K KI-FAILED? FALSE S" explicit reset reconstructs KI" CHECK
 RT-H KH-FAILED? FALSE S" explicit reset reconstructs KH" CHECK
 RT-R KR>OLD-KI-ERROR + @ -7781 S" old KI diagnostic retained in checkpoint" CHECK
 RT-R KR>OLD-KH-ERROR + @ -7782 S" old host diagnostic retained in checkpoint" CHECK
 KB-KANA RT-B KB-HELD? FALSE S" failure recovery does not retain old toggle" CHECK ;
: TEST-POST-ACK-FAILURE ( -- )
 RT-FRESH RT-HELD-SNAPSHOT RT-PREPARE RT-GLOBAL-RESET TRUE RT-ACK-ERROR !
 ['] RT-REARM CATCH -7780 S" original snapshot transport error retained" CHECK
 RT-ACKS @ 1 S" snapshot failure can follow irreversible acknowledgement" CHECK
 RT-R KR-FAILED-STAGE@ KR-CAPTURING S" error records adoption stage" CHECK
 RT-R KR-ERROR@ -7780 S" checkpoint keeps original error" CHECK
 SCHED-STOPPED @ TRUE S" failed reset remains stopped" CHECK RT-K KI>READY + @ FALSE S" failed reset input not ready" CHECK
 KI-BINDING @ 0 S" failed reset has no KI binding" CHECK KIO-BINDING @ 0 S" failed reset has no IO binding" CHECK
 RT-P KIP>MODE + @ 0 S" failed reset cannot consume more native events" CHECK
 RT-H KH>SINK + @ ['] RT-OLD-SINK S" old foreign sink restored on failure" CHECK
 ['] RT-REARM CATCH KR-STATE-ERROR S" failed adoption never automatically retries" CHECK RT-ACKS @ 1 S" no second acknowledgement" CHECK ;
: TEST-FOREIGN-AND-BASELINE ( -- )
 RT-FRESH ['] RT-FOREIGN-IN 3 MAIN-IN!
 ['] RT-PREPARE CATCH KR-OWNER-ERROR S" prepare refuses lost port ownership" CHECK RT-ACKS @ 0 S" clean refusal consumes no input" CHECK
 RT-FRESH RT-PREPARE RT-GLOBAL-RESET ['] RT-FOREIGN-IN 3 MAIN-IN!
 ['] RT-REARM CATCH KR-OWNER-ERROR S" rearm refuses newly installed foreign port" CHECK
 MAIN-IN-HANDLERS 3 CELLS + @ ['] RT-FOREIGN-IN S" foreign port never overwritten" CHECK RT-ACKS @ 0 S" foreign conflict found before snapshot" CHECK
 RT-FRESH RT-PREPARE RT-GLOBAL-RESET 123 KI-BINDING !
 ['] RT-REARM CATCH KR-OWNER-ERROR S" foreign input binding not detached" CHECK KI-BINDING @ 123 S" foreign global binding preserved" CHECK ;
: TEST-PROFILE-AND-GUARD ( -- )
 RT-FRESH 127 RT-MAP 4 + C! ['] RT-PREPARE CATCH KR-ARGUMENT-ERROR S" bad map refused before dearm" CHECK
 KIO-BINDING @ RT-IOB S" preflight refusal retains IO" CHECK RT-ACKS @ 0 S" no early ACK" CHECK
 RT-FRESH RT-PREPARE RT-GLOBAL-RESET KB-B RT-MAP 4 + C!
 ['] RT-REARM CATCH KR-OWNER-ERROR S" changed saved profile refused" CHECK RT-ACKS @ 0 S" no ACK for changed profile" CHECK
 RT-FRESH TRUE RT-R KR>BUSY + ! ['] RT-PREPARE CATCH KR-REENTRY-ERROR S" reset reentry refused" CHECK
 FALSE RT-R KR>BUSY + ! TRUE CPU-RUNNING ! ['] RT-PREPARE CATCH SCHED-STATE-ERROR S" reset inside CPU refused" CHECK
 FALSE CPU-RUNNING ! ;
VARIABLE RT-INJECT VARIABLE RT-FOREIGN-CALLS
: RT-NEW-SINK ( id pressed host -- ) 2DROP DROP 1 RT-FOREIGN-CALLS +! ;
: RT-RESYNC-CONFLICT ( bitmap -- )
 RT-RESYNC RT-INJECT @ CASE
 0 OF ['] RT-FOREIGN-IN 3 MAIN-IN! ENDOF
 1 OF 123 KIO-BINDING ! ENDOF
 2 OF ['] RT-NEW-SINK RT-H KH>SINK + ! ENDOF ENDCASE ;
: TEST-POST-ACK-OWNERS ( -- )
 3 0 DO RT-FRESH I RT-INJECT ! 0 RT-FOREIGN-CALLS ! RT-HELD-SNAPSHOT
  RT-PREPARE RT-GLOBAL-RESET ['] RT-RESYNC-CONFLICT IS KN-RESYNC
  ['] RT-REARM CATCH KR-OWNER-ERROR S" callback ownership change rejected after ACK" CHECK
  RT-ACKS @ 1 S" owner conflict can follow snapshot ACK" CHECK
  SCHED-STOPPED @ TRUE S" post-ACK owner conflict remains stopped" CHECK
  RT-K KI>READY + @ FALSE S" post-ACK conflict input inactive" CHECK
  I CASE
   0 OF MAIN-IN-HANDLERS 3 CELLS + @ ['] RT-FOREIGN-IN S" post-ACK foreign port preserved" CHECK ENDOF
   1 OF KIO-BINDING @ 123 S" post-ACK foreign binding preserved" CHECK ENDOF
   2 OF RT-H KH>SINK + @ ['] RT-NEW-SINK S" post-ACK foreign sink preserved" CHECK
    RT-FOREIGN-CALLS @ 0 S" snapshot does not notify foreign sink" CHECK ENDOF
  ENDCASE
 LOOP ;
: RT-SET-GENERATION { value -- }
 value RT-K KI>GENERATION + ! value RT-P KIP>GENERATION + ! value RT-IOB KIO>GENERATION + !
 value RT-L KL>GENERATION + ! value RT-R KR>GENERATION + ! ;
: TEST-COUNTERS-AND-REPEAT ( -- )
 RT-FRESH RT-OLD-GEN @ 0<> TRUE S" fixture has valid input generation" CHECK
 9223372036854775807 RT-SET-GENERATION
 ['] RT-PREPARE CATCH KI-SEQUENCE-ERROR S" generation increment preflight cannot wrap" CHECK
 RT-ACKS @ 0 S" generation refusal precedes native ACK" CHECK KIO-BINDING @ RT-IOB S" generation refusal retains attachment" CHECK
 RT-FRESH 9223372036854775807 RT-K KI>SEQUENCE + !
 ['] RT-PREPARE CATCH KI-SEQUENCE-ERROR S" exhausted sequence not reported recovered" CHECK RT-ACKS @ 0 S" sequence refusal consumes nothing" CHECK
 RT-FRESH RT-HELD-SNAPSHOT RT-PREPARE RT-GLOBAL-RESET RT-REARM
 63 2 RT-ADD-RAW 63 1 RT-ADD-RAW 256 RT-P KIP-NATIVE-POLL DROP
 KB-KANA RT-F KB-HELD? TRUE S" toggle can be on before second reset" CHECK
 RT-L RT-R KR-INIT RT-BITS 32 ERASE 4 BIT+ RT-PREPARE RT-GLOBAL-RESET RT-REARM
 RT-ACKS @ 2 S" two resets take two fresh snapshots" CHECK
 RT-K KI>GENERATION + @ RT-OLD-GEN @ 2 + S" two resets advance generation twice" CHECK
 8 RT-B KB-ROW@ $FF S" second reset clears released modifiers and toggles" CHECK
 2 RT-MAIN-READ $FD S" second reset still reflects currently held A" CHECK ;
: TEST-RESET-MANY-HELD ( -- )
 RT-FRESH 30 4 DO I BIT+ LOOP RT-PREPARE RT-GLOBAL-RESET RT-REARM
 RT-K KI-PENDING 0 S" reset clones26 held keys without16-slot fanout" CHECK
 2 RT-MAIN-READ $01 S" A through G down in actual input row2" CHECK
 3 RT-MAIN-READ 0 S" H through O down in actual input row3" CHECK
 4 RT-MAIN-READ 0 S" P through W down in actual input row4" CHECK
 5 RT-MAIN-READ $F8 S" X through Z down in actual input row5" CHECK
 RT-K KI-FAILED? FALSE S" full snapshot clone is not a failed event batch" CHECK ;
TEST-CURRENT TEST-FAILED-CHAIN TEST-POST-ACK-FAILURE TEST-FOREIGN-AND-BASELINE TEST-PROFILE-AND-GUARD
TEST-POST-ACK-OWNERS TEST-COUNTERS-AND-REPEAT TEST-RESET-MANY-HELD
DEPTH 0 S" reset tests leave stack balanced" CHECK TEST-END BYE
