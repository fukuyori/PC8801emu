INCLUDE ./../../src/keyboard-profile.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-PROFILE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE KEYS /KEYBOARD ALLOT CREATE HOST /KEYBOARD-HOST ALLOT HOST /KEYBOARD-HOST ERASE
CREATE KEYS-B /KEYBOARD ALLOT CREATE HOST-B /KEYBOARD-HOST ALLOT HOST-B /KEYBOARD-HOST ERASE
CREATE EXPECTED 256 ALLOT CREATE SEEN 128 ALLOT CREATE CUSTOM 256 ALLOT
CREATE SAVED-HOST /KEYBOARD-HOST ALLOT CREATE SAVED-KEYS /KEYBOARD ALLOT
CREATE SNAP 32 ALLOT CREATE OLD-ROWS 16 ALLOT
CREATE TARGET-MASK $FF C, $FF C, $FF C, $FF C, $FF C, $FF C, $FF C, $FF C,
 $FF C, $FF C, $FF C, $03 C, 0 C, 0 C, 0 C, 0 C,
: EXPECT-TARGET? ( id -- flag ) DUP 8 / TARGET-MASK + C@ SWAP 7 AND 1 SWAP LSHIFT AND 0<> ;
VARIABLE SCAN-COUNT VARIABLE TARGET-COUNT VARIABLE EDGE-COUNT
\ Independent expected raw matrix IDs, not copied from either runtime table.
: E! ( id scan -- ) EXPECTED + C! ;
: EXPECT ( -- )
 EXPECTED 256 255 FILL
 26 0 DO I 17 + I 4 + E! LOOP
 9 0 DO I 49 + I 30 + E! LOOP
 48 39 E! 15 40 E! 79 41 E! 67 42 E! 80 43 E! 78 44 E!
 47 45 E! 46 46 E! 16 47 E! 43 48 E! 45 49 E!
 59 51 E! 58 52 E! 60 54 E! 61 55 E! 62 56 E!
 44 73 E! 64 74 E! 63 76 E!
 66 79 E! 82 80 E! 81 81 E! 65 82 E!
 86 84 E! 10 85 E! 85 86 E! 11 87 E! 15 88 E!
 9 0 DO I 1+ I 89 + E! LOOP
 0 98 E! 14 99 E! 12 103 E! 13 133 E!
 70 225 E! 70 229 E! 71 224 E! 71 228 E! 68 65 E!
 73 58 E! 74 59 E! 75 60 E! 76 61 E! 77 62 E!
 72 68 E! 84 69 E! 83 77 E! 89 75 E! 88 78 E! 69 63 E! 87 64 E! ;
: FRESH ( -- ) KEYS KB-INIT KEYS-B KB-INIT KEYS HOST KH-INIT KEYS-B HOST-B KH-INIT ;
: USE-US ( -- ) HOST KP-USE-US-PHYSICAL ;
: SAVE-ALL ( -- ) HOST SAVED-HOST /KEYBOARD-HOST MOVE KEYS SAVED-KEYS /KEYBOARD MOVE ;
: SAME-ALL ( -- )
 HOST /KEYBOARD-HOST SAVED-HOST /KEYBOARD-HOST COMPARE 0 S" host unchanged on rejected profile change" CHECK
 KEYS /KEYBOARD SAVED-KEYS /KEYBOARD COMPARE 0 S" matrix unchanged on rejected profile change" CHECK ;
: RECORD ( id pressed host -- ) 2DROP DROP 1 EDGE-COUNT +! ;
: P ( scan -- ) KH-PRESS HOST KH-EVENT ; : R ( scan -- ) KH-RELEASE HOST KH-EVENT ;
: TEST-TABLE { | id flag -- }
 FRESH USE-US SEEN 128 ERASE 0 SCAN-COUNT ! 0 TARGET-COUNT !
 KP-US-PHYSICAL-MAP NIP 256 S" profile exact size" CHECK
 256 0 DO
  I HOST KH-MAP TO flag TO id
  EXPECTED I + C@ 255 <> flag S" every scan independently expected mapped flag" CHECK
  flag IF
   id EXPECTED I + C@ S" every mapped scan exact independent matrix ID" CHECK
   1 SCAN-COUNT +! 1 SEEN id + C!
  ELSE id 0 S" every unmapped scan fixed zero output" CHECK THEN
 LOOP
 128 0 DO SEEN I + C@ 0<> I EXPECT-TARGET? S" profile reaches independently specified matrix IDs" CHECK
  SEEN I + C@ IF 1 TARGET-COUNT +! THEN LOOP
 SCAN-COUNT @ 93 S" 93 mapped physical sources" CHECK
 TARGET-COUNT @ 90 S" all 90 matrix targets reachable" CHECK
 65 HOST KH-MAP TRUE S" F8 explicitly maps GRAPH" CHECK 68 S" independent F8 GRAPH matrix ID" CHECK
 226 HOST KH-MAP FALSE S" left Alt explicitly unmapped" CHECK 0 S" left Alt no target" CHECK
 230 HOST KH-MAP FALSE S" right Alt explicitly unmapped" CHECK 0 S" right Alt no target" CHECK
 53 HOST KH-MAP FALSE S" Sigma grave remains unmapped" CHECK DROP
 50 HOST KH-MAP FALSE S" non-US switch remains unmapped" CHECK DROP
 100 HOST KH-MAP FALSE S" ISO switch remains unmapped" CHECK DROP
 135 HOST KH-MAP FALSE S" JIS RO remains unmapped" CHECK DROP
 137 HOST KH-MAP FALSE S" JIS Yen remains unmapped" CHECK DROP ;
: TEST-EVENTS { | id flag -- }
 FRESH USE-US 0 EDGE-COUNT ! ['] RECORD HOST KH-SINK!
 256 0 DO
  I HOST KH-MAP TO flag TO id I P
  I HOST KH-HELD? TRUE S" each scan press retained including unknown sources" CHECK
  flag IF id KEYS KB-HELD? TRUE S" each mapped source presses its matrix bit" CHECK
   id HOST KH-COUNT@ 1 S" isolated source count is one" CHECK THEN
  I R flag id KH-TOGGLE? AND IF
   id KEYS KB-HELD? TRUE S" toggle remains ON after physical release" CHECK
   id HOST KH-COUNT@ 0 S" toggle physical sources released while virtual ON" CHECK
   I P id KEYS KB-HELD? FALSE S" next aggregate down toggles virtual OFF" CHECK I R
  THEN HOST KH-ALL-UP? TRUE S" each scan release returns whole state all-up" CHECK
 LOOP
 EDGE-COUNT @ 186 S" momentary edges plus two virtual transitions per toggle" CHECK
 16 0 DO I KEYS-B KB-ROW@ 255 S" independent matrix untouched" CHECK LOOP
 HOST-B KH-ALL-UP? TRUE S" independent host untouched" CHECK
 47 HOST-B KH-MAP FALSE S" unselected context retains COMMON" CHECK DROP
 40 P 88 P KB-RETURN HOST KH-COUNT@ 2 S" profile keeps Return alias aggregation" CHECK
 40 R KB-RETURN KEYS KB-HELD? TRUE S" KPEnter survives normal Return release" CHECK
 88 R HOST KH-ALL-UP? TRUE S" final Return alias released" CHECK ;
: TEST-CHANGE ( -- )
 FRESH 4 P SAVE-ALL ['] USE-US CATCH KH-STATE-ERROR S" mapped held source refuses profile switch" CHECK SAME-ALL 4 R
 53 P SAVE-ALL ['] USE-US CATCH KH-STATE-ERROR S" unmapped held source also refuses profile switch" CHECK SAME-ALL 53 R
 USE-US KH-COMMON-MAP@ EXPECTED 256 COMPARE 0= FALSE S" COMMON distinct from explicit US table" CHECK
 HOST KH>MAP + @ KP-US-PHYSICAL-MAP DROP S" explicit profile borrowed directly" CHECK
 KEYS HOST KH-INIT 47 HOST KH-MAP FALSE S" reinit restores backward-compatible COMMON" CHECK DROP
 USE-US CUSTOM 256 255 FILL 17 CUSTOM 47 + C! CUSTOM 256 HOST KH-MAP!
 47 P KB-A KEYS KB-HELD? TRUE S" custom map can replace profile" CHECK
 KB-AT KEYS KB-HELD? FALSE S" previous profile target no longer selected" CHECK 47 R
 USE-US 47 P KB-AT KEYS KB-HELD? TRUE S" explicit profile can replace released custom map" CHECK 47 R ;
: BIT! ( scan -- ) DUP 8 / SNAP + SWAP 7 AND 1 SWAP LSHIFT OVER C@ OR SWAP C! ;
: TEST-SNAPSHOT ( -- )
 FRESH USE-US SNAP 32 ERASE 47 BIT! 73 BIT! 76 BIT! 40 BIT! 88 BIT! 53 BIT!
 SNAP 32 OLD-ROWS HOST KH-SNAPSHOT!
 KB-AT KEYS KB-HELD? TRUE S" snapshot adopts US AT position" CHECK
 KB-YEN KEYS KB-HELD? TRUE S" snapshot adopts Insert substitute" CHECK
 KB-UNDERSCORE KEYS KB-HELD? TRUE S" snapshot adopts Delete substitute" CHECK
 KB-RETURN HOST KH-COUNT@ 2 S" snapshot aggregates Return sources" CHECK
 53 HOST KH-HELD? TRUE S" snapshot retains unmapped grave without synthesizing a key" CHECK
 SAVE-ALL ['] USE-US CATCH KH-STATE-ERROR S" snapshot-held profile switch rejected" CHECK SAME-ALL
 SNAP 32 ERASE SNAP 32 OLD-ROWS HOST KH-SNAPSHOT! HOST KH-ALL-UP? TRUE S" all-up snapshot releases profile" CHECK
 USE-US ;
EXPECT TEST-TABLE TEST-EVENTS TEST-CHANGE TEST-SNAPSHOT
DEPTH 0 S" profile tests leave clean stack" CHECK
TEST-END BYE
