INCLUDE ./../../src/keyboard-host.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE KEYS /KEYBOARD ALLOT CREATE KEYS-B /KEYBOARD ALLOT
CREATE HOST /KEYBOARD-HOST ALLOT HOST /KEYBOARD-HOST ERASE
CREATE HOST-B /KEYBOARD-HOST ALLOT HOST-B /KEYBOARD-HOST ERASE
CREATE EMPTY-HOST /KEYBOARD-HOST ALLOT EMPTY-HOST /KEYBOARD-HOST ERASE
CREATE OLD-HOST /KEYBOARD-HOST ALLOT CREATE OLD-KEYS /KEYBOARD ALLOT
CREATE OLD-B /KEYBOARD-HOST ALLOT CREATE OLD-KEYS-B /KEYBOARD ALLOT
CREATE PROFILE 256 ALLOT CREATE BAD-PROFILE 256 ALLOT
CREATE EDGES 1024 CELLS ALLOT VARIABLE EDGE-COUNT
VARIABLE QUERY-COUNT VARIABLE SINK-ERROR VARIABLE REQUEST-ID VARIABLE REQUEST-KIND
: RECORD { id pressed host -- }
 id EDGES EDGE-COUNT @ 2* CELLS + ! pressed EDGES EDGE-COUNT @ 2* 1+ CELLS + !
 1 EDGE-COUNT +!
 id host KH-COUNT@ pressed IF 1 ELSE 0 THEN S" observer sees committed aggregate count" CHECK
 id host KH-KEYBOARD@ KB-HELD? pressed S" observer sees committed matrix" CHECK
 host KH-FAILED? FALSE S" failure not set before observer returns" CHECK
 host KH>BUSY + @ TRUE S" observer called with mutation guard" CHECK
 1 QUERY-COUNT +! ;
: FRESH ( -- )
 KEYS KB-INIT KEYS-B KB-INIT KEYS HOST KH-INIT KEYS-B HOST-B KH-INIT
 0 EDGE-COUNT ! 0 QUERY-COUNT ! ['] RECORD HOST KH-SINK!
 PROFILE 256 KH-UNMAPPED FILL BAD-PROFILE 256 KH-UNMAPPED FILL ;
: SAVE-ALL ( -- ) HOST OLD-HOST /KEYBOARD-HOST MOVE KEYS OLD-KEYS /KEYBOARD MOVE ;
: SAME-ALL ( -- )
 HOST /KEYBOARD-HOST OLD-HOST /KEYBOARD-HOST COMPARE 0 S" whole host state preserved" CHECK
 KEYS /KEYBOARD OLD-KEYS /KEYBOARD COMPARE 0 S" whole matrix preserved" CHECK ;
: P ( scan -- ) KH-PRESS HOST KH-EVENT ;
: R ( scan -- ) KH-RELEASE HOST KH-EVENT ;
: TEST-COMMON-MAP ( -- )
 FRESH 26 0 DO I 4 + HOST KH-MAP TRUE S" common alphabet mapped" CHECK I KB-A + S" alphabet position" CHECK LOOP
 9 0 DO I 30 + HOST KH-MAP TRUE S" digit mapped" CHECK I KB-1 + S" digit position" CHECK LOOP
 39 HOST KH-MAP TRUE S" main zero mapped" CHECK KB-0 S" main zero distinct" CHECK
 88 HOST KH-MAP TRUE S" KPEnter mapped" CHECK KB-RETURN S" KPEnter shared target" CHECK
 45 44 DO I HOST KH-MAP TRUE S" space is common control" CHECK KB-SPACE S" space target" CHECK LOOP
 57 45 DO I HOST KH-MAP FALSE S" layout-dependent punctuation not guessed" CHECK 0 S" unmapped output ID fixed" CHECK LOOP
 224 HOST KH-MAP FALSE S" modifier reserved" CHECK DROP
 135 HOST KH-MAP FALSE S" JIS RO waits for layout answer" CHECK DROP
 137 HOST KH-MAP FALSE S" JIS Yen waits for layout answer" CHECK DROP
 76 HOST KH-MAP FALSE S" Delete does not guess a physical substitute" CHECK DROP ;
: TEST-RETURN-AGGREGATION ( -- )
 FRESH 40 P 88 P KB-RETURN HOST KH-COUNT@ 2 S" both Return sources counted" CHECK
 EDGE-COUNT @ 1 S" only first press emits" CHECK
 40 R KB-RETURN KEYS KB-HELD? TRUE S" releasing normal Return keeps KPEnter held" CHECK
 KB-RETURN HOST KH-COUNT@ 1 S" remaining source count" CHECK EDGE-COUNT @ 1 S" intermediate release no edge" CHECK
 88 R KB-RETURN KEYS KB-HELD? FALSE S" final source releases physical Return" CHECK
 EDGE-COUNT @ 2 S" aggregate emits exactly one press and one release" CHECK
 EDGES @ KB-RETURN S" first edge target" CHECK EDGES CELL+ @ TRUE S" first edge pressed" CHECK
 EDGES 2 CELLS + @ KB-RETURN S" second edge target" CHECK EDGES 3 CELLS + @ FALSE S" second edge release" CHECK
 88 P 40 P 88 R KB-RETURN KEYS KB-HELD? TRUE S" reverse source order also aggregates" CHECK
 40 R KB-RETURN KEYS KB-HELD? FALSE S" reverse order finally up" CHECK ;
: TEST-DUPLICATES-TAP ( -- )
 FRESH 4 P SAVE-ALL 4 P SAME-ALL EDGE-COUNT @ 1 S" repeated down not emitted" CHECK
 4 R SAVE-ALL 4 R SAME-ALL EDGE-COUNT @ 2 S" duplicate release not emitted" CHECK
 EDGES CELL+ @ TRUE S" short tap press retained" CHECK EDGES 3 CELLS + @ FALSE S" short tap release retained" CHECK
 224 P 224 HOST KH-HELD? TRUE S" unmapped held scan tracked" CHECK
 EDGE-COUNT @ 2 S" unmapped scan never emits matrix edge" CHECK
 8 KEYS KB-ROW@ $FF S" reserved modifier matrix untouched" CHECK
 224 R HOST KH-ALL-UP? TRUE S" release unmapped scan completes all-up state" CHECK ;
: TEST-ALL-SCANS ( -- )
 FRESH 0 HOST KH-SINK!
 KH-SCANS 0 DO I P I HOST KH-HELD? TRUE S" host sources independently held" CHECK LOOP
 KH-SCANS 0 DO I HOST KH-MAP IF KEYS KB-HELD? TRUE S" every common target held" CHECK ELSE DROP THEN LOOP
 KH-SCANS 0 DO I R LOOP HOST KH-ALL-UP? TRUE S" all source releases leave no keys" CHECK ;
: BAD-MAP ( -- ) BAD-PROFILE 256 HOST KH-MAP! ;
: SET-PROFILE ( -- ) PROFILE 256 HOST KH-MAP! ;
: BAD-MAP-LENGTH ( -- ) PROFILE 255 HOST KH-MAP! ;
: BAD-MAP-OVERLAP ( -- ) HOST 256 HOST KH-MAP! ;
: BAD-KB-OVERLAP ( -- ) KEYS 256 HOST KH-MAP! ;
: TEST-MAP-CHANGE ( -- )
 FRESH KB-A PROFILE 4 + C! KB-A PROFILE 5 + C! SET-PROFILE
 4 P 5 P KB-A HOST KH-COUNT@ 2 S" custom borrowed map supports aliases" CHECK
 4 R KB-A KEYS KB-HELD? TRUE S" custom alias release retains other source" CHECK
 5 R HOST KH-ALL-UP? TRUE S" custom aliases all released" CHECK
 224 P SAVE-ALL ['] SET-PROFILE CATCH KH-STATE-ERROR S" map change refuses unmapped held source" CHECK SAME-ALL 224 R
 KB-A KEYS KB-PRESS SAVE-ALL ['] SET-PROFILE CATCH KH-STATE-ERROR S" map change also requires all matrix rows released" CHECK SAME-ALL
 KEYS KB-RELEASE-ALL
 1 HOST KH>COUNTS + KB-A CELLS + ! SAVE-ALL
 ['] SET-PROFILE CATCH KH-STATE-ERROR S" map change checks source counts independently" CHECK SAME-ALL
 0 HOST KH>COUNTS + KB-A CELLS + ! SAVE-ALL
 128 BAD-PROFILE 4 + C! SAVE-ALL ['] BAD-MAP CATCH KH-ARGUMENT-ERROR S" invalid map entry rejected before bind" CHECK SAME-ALL
 90 BAD-PROFILE 4 + C! ['] BAD-MAP CATCH KH-ARGUMENT-ERROR S" reserved matrix ID refused" CHECK SAME-ALL
 ['] BAD-MAP-LENGTH CATCH KH-ARGUMENT-ERROR S" map length exact" CHECK SAME-ALL
 ['] BAD-MAP-OVERLAP CATCH KH-ARGUMENT-ERROR S" map cannot overlap host state" CHECK SAME-ALL
 ['] BAD-KB-OVERLAP CATCH KH-ARGUMENT-ERROR S" map cannot overlap matrix" CHECK SAME-ALL ;
: TEST-AGGREGATE-BOUND ( -- )
 FRESH PROFILE 256 KB-RETURN FILL SET-PROFILE 0 HOST KH-SINK!
 KH-SCANS 0 DO I P LOOP
 KB-RETURN HOST KH-COUNT@ 256 S" full synthetic scan domain fits cell source count" CHECK
 0 R KB-RETURN KEYS KB-HELD? TRUE S" first alias release does not release all sources" CHECK
 KH-SCANS 1 DO I R LOOP HOST KH-ALL-UP? TRUE S" all aliases released without overflow" CHECK ;
: FAIL-SINK ( id pressed host -- ) 2DROP DROP -1234 THROW ;
: DO-EVENT ( -- ) REQUEST-ID @ REQUEST-KIND @ HOST KH-EVENT ;
: REINITIALIZE ( -- ) KEYS HOST KH-INIT ;
: SET-SINK ( -- ) ['] RECORD HOST KH-SINK! ;
: REENTER-SINK ( id pressed host -- ) 2DROP DROP 5 P ;
: TEST-FAILED-GUARD ( -- )
 FRESH ['] FAIL-SINK HOST KH-SINK! 4 REQUEST-ID ! KH-PRESS REQUEST-KIND !
 ['] DO-EVENT CATCH -1234 S" original observer error propagated" CHECK
 HOST KH-FAILED? TRUE S" observer failure becomes sticky" CHECK HOST KH>BUSY + @ FALSE S" error clears guard" CHECK
 HOST KH>LAST-ERROR + @ -1234 S" failure diagnostic retained" CHECK
 4 HOST KH-HELD? TRUE S" failed observer still sees committed source" CHECK
 KB-A HOST KH-COUNT@ 1 S" source count remains committed" CHECK KB-A KEYS KB-HELD? TRUE S" front matrix remains committed" CHECK
 SAVE-ALL KH-RELEASE REQUEST-KIND ! ['] DO-EVENT CATCH KH-STATE-ERROR S" failed chain rejects later release" CHECK SAME-ALL
 ['] SET-SINK CATCH KH-STATE-ERROR S" failed chain cannot replace observer and silently resume" CHECK SAME-ALL
 ['] SET-PROFILE CATCH KH-STATE-ERROR S" failed chain cannot replace map" CHECK SAME-ALL
 REINITIALIZE HOST KH-FAILED? FALSE S" explicit reinit clears failure" CHECK HOST KH-ALL-UP? TRUE S" explicit reinit clears target and all sources" CHECK
 HOST KH>SINK + @ 0 S" reinit requires observer reconnect" CHECK
 ['] REENTER-SINK HOST KH-SINK! KH-PRESS REQUEST-KIND !
 ['] DO-EVENT CATCH KH-STATE-ERROR S" reentrant event rejected" CHECK
 HOST KH-FAILED? TRUE S" uncaught observer reentry also fails chain" CHECK
 5 HOST KH-HELD? FALSE S" reentrant second source never committed" CHECK ;
: TEST-BAD-INPUT-ISOLATION ( -- )
 FRESH HOST-B OLD-B /KEYBOARD-HOST MOVE KEYS-B OLD-KEYS-B /KEYBOARD MOVE
 SAVE-ALL -1 REQUEST-ID ! KH-PRESS REQUEST-KIND ! ['] DO-EVENT CATCH KH-ARGUMENT-ERROR S" negative scan rejected" CHECK SAME-ALL
 256 REQUEST-ID ! ['] DO-EVENT CATCH KH-ARGUMENT-ERROR S" upper scan rejected" CHECK SAME-ALL
 4 REQUEST-ID ! 3 REQUEST-KIND ! ['] DO-EVENT CATCH KH-ARGUMENT-ERROR S" resync is not a basic edge kind" CHECK SAME-ALL
 HOST KH-FAILED? FALSE S" invalid argument before commit is not sticky failure" CHECK
 4 P HOST-B /KEYBOARD-HOST OLD-B /KEYBOARD-HOST COMPARE 0 S" second host context unchanged" CHECK
 KEYS-B /KEYBOARD OLD-KEYS-B /KEYBOARD COMPARE 0 S" second matrix unchanged" CHECK ;
: NULL-HOST ( -- ) 4 KH-PRESS 0 KH-EVENT ;
: BAD-HOST ( -- ) 4 KH-PRESS EMPTY-HOST KH-EVENT ;
: TEST-CONTEXT-ERRORS ( -- )
 FRESH SAVE-ALL ['] NULL-HOST CATCH KH-STATE-ERROR S" null host rejected" CHECK SAME-ALL
 ['] BAD-HOST CATCH KH-STATE-ERROR S" uninitialized host rejected" CHECK SAME-ALL ;
TEST-COMMON-MAP TEST-RETURN-AGGREGATION TEST-DUPLICATES-TAP TEST-ALL-SCANS
TEST-MAP-CHANGE TEST-AGGREGATE-BOUND TEST-FAILED-GUARD TEST-BAD-INPUT-ISOLATION TEST-CONTEXT-ERRORS TEST-END BYE
