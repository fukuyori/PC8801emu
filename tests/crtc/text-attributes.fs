INCLUDE ./../../src/text.fs
INCLUDE ./../support/assert.fs
ALSO PC88-CPU ALSO PC88-MEMORY ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-TEXT-DMA ALSO PC88-CHARACTERS ALSO PC88-TEXT-ATTRIBUTES ALSO PC88-TEXT ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FONT ANK-SOURCE-BYTES ALLOT CREATE ANK /ANK ALLOT
CREATE CRTC /CRTC ALLOT CREATE DMAC /DMA ALLOT CREATE ROW-BUFFER 128 ALLOT
CREATE SURFACE /TEXT ALLOT CREATE FRAME 256000 ALLOT CREATE OLD-FRAME 256000 ALLOT
CREATE OLD-ATTR /ATTR ALLOT
VARIABLE T-STRIDE VARIABLE T-COLS VARIABLE T-HEIGHT VARIABLE T-ROWS VARIABLE T-MODE
VARIABLE T-DECOR VARIABLE T-COLOR VARIABLE T-CODE
: WORD! { value register -- }
 value 255 AND register DMAC DMA-WRITE value 8 RSHIFT register DMAC DMA-WRITE ;
: PROGRAM { count -- }
 $44 8 DMAC DMA-WRITE $4000 4 WORD! count 1- $8000 OR 5 WORD! ;
: RAW-ROW ( row -- addr ) T-STRIDE @ * MAIN-RAM $4000 + + ;
: PREPARE { columns rows height mode pairs | line -- }
 columns T-COLS ! rows T-ROWS ! height T-HEIGHT ! mode T-MODE !
 MAIN-RAM 65536 ERASE 0 HIGH-MEMORY ! FONT ANK-SOURCE-BYTES ERASE
 8 0 DO $81 I RSHIFT FONT $A1 8 * + I + C! LOOP
 FONT ANK-SOURCE-BYTES ANK ANK-INIT CRTC CRTC-INIT DMAC DMA-INIT
 0 CRTC CRTC-COMMAND! $CE CRTC CRTC-DATA! rows 1- CRTC CRTC-DATA!
 height rows / 1- CRTC CRTC-DATA! $58 CRTC CRTC-DATA!
 mode 5 LSHIFT pairs 1- OR CRTC CRTC-DATA! $20 CRTC CRTC-COMMAND!
 CRTC TEXT-ROW-BYTES T-STRIDE !
 rows 0 DO I RAW-ROW TO line line 80 $A1 FILL
  mode 1 <> IF $E8 line 81 + C! THEN
 LOOP
 rows T-STRIDE @ * PROGRAM
 ANK CRTC DMAC ROW-BUFFER 128 FRAME 256000 SURFACE TEXT-INIT
 columns height T-STRIDE @ SURFACE TEXT-MODE! ;
: DECORATE { decoration color | line -- }
 decoration T-DECOR ! color T-COLOR ! $A1 T-CODE !
 T-ROWS @ 0 DO I RAW-ROW TO line
  T-MODE @ 0= IF decoration line 81 + C! ELSE
   color line 81 + C! 1 line 82 + C! decoration line 83 + C!
  THEN
 LOOP ;
: PIXEL { x y -- byte } y 640 * x + FRAME + C@ ;
\ Independent per-dot oracle: semigraphics are two columns of four blocks.
: EXPECT-DOT { x lc | scale bits semi -- flag }
 T-HEIGHT @ 200 / TO scale
 T-MODE @ 2 = IF T-COLOR @ $10 AND ELSE T-DECOR @ $80 AND THEN TO semi
 semi IF T-CODE @ ELSE
  lc scale / 8 < IF $81 lc scale / RSHIFT ELSE 0 THEN
 THEN TO bits
 T-DECOR @ 1 AND IF 0 TO bits THEN
 lc 0= T-DECOR @ $10 AND 0<> AND
 lc T-HEIGHT @ T-ROWS @ / 1- = T-DECOR @ $20 AND 0<> AND OR IF 255 TO bits THEN
 T-DECOR @ 4 AND IF bits 255 XOR TO bits THEN
 semi IF x 4 / 4 * lc scale 2* / 4 MOD + 1 SWAP LSHIFT bits AND
 ELSE bits 7 x - RSHIFT 1 AND THEN 0<> ;
: EXPECT { x lc -- pixel }
 x lc EXPECT-DOT IF T-MODE @ 2 = IF T-COLOR @ 5 RSHIFT 7 AND ELSE 7 THEN ELSE 0 THEN ;
: MASK-PIXEL { x y -- flag }
 SURFACE TEXT>MASK + y 80 * + x 8 / + C@ $80 x 7 AND RSHIFT AND 0<> ;
: VERIFY-CHAR { slot | hs -- }
 T-COLS @ 40 = IF 2 ELSE 1 THEN TO hs
 T-HEIGHT @ T-ROWS @ / 0 DO 8 0 DO hs 0 DO
  slot 8 * J hs * + I + K PIXEL J K EXPECT S" exact attributed pixel" CHECK
  slot 8 * J hs * + I + K MASK-PIXEL J K EXPECT-DOT S" exact opacity including black and decoration" CHECK
 LOOP LOOP LOOP ;
: TEST-DECORATIONS ( -- )
 80 20 200 0 1 PREPARE
 256 0 DO
  I 0 DECORATE T-ROWS @ T-STRIDE @ * PROGRAM SURFACE TEXT-DRAW TRUE S" mono decoration frame" CHECK 2 VERIFY-CHAR
 LOOP
 80 20 200 2 2 PREPARE
 8 0 DO 64 0 DO
  I 7 AND I 3 RSHIFT 3 AND 4 LSHIFT OR I 5 RSHIFT 7 LSHIFT OR J 5 LSHIFT 8 OR DECORATE
  T-ROWS @ T-STRIDE @ * PROGRAM SURFACE TEXT-DRAW TRUE S" color decoration frame" CHECK 2 VERIFY-CHAR
 LOOP LOOP ;
: TEST-SEMIGRAPHIC ( -- )
 2 0 DO 2 0 DO
  I IF 40 ELSE 80 THEN 20 J IF 400 ELSE 200 THEN 2 2 PREPARE
  8 0 DO
   0 $B8 DECORATE 1 I LSHIFT T-CODE !
   T-ROWS @ 0 DO I RAW-ROW 80 T-CODE @ FILL LOOP
   T-ROWS @ T-STRIDE @ * PROGRAM SURFACE TEXT-DRAW TRUE S" semigraphic onehot frame" CHECK
   2 VERIFY-CHAR
  LOOP
 LOOP LOOP ;
: TEST-TWENTYFIVE ( -- )
 2 0 DO
  40 25 I IF 400 ELSE 200 THEN 0 1 PREPARE
  $35 0 DECORATE SURFACE TEXT-DRAW TRUE S" twentyfive row decoration frame" CHECK 78 VERIFY-CHAR
 LOOP ;
: TEST-BOUNDARIES ( -- )
 40 20 200 2 4 PREPARE FONT ANK-SOURCE-BYTES 255 FILL
 20 0 DO I RAW-ROW 80 + DUP 8 ERASE
  DUP 1+ $28 SWAP C! DUP 2 + 1 SWAP C! DUP 3 + $48 SWAP C!
  DUP 4 + 79 SWAP C! 5 + $88 SWAP C!
 LOOP
 SURFACE TEXT-DRAW DROP
 0 0 PIXEL 1 S" first even slot blue" CHECK
 16 0 PIXEL 2 S" discarded odd slot changes next even color" CHECK
 624 0 PIXEL 2 S" raw slot78 precedes odd79 color" CHECK
 0 10 PIXEL 1 S" next row explicit first color replaces carry" CHECK
 79 SURFACE TEXT>ATTRIBUTES + ATTR-COLOR-BYTE@ $88 S" last odd slot participates in final latch" CHECK
 \ Row1 only decoration: retain row0 final color.
 1 RAW-ROW 80 + 8 ERASE
 T-ROWS @ T-STRIDE @ * PROGRAM SURFACE TEXT-DRAW DROP
 0 10 PIXEL 4 S" color carries across row from invisible odd79" CHECK
 \ Each new DRAW initializes E8, not previous final color.
 0 RAW-ROW 80 + 8 ERASE T-ROWS @ T-STRIDE @ * PROGRAM SURFACE TEXT-DRAW DROP
 0 0 PIXEL 7 S" frame boundary restores default white" CHECK
 80 25 200 1 32 PREPARE SURFACE TEXT-DRAW DROP
 0 0 PIXEL 7 S" noattribute mode default white" CHECK
 T-STRIDE @ 80 S" noattribute mode has no FIFO bytes" CHECK
 80 20 200 2 21 PREPARE T-STRIDE @ 120 S" encoded21 clamps effective pair count20" CHECK
 80 20 200 2 32 PREPARE T-STRIDE @ 120 S" encoded32 clamps effective pair count20" CHECK ;
: DRAW ( -- ) SURFACE TEXT-DRAW DROP ;
: TEST-FAILURES ( -- )
 80 20 200 2 2 PREPARE FRAME OLD-FRAME 256000 MOVE
 $60 CRTC CRTC>FORMAT + 4 + C!
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" undefined attribute mode rejected" CHECK
 FRAME 256000 OLD-FRAME 256000 COMPARE 0 S" unsupported mode keeps frame" CHECK
 $41 CRTC CRTC>FORMAT + 4 + C! 120 SURFACE TEXT>ROW-BYTES + !
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" declared rowbytes must match CRTC" CHECK
 FRAME 256000 OLD-FRAME 256000 COMPARE 0 S" rowbytes mismatch keeps frame" CHECK
 84 SURFACE TEXT>ROW-BYTES + ! 1 MAIN-RAM $4052 + C! 83 PROGRAM
 SURFACE TEXT-DRAW FALSE S" incomplete pair byte returns underflow" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ 0 S" incomplete attribute row not rendered" CHECK
 SURFACE TEXT>ATTRIBUTES + ATTR>ROWS + @ 0 S" incomplete attribute row not decoded" CHECK
 SURFACE TEXT>ROW-DMA + TD>SIZE + @ 83 S" raw prefix length retained" CHECK
 2 DMAC DMA-ADDRESS@ $4053 S" raw DMA progression retained" CHECK
 ROW-BUFFER 82 + C@ 1 S" raw partial last position byte retained" CHECK
 80 20 200 1 1 PREPARE 2 PROGRAM
 SURFACE TEXT-DRAW FALSE S" noattribute mode can render short code prefix" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ 1 S" prefix row counts only when rendered" CHECK
 0 0 PIXEL 7 S" first prefix character rendered" CHECK
 16 0 PIXEL 0 S" no stale code beyond prefix" CHECK ;
TEST-DECORATIONS TEST-SEMIGRAPHIC TEST-TWENTYFIVE TEST-BOUNDARIES TEST-FAILURES TEST-END BYE
