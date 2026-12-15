INCLUDE ./../../src/text-attributes.fs
INCLUDE ./../support/assert.fs
ALSO PC88-TEXT-ATTRIBUTES ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /ATTR ALLOT $5678 ,
GUARDED CELL+ CONSTANT ATTR-A
CREATE ATTR-B /ATTR ALLOT CREATE SNAPSHOT /ATTR ALLOT
CREATE PAIRS ATTR-MAX-BYTES ALLOT
VARIABLE TEST-MODE
: PREPARE ( -- ) ATTR-A ATTR-INIT ATTR-B ATTR-INIT PAIRS ATTR-MAX-BYTES ERASE ;
: PAIR! { column value index -- }
 column PAIRS index 2* + C! value PAIRS index 2* + 1+ C! ;
: DECODE { pair-count mode -- } PAIRS pair-count 2* mode ATTR-A ATTR-DECODE ;
: AT ( column -- packed ) ATTR-A ATTR-COLUMN@ ;
: RAW-AT ( column -- byte ) ATTR-A ATTR>RAW + + C@ ;
: TEST-MONO-FIFO ( -- )
 PREPARE 0 4 0 PAIR! 10 $21 1 PAIR! 30 $82 2 PAIR! 3 0 DECODE
 80 0 DO
  I AT I 10 < IF $E804 ELSE I 30 < IF $E821 ELSE $E882 THEN THEN S" mono strip expansion each raw slot" CHECK
  I ATTR-A ATTR-COLOR@ 7 S" mono output fixed white" CHECK
 LOOP
 ATTR-A ATTR>COLOR + @ $E8 S" mono leaves latent color" CHECK
 ATTR-A ATTR>DECORATION + @ 0 S" mono leaves color-mode decoration latch" CHECK
 PREPARE 20 0 DO I 4 * I 1+ I PAIR! LOOP 20 0 DECODE
 80 0 DO I AT $E800 I 4 / 1+ OR S" full twenty-pair FIFO including last column" CHECK LOOP
 ATTR-A ATTR-ROW@ 80 S" decoded row has eighty cells" CHECK
 ATTR-A ATTR>OUTPUT + S" row address is owned by context" CHECK ;
: TEST-FIRST-POSITION ( -- )
 PREPARE 6 $E8 0 PAIR! 20 4 1 PAIR! 0 $28 2 PAIR! 3 2 DECODE
 0 AT $E800 S" nonzero first position fills from column zero" CHECK
 5 AT $E800 S" initial filler stops before first position" CHECK
 6 AT $E804 S" shifted second value starts at first position" CHECK
 19 AT $E804 S" shifted decoration span end" CHECK
 20 AT $2804 S" third value starts at second position" CHECK
 79 AT $2804 S" next zero position extends to eighty" CHECK
 PREPARE 6 4 0 PAIR! 20 $28 1 PAIR! 2 2 DECODE
 5 AT $E804 S" first nonzero decoration filler" CHECK
 6 AT $2804 S" shifted color starts at six" CHECK
 20 RAW-AT 0 S" first-position shift can leave zero raw tail" CHECK
 20 AT $2800 S" zero raw tail clears decoration and retains color" CHECK
 PREPARE 0 4 0 PAIR! 1 0 DECODE
 79 AT $E804 S" short FIFO virtual final eighty extends last value" CHECK ;
: TEST-DUPLICATE-REVERSE-CLAMP ( -- )
 PREPARE 0 $C8 0 PAIR! 0 $28 1 PAIR! 2 2 DECODE
 79 AT $C800 S" duplicate zero acts as end marker and ignores later pair" CHECK
 PREPARE 0 $E8 0 PAIR! 10 4 1 PAIR! 10 $28 2 PAIR! 0 3 3 PAIR! 4 2 DECODE
 9 AT $E800 S" prefix before duplicate nonzero column" CHECK
 10 AT $2800 S" empty duplicate span does not apply its decoration" CHECK
 79 AT $2800 S" later value reaches end" CHECK
 PREPARE 0 $E8 0 PAIR! 20 4 1 PAIR! 10 $28 2 PAIR! 0 3 3 PAIR! 4 2 DECODE
 9 AT $E800 S" reverse pair prefix remains" CHECK
 10 AT $2800 S" reverse following span overwrites earlier raw positions" CHECK
 19 AT $2800 S" reverse span does not sort input pairs" CHECK
 20 AT $2800 S" empty descending span contributes no decoration" CHECK
 PREPARE 0 $E8 0 PAIR! 255 $28 1 PAIR! 2 2 DECODE
 79 AT $E800 S" next position above eighty clamps to row end" CHECK
 PREPARE 128 $28 0 PAIR! 1 4 1 PAIR! 2 2 DECODE
 0 AT $2800 S" first full-byte position clamps rather than masking bit7" CHECK
 79 AT $2800 S" clamped first filler covers full row" CHECK ;
: TEST-LATCHES-AND-FRAME ( -- )
 PREPARE 0 $E8 0 PAIR! 2 4 1 PAIR! 5 $28 2 PAIR! 9 1 3 PAIR! 4 2 DECODE
 1 AT $E800 S" first color control uses initial decoration" CHECK
 2 AT $E804 S" decoration update keeps color" CHECK
 5 AT $2804 S" color update keeps decoration" CHECK
 9 AT $2801 S" later decoration combines with retained color" CHECK
 5 ATTR-A ATTR-COLOR@ 1 S" palette decode from raw color bits" CHECK
 5 ATTR-A ATTR-COLOR-BYTE@ $28 S" raw color byte retained" CHECK
 5 ATTR-A ATTR-DECORATION@ 4 S" raw decoration byte retained" CHECK
 ATTR-A ATTR>COLOR + @ $28 S" end-row color latch" CHECK
 ATTR-A ATTR>DECORATION + @ 1 S" end-row decoration latch" CHECK
 0 $C8 0 PAIR! 1 2 DECODE
 0 AT $C801 S" next row color-only control keeps prior decoration" CHECK
 79 AT $C801 S" row carry reaches final slot" CHECK
 0 2 0 PAIR! 1 2 DECODE
 0 AT $C802 S" next row decoration-only control keeps prior color" CHECK
 ATTR-A ATTR>ROWS + @ 3 S" decoder tracks row count" CHECK
 ATTR-A ATTR-FRAME
 ATTR-A ATTR>ROWS + @ 0 S" new frame resets row count" CHECK
 ATTR-A ATTR>COLOR + @ $E8 S" new frame color policy E8" CHECK
 ATTR-A ATTR>DECORATION + @ 0 S" new frame decoration policy zero" CHECK
 1 2 DECODE 0 AT $E802 S" new frame prevents previous frame color carry" CHECK ;
: TEST-ODD-SLOT-AND-MODES ( -- )
 PREPARE 0 $E8 0 PAIR! 1 4 1 PAIR! 2 $28 2 PAIR! 3 2 DECODE
 1 AT $E804 S" odd raw slot updates decoration" CHECK
 2 AT $2804 S" following even slot inherits odd raw slot change in forty mode" CHECK
 0 $82 0 PAIR! 1 0 DECODE
 0 AT $E882 S" mono row outputs its own raw decoration" CHECK
 ATTR-A ATTR>COLOR + @ $28 S" mono switch preserves color-mode color latch" CHECK
 ATTR-A ATTR>DECORATION + @ 4 S" mono switch preserves color-mode decoration latch" CHECK
 0 0 1 ATTR-A ATTR-DECODE
 80 0 DO I AT $E800 S" no-attribute mode produces plain white slots" CHECK LOOP
 ATTR-A ATTR>COLOR + @ $28 S" no-attribute mode does not alter latent color" CHECK
 ATTR-A ATTR>DECORATION + @ 4 S" no-attribute mode does not alter latent decoration" CHECK
 0 $E8 0 PAIR! 1 2 DECODE
 0 AT $E804 S" return to color mode restores retained decoration" CHECK ;
: SNAPSHOT! ( -- ) ATTR-A SNAPSHOT /ATTR MOVE ;
: UNCHANGED ( -- ) ATTR-A /ATTR SNAPSHOT /ATTR COMPARE 0 S" rejected decode preserves complete context and output" CHECK ;
: BAD-MODE ( -- ) PAIRS 2 TEST-MODE @ ATTR-A ATTR-DECODE ;
: ODD-BYTES ( -- ) PAIRS 3 2 ATTR-A ATTR-DECODE ;
: TOO-MANY ( -- ) PAIRS 42 2 ATTR-A ATTR-DECODE ;
: NEGATIVE-BYTES ( -- ) PAIRS -2 2 ATTR-A ATTR-DECODE ;
: EMPTY-ATTRIBUTE ( -- ) 0 0 2 ATTR-A ATTR-DECODE ;
: NONEMPTY-NONE ( -- ) PAIRS 2 1 ATTR-A ATTR-DECODE ;
: NULL-PAIRS ( -- ) 0 2 2 ATTR-A ATTR-DECODE ;
: BAD-COLUMN ( -- ) 80 ATTR-A ATTR-COLUMN@ DROP ;
: NEGATIVE-COLUMN ( -- ) -1 ATTR-A ATTR-COLUMN@ DROP ;
: NULL-CONTEXT ( -- ) PAIRS 2 2 0 ATTR-DECODE ;
: TEST-ERRORS-AND-INDEPENDENCE ( -- )
 SNAPSHOT!
 8 3 DO I TEST-MODE ! ['] BAD-MODE CATCH ATTR-UNSUPPORTED-ERROR S" unsupported mode rejected" CHECK UNCHANGED LOOP
 -1 TEST-MODE ! ['] BAD-MODE CATCH ATTR-UNSUPPORTED-ERROR S" negative mode rejected" CHECK UNCHANGED
 ['] ODD-BYTES CATCH ATTR-ARGUMENT-ERROR S" incomplete pair rejected" CHECK UNCHANGED
 ['] TOO-MANY CATCH ATTR-ARGUMENT-ERROR S" FIFO over twenty pairs rejected" CHECK UNCHANGED
 ['] NEGATIVE-BYTES CATCH ATTR-ARGUMENT-ERROR S" negative bytes rejected" CHECK UNCHANGED
 ['] EMPTY-ATTRIBUTE CATCH ATTR-ARGUMENT-ERROR S" missing attribute mode input rejected" CHECK UNCHANGED
 ['] NONEMPTY-NONE CATCH ATTR-ARGUMENT-ERROR S" no-attribute mode requires zero bytes" CHECK UNCHANGED
 ['] NULL-PAIRS CATCH ATTR-ARGUMENT-ERROR S" null nonempty pair input rejected" CHECK UNCHANGED
 ['] BAD-COLUMN CATCH ATTR-INDEX-ERROR S" column eighty rejected" CHECK UNCHANGED
 ['] NEGATIVE-COLUMN CATCH ATTR-INDEX-ERROR S" negative column rejected" CHECK UNCHANGED
 ['] NULL-CONTEXT CATCH ATTR-STATE-ERROR S" null context rejected" CHECK UNCHANGED
 PAIRS 2 2 ATTR-B ATTR-DECODE
 ATTR-A /ATTR SNAPSHOT /ATTR COMPARE 0 S" separate context latches and row remain independent" CHECK
 GUARDED @ $1234 S" context leading guard" CHECK
 GUARDED CELL+ /ATTR + @ $5678 S" context trailing guard" CHECK ;
TEST-MONO-FIFO TEST-FIRST-POSITION TEST-DUPLICATE-REVERSE-CLAMP TEST-LATCHES-AND-FRAME TEST-ODD-SLOT-AND-MODES TEST-ERRORS-AND-INDEPENDENCE
TEST-END BYE
