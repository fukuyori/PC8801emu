\ Physical toggle aggregation and history-free snapshots; no GUI/ROM.
INCLUDE ./../../src/keyboard-pump.fs
INCLUDE ./../../src/keyboard-profile.fs
INCLUDE ./../../src/keyboard-io.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-EVENTS ALSO PC88-SCHED ALSO PC88-HOST
ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-NATIVE ALSO PC88-KEYBOARD-CONTROL
ALSO PC88-KEYBOARD-PROFILE ALSO PC88-KEYBOARD-PUMP ALSO PC88-KEYBOARD-IO ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE KEYS /KEYBOARD ALLOT CREATE BACK /KEYBOARD ALLOT CREATE HOST /KEYBOARD-HOST ALLOT
CREATE CONTROL /KEYBOARD-CONTROL ALLOT CONTROL /KEYBOARD-CONTROL ERASE
CREATE NAT /KEYBOARD-NATIVE ALLOT CREATE PUMP /KEYBOARD-PUMP ALLOT PUMP /KEYBOARD-PUMP ERASE
CREATE BIND /KEYBOARD-IO ALLOT CREATE PROFILE 256 ALLOT
CREATE RAW 128 CELLS ALLOT VARIABLE RAW-COUNT VARIABLE RAW-POS VARIABLE ACKS
CREATE BITMAP 32 ALLOT CREATE OLD-ROWS 16 ALLOT
CREATE OBSERVED 32 CELLS ALLOT VARIABLE EDGES VARIABLE OBSERVER-THROW
VARIABLE TARGET VARIABLE EVENT-SCAN VARIABLE EVENT-ALIAS VARIABLE ROW VARIABLE MASK
: RAW+ ( scan kind -- ) RAW RAW-COUNT @ 2* CELLS + DUP >R CELL+ ! R> ! 1 RAW-COUNT +! ;
: NEXT-RAW ( -- scan kind true | false )
 RAW-POS @ RAW-COUNT @ >= IF FALSE EXIT THEN
 RAW RAW-POS @ 2* CELLS + DUP @ SWAP CELL+ @ 1 RAW-POS +! TRUE ;
: RESYNC-RAW ( dest -- ) BITMAP SWAP 32 MOVE 1 ACKS +! ;
: AVAILABLE ( -- flag ) TRUE ;
: FRESH ( -- )
 KIO-BINDING @ ?DUP IF KIO-DETACH THEN
 PUMP KIP>MAGIC + @ KIP-MAGIC = IF PUMP KIP-DETACH THEN
 CONTROL KI>MAGIC + @ KI-MAGIC = IF CONTROL KI-RESET THEN
 E-RESET MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH SCHED-INIT
 KEYS KB-INIT BACK KB-INIT HOST /KEYBOARD-HOST ERASE NAT /KEYBOARD-NATIVE ERASE
 KEYS HOST KH-INIT HOST KP-USE-US-PHYSICAL HOST NAT KN-INIT
 KEYS BACK CONTROL KI-INIT CONTROL NAT PUMP KIP-INIT CONTROL BIND KIO-INIT BIND KIO-ATTACH
 ['] NEXT-RAW IS KN-NEXT ['] RESYNC-RAW IS KN-RESYNC ['] AVAILABLE IS KN-AVAILABLE?
 0 RAW-COUNT ! 0 RAW-POS ! 0 ACKS ! 0 EDGES ! FALSE OBSERVER-THROW ! BITMAP 32 ERASE ;
: NPOLL ( -- ) 256 PUMP KIP-NATIVE-POLL DROP ;
: DISPATCH ( -- ) CONTROL KI>ISSUED-AT + @ SCHED-RUN ;
: STEP ( context -- ) DUP CPU-SELECT CYCLES @ 1+ SWAP CPU-RUN ;
: MAIN-IN { row -- byte }
 $DB MAIN-RAM $9000 + C! row MAIN-RAM $9001 + C!
 MAIN-CPU CPU-SELECT $9000 R.PC ! $AB R.A ! CPU-FLUSH MAIN-CPU STEP MAIN-CPU CPU-SELECT R.A @ ;
: SELECT-TARGET { id scan alias-scan -- }
 id TARGET ! scan EVENT-SCAN ! alias-scan EVENT-ALIAS !
 id 8 / ROW ! 1 id 7 AND LSHIFT MASK !
 KP-US-PHYSICAL-MAP DROP PROFILE 256 MOVE id PROFILE alias-scan + C! PROFILE 256 HOST KH-MAP! ;
: BIT! ( scan -- ) DUP 8 / BITMAP + SWAP 7 AND 1 SWAP LSHIFT OVER C@ OR SWAP C! ;
: TOGGLE-CASE { id scan alias-scan -- }
 FRESH id scan alias-scan SELECT-TARGET KIP-NATIVE PUMP KIP-SOURCE!
 scan 1 RAW+ alias-scan 1 RAW+ scan 1 RAW+ scan 2 RAW+ alias-scan 2 RAW+ NPOLL
 id HOST KH-COUNT@ 0 S" physical toggle sources all released" CHECK
 id KEYS KB-HELD? TRUE S" first aggregate down leaves virtual ON" CHECK
 CONTROL KI-PENDING 1 S" repeats alias and ups add no virtual transition" CHECK
 ROW @ BACK KB-ROW@ 255 S" pending ON not leaked into backend" CHECK
 DISPATCH ROW @ MAIN-IN 255 MASK @ XOR S" virtual ON delivered to actual CPU row" CHECK
 alias-scan 1 RAW+ scan 1 RAW+ alias-scan 2 RAW+ scan 2 RAW+ NPOLL
 id KEYS KB-HELD? FALSE S" next aggregate down turns virtual OFF" CHECK
 CONTROL KI-PENDING 1 S" second complete chord creates exactly one OFF event" CHECK
 DISPATCH ROW @ MAIN-IN 255 S" virtual OFF delivered to actual CPU" CHECK
 HOST KH-ALL-UP? TRUE S" all-up includes virtual OFF after second chord" CHECK ;
: TEST-ALIASES ( -- ) 69 63 65 TOGGLE-CASE 87 64 66 TOGGLE-CASE ;
: TEST-SNAPSHOT ( -- )
 FRESH 69 63 65 SELECT-TARGET KIP-NATIVE PUMP KIP-SOURCE!
 63 BIT! 65 BIT! 4 BIT! 0 3 RAW+ NPOLL
 ACKS @ 1 S" snapshot passed through KN once" CHECK
 KB-KANA HOST KH-COUNT@ 2 S" snapshot rebuilds both physical toggle sources" CHECK
 KB-KANA KEYS KB-HELD? FALSE S" unknown snapshot down does not fabricate toggle history" CHECK
 CONTROL KI-PENDING 1 S" snapshot only sends momentary A press" CHECK
 DISPATCH 8 MAIN-IN 255 S" unknown toggle remains OFF in backend" CHECK 2 MAIN-IN $FD S" momentary snapshot is delivered" CHECK
 63 1 RAW+ 65 1 RAW+ NPOLL CONTROL KI-PENDING 0 S" repeated down after snapshot not a new toggle" CHECK
 63 2 RAW+ 65 2 RAW+ 4 2 RAW+ NPOLL DISPATCH
 63 1 RAW+ 63 2 RAW+ NPOLL DISPATCH 8 MAIN-IN $DF S" release then new down is a known toggle" CHECK
 BITMAP 32 ERASE 0 3 RAW+ NPOLL
 KB-KANA KEYS KB-HELD? TRUE S" focus-style all-up snapshot preserves virtual latch" CHECK
 KB-KANA HOST KH-COUNT@ 0 S" focus all-up clears physical count only" CHECK
 CONTROL KI-PENDING 0 S" preserved virtual latch emits no duplicate notification" CHECK
 8 MAIN-IN $DF S" preserved latch remains visible to CPU" CHECK
 63 BIT! 0 3 RAW+ NPOLL 63 2 RAW+ NPOLL
 KB-KANA KEYS KB-HELD? TRUE S" unknown snapshot press then release cannot erase known ON" CHECK
 63 1 RAW+ 63 2 RAW+ NPOLL DISPATCH 8 MAIN-IN 255 S" next known down turns preserved latch OFF" CHECK ;
: SWITCH-HOST ( -- ) KIP-HOST PUMP KIP-SOURCE! ;
: REPROFILE ( -- ) HOST KP-USE-US-PHYSICAL ;
: TEST-SWITCH ( -- )
 FRESH KIP-NATIVE PUMP KIP-SOURCE! 64 1 RAW+ 64 2 RAW+ NPOLL DISPATCH
 ['] SWITCH-HOST CATCH KIP-STATE-ERROR S" source switch rejects virtual CAPS ON despite physical all-up" CHECK
 ['] REPROFILE CATCH KH-STATE-ERROR S" profile switch rejects virtual CAPS ON" CHECK
 64 1 RAW+ 64 2 RAW+ NPOLL DISPATCH SWITCH-HOST
 PUMP KIP>MODE + @ KIP-HOST S" OFF and drained stream may switch" CHECK
 HEADLESS-RESET ['] HEADLESS-INPUT IS HOST-INPUT
 100000 69 TRUE HEADLESS-ADD-INPUT 100000 69 TRUE HEADLESS-ADD-INPUT 100000 87 TRUE HEADLESS-ADD-INPUT
 100000 256 PUMP KIP-HOST-POLL 3 S" HEADLESS consumes explicit virtual states" CHECK
 100000 SCHED-RUN 8 MAIN-IN $DF S" repeated virtual TRUE does not toggle KANA" CHECK
 10 MAIN-IN $7F S" HEADLESS virtual CAPS ON" CHECK
 200000 69 FALSE HEADLESS-ADD-INPUT 200000 87 FALSE HEADLESS-ADD-INPUT
 200000 256 PUMP KIP-HOST-POLL DROP 200000 SCHED-RUN
 8 MAIN-IN 255 S" HEADLESS false directly clears KANA" CHECK 10 MAIN-IN 255 S" HEADLESS false directly clears CAPS" CHECK ;
: CAPTURE { id pressed host -- }
 id OBSERVED EDGES @ 3 * CELLS + ! pressed OBSERVED EDGES @ 3 * 1+ CELLS + !
 id host KH-COUNT@ OBSERVED EDGES @ 3 * 2 + CELLS + ! 1 EDGES +!
 id host KH-KEYBOARD@ KB-HELD? pressed S" observer sees virtual state already committed" CHECK
 OBSERVER-THROW @ IF -7774 THROW THEN ;
: PHYSICAL ( -- ) EVENT-SCAN @ KH-PRESS HOST KH-EVENT ;
: TEST-OBSERVER ( -- )
 FRESH 69 63 65 SELECT-TARGET ['] CAPTURE HOST KH-SINK!
 PHYSICAL 63 KH-PRESS HOST KH-EVENT 63 KH-RELEASE HOST KH-EVENT
 PHYSICAL 63 KH-RELEASE HOST KH-EVENT
 EDGES @ 2 S" observer receives only two virtual transitions" CHECK
 OBSERVED CELL+ @ TRUE S" first aggregate down observer ON" CHECK OBSERVED 4 CELLS + @ FALSE S" second down observer OFF" CHECK
 OBSERVED 2 CELLS + @ 1 S" ON observer physical count1" CHECK OBSERVED 5 CELLS + @ 1 S" OFF observer still physical count1" CHECK
 TRUE OBSERVER-THROW ! ['] PHYSICAL CATCH -7774 S" toggle observer original error propagated" CHECK
 KB-KANA KEYS KB-HELD? TRUE S" throw leaves virtual ON committed" CHECK
 KB-KANA HOST KH-COUNT@ 1 S" throw leaves physical source committed" CHECK
 HOST KH-FAILED? TRUE S" observer failure sticky" CHECK HOST KH>BUSY + @ FALSE S" observer guard released" CHECK ;
: TEST-OFF-OBSERVER-FAIL ( -- )
 FRESH 87 64 66 SELECT-TARGET ['] CAPTURE HOST KH-SINK!
 PHYSICAL 64 KH-RELEASE HOST KH-EVENT
 KB-CAPS KEYS KB-HELD? TRUE S" OFF exception fixture starts with known virtual ON" CHECK
 TRUE OBSERVER-THROW ! ['] PHYSICAL CATCH -7774 S" OFF observer original exception retained" CHECK
 KB-CAPS KEYS KB-HELD? FALSE S" OFF observer throw retains committed virtual FALSE" CHECK
 KB-CAPS HOST KH-COUNT@ 1 S" OFF observer throw retains physical count1" CHECK
 64 HOST KH-HELD? TRUE S" OFF observer throw retains physical held source" CHECK
 HOST KH-FAILED? TRUE S" OFF observer exception sticky FAILED" CHECK
 HOST KH>BUSY + @ FALSE S" OFF observer guard released" CHECK
 OBSERVED 4 CELLS + @ FALSE S" failing OFF observer received virtual FALSE" CHECK ;
: TEST-CAPS-UNKNOWN-SNAPSHOT ( -- )
 FRESH 87 64 66 SELECT-TARGET KIP-NATIVE PUMP KIP-SOURCE!
 64 BIT! 66 BIT! 0 3 RAW+ NPOLL
 KB-CAPS HOST KH-COUNT@ 2 S" unknown CAPS snapshot rebuilds both physical sources" CHECK
 KB-CAPS KEYS KB-HELD? FALSE S" unknown CAPS down snapshot does not invent virtual ON" CHECK
 CONTROL KI-PENDING 0 S" unknown CAPS snapshot emits no virtual edge" CHECK
 64 1 RAW+ 66 1 RAW+ NPOLL CONTROL KI-PENDING 0 S" CAPS repeat after snapshot does not toggle" CHECK
 64 2 RAW+ NPOLL KB-CAPS HOST KH-COUNT@ 1 S" first CAPS alias release retains other source" CHECK
 66 2 RAW+ NPOLL KB-CAPS HOST KH-COUNT@ 0 S" final CAPS release reaches physical all-up" CHECK
 KB-CAPS KEYS KB-HELD? FALSE S" unknown CAPS release leaves virtual OFF" CHECK
 66 1 RAW+ 66 2 RAW+ NPOLL
 KB-CAPS KEYS KB-HELD? TRUE S" new known CAPS down toggles virtual ON" CHECK
 CONTROL KI-PENDING 1 S" known CAPS down creates exactly one event" CHECK
 DISPATCH 10 MAIN-IN $7F S" known CAPS transition reaches actual CPU row" CHECK ;
: TEST-FULL-AND-COLD ( -- )
 FRESH KIP-NATIVE PUMP KIP-SOURCE!
 16 0 DO 0 17 TRUE CONTROL KI-ADD DROP LOOP 64 1 RAW+
 ['] NPOLL CATCH KI-FULL-ERROR S" postcommit toggle queue-full retains original error" CHECK
 KB-CAPS KEYS KB-HELD? TRUE S" failed queue does not roll virtual latch back" CHECK
 KB-CAPS BACK KB-HELD? FALSE S" missing toggle notification does not leak front" CHECK
 HOST KH-FAILED? TRUE S" toggle queue-full faults KH" CHECK CONTROL KI-FAILED? TRUE S" toggle queue-full faults KI" CHECK
 SCHED-STOPPED @ TRUE S" toggle queue-full stops chain" CHECK
 PUMP KIP-DETACH CONTROL KI-RESET KEYS HOST KH-INIT
 KB-KANA KEYS KB-HELD? FALSE S" cold KH INIT clears KANA" CHECK KB-CAPS KEYS KB-HELD? FALSE S" cold KH INIT clears CAPS" CHECK ;
: TEST-FOCUS-BOTH ( -- )
 FRESH KIP-NATIVE PUMP KIP-SOURCE!
 63 1 RAW+ 63 2 RAW+ 64 1 RAW+ 64 2 RAW+ 225 1 RAW+ 4 1 RAW+ NPOLL DISPATCH
 BITMAP 32 ERASE 0 3 RAW+ NPOLL CONTROL KI-PENDING 2 S" focus all-up emits only A and SHIFT release" CHECK
 KB-KANA HOST KH-COUNT@ 0 S" focus physical KANA all-up" CHECK KB-CAPS HOST KH-COUNT@ 0 S" focus physical CAPS all-up" CHECK
 DISPATCH 8 MAIN-IN $DF S" focus releases SHIFT but retains KANA" CHECK
 10 MAIN-IN $7F S" focus retains CAPS" CHECK 2 MAIN-IN 255 S" focus releases momentary letter" CHECK ;
: TEST-SNAPSHOT-PREFIX ( -- )
 FRESH KIP-NATIVE PUMP KIP-SOURCE! 63 1 RAW+ 63 2 RAW+ NPOLL DISPATCH
 15 0 DO 1 20 TRUE CONTROL KI-ADD DROP LOOP
 4 BIT! 5 BIT! 6 BIT! 0 3 RAW+
 ['] NPOLL CATCH KI-FULL-ERROR S" snapshot notification fails after successful prefix" CHECK
 KB-KANA KEYS KB-HELD? TRUE S" partial notification preserves saved virtual latch" CHECK
 KB-KANA BACK KB-HELD? TRUE S" known backend latch retained during snapshot failure" CHECK
 2 KEYS KB-ROW@ $F1 S" whole momentary snapshot committed before prefix observer failure" CHECK
 KB-A HOST KH-COUNT@ 1 S" snapshot count A committed" CHECK KB-B HOST KH-COUNT@ 1 S" snapshot count B committed" CHECK
 KB-C HOST KH-COUNT@ 1 S" snapshot count C committed" CHECK
 CONTROL KI-PENDING 16 S" prior15 plus first snapshot event kept" CHECK
 HOST KH-FAILED? TRUE S" partial snapshot faults host" CHECK CONTROL KI-FAILED? TRUE S" partial snapshot faults queue" CHECK
 HOST KH>BUSY + @ FALSE S" snapshot host guard clear after throw" CHECK
 NAT KN>BUSY + @ FALSE S" snapshot native guard clear after throw" CHECK ;
TEST-ALIASES TEST-SNAPSHOT TEST-SWITCH TEST-OBSERVER TEST-OFF-OBSERVER-FAIL TEST-CAPS-UNKNOWN-SNAPSHOT
TEST-FULL-AND-COLD TEST-FOCUS-BOTH TEST-SNAPSHOT-PREFIX
BIND KIO-DETACH PUMP KIP-DETACH CONTROL KI-RESET
TEST-END BYE
