INCLUDE ./../../src/text.fs
INCLUDE ./../support/assert.fs
ALSO PC88-CPU ALSO PC88-MEMORY ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-TEXT-DMA ALSO PC88-CHARACTERS ALSO PC88-TEXT ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FONT ANK-SOURCE-BYTES ALLOT CREATE ANK /ANK ALLOT
CREATE CRTC /CRTC ALLOT CREATE DMAC /DMA ALLOT
CREATE ROW-BUFFER 128 ALLOT
CREATE GUARDED-SURFACE $ABCD , /TEXT ALLOT $DCBA ,
GUARDED-SURFACE CELL+ CONSTANT SURFACE
256000 CONSTANT FRAME-CAPACITY
CREATE GUARDED $1234 , FRAME-CAPACITY ALLOT $5678 ,
GUARDED CELL+ CONSTANT FRAME
CREATE SNAP-FRAME FRAME-CAPACITY ALLOT CREATE SNAP-SURFACE /TEXT ALLOT CREATE SNAP-DMA /DMA ALLOT
: WORD! { word register -- }
 word 255 AND register DMAC DMA-WRITE word 8 RSHIFT register DMAC DMA-WRITE ;
: PROGRAM-DMA { count mode -- }
 mode 8 DMAC DMA-WRITE $4000 4 WORD! count 5 WORD! ;
: SET-FORMAT { rows height -- }
 0 CRTC CRTC-COMMAND! $CE CRTC CRTC-DATA!
 rows 1- CRTC CRTC-DATA! height rows / 1- CRTC CRTC-DATA!
 $58 CRTC CRTC-DATA! $53 CRTC CRTC-DATA! $20 CRTC CRTC-COMMAND! ;
: PREPARE { columns rows height -- }
 MAIN-RAM 65536 ERASE 0 HIGH-MEMORY !
 256 0 DO 8 0 DO J I 37 * XOR 255 AND FONT J 8 * + I + C! LOOP LOOP
 FONT ANK-SOURCE-BYTES ANK ANK-INIT CRTC CRTC-INIT DMAC DMA-INIT rows height SET-FORMAT
 rows 0 DO
  80 0 DO J 7 * I 3 * + 1+ 255 AND MAIN-RAM $4000 + J 120 * + I + C! LOOP
  MAIN-RAM $4000 + I 120 * + 80 + 40 ERASE
  $E8 MAIN-RAM $4000 + I 120 * + 81 + C!
 LOOP
 rows 120 * 1- $8000 OR $44 PROGRAM-DMA
 FRAME FRAME-CAPACITY $EE FILL SNAP-FRAME FRAME-CAPACITY $EE FILL
 ANK CRTC DMAC ROW-BUFFER 128 FRAME FRAME-CAPACITY SURFACE TEXT-INIT
 SURFACE TEXT>MASK + TEXT-MASK-CAPACITY $EE FILL
 columns height 120 SURFACE TEXT-MODE! ;
: EXPECTED { x y columns rows height | glyphy sx glyphx code -- pixel }
 y height rows / MOD height 200 / / TO glyphy
 glyphy 8 >= IF 0 EXIT THEN
 columns 40 = IF x 16 / 2* TO sx x 16 MOD 2 / TO glyphx
 ELSE x 8 / TO sx x 8 MOD TO glyphx THEN
 y height rows / / 7 * sx 3 * + 1+ 255 AND TO code
 code glyphy 37 * XOR $80 glyphx RSHIFT AND IF 7 ELSE 0 THEN ;
: VERIFY-MODE { columns rows height -- }
 columns rows height PREPARE
 SURFACE TEXT-DRAW TRUE S" supported standard geometry completes" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ rows S" all requested CRTC rows drawn" CHECK
 SURFACE TEXT>COMPLETE + @ TRUE S" full-frame completion recorded" CHECK
 SURFACE TEXT-FRAME@ NIP 640 height * S" exact frame byte size" CHECK
 SURFACE TEXT-MASK@ NIP 80 height * S" exact mask byte size" CHECK
 height 0 DO 640 0 DO
  FRAME J 640 * + I + C@ I J columns rows height EXPECTED S" expected actual pixel including blank and doubled scanlines" CHECK
  SURFACE TEXT>MASK + J 80 * + I 8 / + C@ $80 I 7 AND RSHIFT AND 0<>
  I J columns rows height EXPECTED 0<> S" exact mask pixel including doubled scanlines" CHECK
 LOOP LOOP
 height 200 = IF
  FRAME 128000 + 128000 SNAP-FRAME 128000 + 128000 COMPARE 0 S" lower capacity tail untouched" CHECK
  TEXT-MASK-CAPACITY 16000 DO SURFACE TEXT>MASK + I + C@ $EE S" mask tail beyond active200 scanlines untouched" CHECK LOOP
 THEN
 GUARDED @ $1234 S" frame leading guard" CHECK
 GUARDED CELL+ FRAME-CAPACITY + @ $5678 S" frame trailing guard" CHECK
 GUARDED-SURFACE @ $ABCD S" context and mask leading guard" CHECK
 GUARDED-SURFACE CELL+ /TEXT + @ $DCBA S" context and mask trailing guard" CHECK
 2 DMAC DMA-ADDRESS@ $4000 rows 120 * + S" DMA consumes full 80-code rows plus decoded attribute bytes" CHECK ;
: TEST-ALL-MODES ( -- )
 40 20 200 VERIFY-MODE 80 20 200 VERIFY-MODE
 40 25 200 VERIFY-MODE 80 25 200 VERIFY-MODE
 40 20 400 VERIFY-MODE 80 20 400 VERIFY-MODE
 40 25 400 VERIFY-MODE 80 25 400 VERIFY-MODE ;
: TEST-FORTY-SKIPS-ODD ( -- )
 40 20 200 PREPARE FONT ANK-SOURCE-BYTES ERASE FONT 8 + 8 255 FILL
 MAIN-RAM $4000 + 80 ERASE 1 MAIN-RAM $4001 + C!
 SURFACE TEXT-DRAW DROP
 640 0 DO FRAME I + C@ 0 S" 40-column mode discards odd raw code not first40 packing" CHECK LOOP
 80 200 120 SURFACE TEXT-MODE! 2399 $8000 OR $44 PROGRAM-DMA
 SURFACE TEXT-DRAW DROP
 FRAME 8 + C@ 7 S" 80-column mode displays same odd code" CHECK
 FRAME C@ 0 S" even zero glyph remains separate" CHECK ;
: TEST-LIVE-AND-CLEAR ( -- )
 80 20 200 PREPARE FONT ANK-SOURCE-BYTES ERASE FONT 8 + 8 255 FILL
 20 0 DO MAIN-RAM $4000 + I 120 * + 80 1 FILL LOOP
 SURFACE TEXT-DRAW DROP FRAME C@ 7 S" initial source glyph drawn" CHECK
 0 MAIN-RAM $4000 + C! 2399 $8000 OR $44 PROGRAM-DMA
 SURFACE TEXT-DRAW DROP FRAME C@ 0 S" next draw reflects changed DRAM and clears old pixel" CHECK
 FRAME 8 + C@ 7 S" neighboring glyph remains" CHECK
 DMAC SNAP-DMA /DMA MOVE 0 CRTC CRTC-COMMAND!
 TRUE ANK ANK>ROM-BOUND + !
 SURFACE TEXT-DRAW TRUE S" display-off clear ignores unused unavailable font" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ 0 S" display-off transfers no rows" CHECK
 DMAC /DMA SNAP-DMA /DMA COMPARE 0 S" display-off does not advance DMA" CHECK
 SNAP-FRAME 128000 ERASE FRAME 128000 SNAP-FRAME 128000 COMPARE 0 S" display-off clears full surface" CHECK
 16000 0 DO SURFACE TEXT>MASK + I + C@ 0 S" display-off clears active opacity plane" CHECK LOOP ;
: SNAPSHOT! ( -- )
 FRAME SNAP-FRAME FRAME-CAPACITY MOVE SURFACE SNAP-SURFACE /TEXT MOVE DMAC SNAP-DMA /DMA MOVE ;
: UNCHANGED ( -- )
 FRAME FRAME-CAPACITY SNAP-FRAME FRAME-CAPACITY COMPARE 0 S" precheck failure preserves entire framebuffer" CHECK
 SURFACE /TEXT SNAP-SURFACE /TEXT COMPARE 0 S" precheck failure preserves text state" CHECK
 DMAC /DMA SNAP-DMA /DMA COMPARE 0 S" precheck failure preserves DMA" CHECK ;
: DRAW ( -- ) SURFACE TEXT-DRAW DROP ;
: BAD-COLUMNS ( -- ) 41 200 120 SURFACE TEXT-MODE! ;
: BAD-HEIGHT ( -- ) 80 300 120 SURFACE TEXT-MODE! ;
: BAD-ROW-SIZE ( -- ) 80 200 79 SURFACE TEXT-MODE! ;
: BIG-ROW ( -- ) 80 200 129 SURFACE TEXT-MODE! ;
: TEST-PRECHECKS ( -- )
 80 20 200 PREPARE SNAPSHOT!
 ['] BAD-COLUMNS CATCH TEXT-GEOMETRY-ERROR S" unsupported machine columns rejected" CHECK UNCHANGED
 ['] BAD-HEIGHT CATCH TEXT-GEOMETRY-ERROR S" unsupported surface height rejected" CHECK UNCHANGED
 ['] BAD-ROW-SIZE CATCH TEXT-GEOMETRY-ERROR S" raw row must retain eighty code slots" CHECK UNCHANGED
 ['] BIG-ROW CATCH TEXT-CAPACITY-ERROR S" row capacity checked" CHECK UNCHANGED
 23 CRTC CRTC>FORMAT + 1+ C!
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" raw 24-row geometry remains unsupported" CHECK UNCHANGED
 19 CRTC CRTC>FORMAT + 1+ C!
 $CD CRTC CRTC>FORMAT + C!
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" raw CRTC columns must be eighty" CHECK UNCHANGED
 $CE CRTC CRTC>FORMAT + C! $89 CRTC CRTC>FORMAT + 2 + C!
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" skipline explicitly unsupported" CHECK UNCHANGED
 8 CRTC CRTC>FORMAT + 2 + C!
 ['] DRAW CATCH TEXT-GEOMETRY-ERROR S" incompatible scanline height rejected" CHECK UNCHANGED
 9 CRTC CRTC>FORMAT + 2 + C!
 127999 SURFACE TEXT>CAPACITY + ! SNAPSHOT!
 ['] DRAW CATCH TEXT-CAPACITY-ERROR S" frame capacity verified again before drawing" CHECK UNCHANGED
 FRAME-CAPACITY SURFACE TEXT>CAPACITY + ! TRUE ANK ANK>ROM-BOUND + ! SNAPSHOT!
 ['] DRAW CATCH ANK-ROM-NOT-READY S" active display checks font before clearing" CHECK UNCHANGED
 FALSE ANK ANK>ROM-BOUND + ! $4000 5 WORD! SNAPSHOT!
 ['] DRAW CATCH TEXT-DMA-TRANSFER-ERROR S" initial wrong-direction DMA rejected before clear" CHECK UNCHANGED ;
: TEST-PARTIAL ( -- )
 80 20 200 PREPARE FONT ANK-SOURCE-BYTES 255 FILL 1 $8000 OR $44 PROGRAM-DMA
 SURFACE TEXT-DRAW FALSE S" short DMA returns partial frame" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ 0 S" attribute-short row is deliberately not drawn" CHECK
 SURFACE TEXT>COMPLETE + @ FALSE S" partial frame state incomplete" CHECK
 FRAME C@ 0 S" code prefix without attributes stays black" CHECK FRAME 15 + C@ 0 S" missing attributes do not reuse old row" CHECK
 FRAME 16 + C@ 0 S" missing glyph pixels stay black" CHECK
 FRAME 6400 + C@ 0 S" rows after short transfer remain black" CHECK
 CRTC CRTC-STATUS-PEEK CRTC-U AND CRTC-U S" short frame preserves DMA underflow" CHECK
 80 20 200 PREPARE FONT ANK-SOURCE-BYTES 255 FILL
 119 $8000 OR $C4 PROGRAM-DMA $5000 6 WORD! $4000 7 WORD!
 ['] DRAW CATCH TEXT-DMA-TRANSFER-ERROR S" unsupported reload after first row propagates" CHECK
 SURFACE TEXT>ROWS-DRAWN + @ 1 S" error preserves already rendered row" CHECK
 SURFACE TEXT>COMPLETE + @ FALSE S" error leaves incomplete frame" CHECK
 FRAME C@ 7 S" completed row retained on later error" CHECK
 SURFACE TEXT>MASK + C@ $FF S" completed row opacity retained on later error" CHECK
 SURFACE TEXT>MASK + 800 + C@ 0 S" failed next row has no stale opacity" CHECK
 FRAME 6400 + C@ 0 S" failed row remains black" CHECK
 CRTC CRTC-STATUS-PEEK CRTC-U AND CRTC-U S" mid-frame error reports logical underflow" CHECK ;
TEST-ALL-MODES TEST-FORTY-SKIPS-ODD TEST-LIVE-AND-CLEAR TEST-PRECHECKS TEST-PARTIAL TEST-END BYE
