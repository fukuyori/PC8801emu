INCLUDE ./../../src/text-dma.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-CRTC ALSO PC88-DMA ALSO PC88-TEXT-DMA ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CRTC-A /CRTC ALLOT CREATE CRTC-B /CRTC ALLOT
CREATE DMA-A /DMA ALLOT CREATE DMA-B /DMA ALLOT
CREATE ROW-A /TEXT-DMA ALLOT CREATE ROW-B /TEXT-DMA ALLOT
CREATE GUARDED $1234 , 16 ALLOT $5678 ,
GUARDED CELL+ CONSTANT BUFFER-A
CREATE BUFFER-B 16 ALLOT
CREATE SNAP-ROW /TEXT-DMA ALLOT CREATE SNAP-DMA /DMA ALLOT CREATE SNAP-CRTC /CRTC ALLOT
CREATE SNAP-BUFFER 16 ALLOT
CREATE SNAP-MAIN /CPU ALLOT CREATE SNAP-SUB /CPU ALLOT
CREATE SNAP-MAIN-RAM 65536 ALLOT CREATE SNAP-SUB-RAM 65536 ALLOT
CREATE SNAP-TEXT /TEXT-RAM ALLOT CREATE SNAP-GVRAM /GVRAM-PLANE 3 * ALLOT
: WORD! { value register dma -- }
 value 255 AND register dma DMA-WRITE value 8 RSHIFT register dma DMA-WRITE ;
: PROGRAM-DMA { address count mode dma -- }
 mode 8 dma DMA-WRITE address 4 dma WORD! count 5 dma WORD! ;
: PREPARE ( -- )
 ROM-COUNT 0 DO I ROM-BUFFER I ROM-SIZE I $20 + FILL TRUE I ROM-READY-ADDR ! LOOP
 ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 MAIN-RAM 65536 $11 FILL TEXT-RAM /TEXT-RAM $22 FILL
 GRAPHICS-RAM /GVRAM-PLANE 3 * $33 FILL
 S" ABCDEFGH" MAIN-RAM $1000 + SWAP MOVE
 S" XYZabcde" MAIN-RAM $2000 + SWAP MOVE
 SUB-RAM 65536 $77 FILL SUB-RAM SUB-CPU CPU-INIT
 CRTC-A CRTC-INIT CRTC-B CRTC-INIT DMA-A DMA-INIT DMA-B DMA-INIT
 $20 CRTC-A CRTC-COMMAND! $20 CRTC-B CRTC-COMMAND!
 BUFFER-A 16 $EE FILL BUFFER-B 16 $DD FILL
 CRTC-A DMA-A BUFFER-A 16 ROW-A TEXT-DMA-INIT
 CRTC-B DMA-B BUFFER-B 16 ROW-B TEXT-DMA-INIT ;
: SNAPSHOT! ( -- )
 ROW-A SNAP-ROW /TEXT-DMA MOVE DMA-A SNAP-DMA /DMA MOVE
 CRTC-A SNAP-CRTC /CRTC MOVE BUFFER-A SNAP-BUFFER 16 MOVE ;
: UNCHANGED ( -- )
 ROW-A /TEXT-DMA SNAP-ROW /TEXT-DMA COMPARE 0 S" failure preserves old row metadata" CHECK
 DMA-A /DMA SNAP-DMA /DMA COMPARE 0 S" failure preserves DMA state" CHECK
 CRTC-A /CRTC SNAP-CRTC /CRTC COMPARE 0 S" failure preserves CRTC state" CHECK
 BUFFER-A 16 SNAP-BUFFER 16 COMPARE 0 S" failure preserves old row bytes" CHECK ;
: TEST-TRANSFER ( -- )
 PREPARE $1000 $8003 $44 DMA-A PROGRAM-DMA
 4 ROW-A TEXT-DMA-ROW TRUE S" known row complete" CHECK 4 S" known row byte count" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" ABCD" COMPARE 0 S" known row actual raw bytes" CHECK
 BUFFER-A C@ $41 S" first character byte" CHECK BUFFER-A 3 + C@ $44 S" last character byte" CHECK
 ROW-A TD>TC-SEEN + @ TRUE S" exact end-of-row TC observed" CHECK
 ROW-A TD>REASON + @ TD-COMPLETE S" completed row reason" CHECK
 2 DMA-A DMA-ADDRESS@ $1004 S" DMA advances by actual bytes" CHECK
 2 DMA-A DMA-COUNT@ $3FFF S" terminal count wraps" CHECK
 2 DMA-A DMA-ENABLED? FALSE S" TC-stop disables channel2" CHECK
 DMA-A DMA-STATUS-PEEK 4 S" terminal count status connected" CHECK
 CRTC-A CRTC-STATUS-PEEK CRTC-U AND 0 S" full row has no underflow" CHECK
 GUARDED @ $1234 S" row leading guard" CHECK GUARDED CELL+ 16 + @ $5678 S" row trailing guard" CHECK
 PREPARE $1000 3 $44 DMA-A PROGRAM-DMA
 4 ROW-A TEXT-DMA-ROW TRUE S" PC88 verify compatibility supplies bytes" CHECK 4 S" verify byte count" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" ABCD" COMPARE 0 S" verify compatibility actual bytes" CHECK ;
: TEST-PHYSICAL-MEMORY ( -- )
 PREPARE
 $44 MAIN-RAM $F000 + C! $55 TEXT-RAM C! $66 GRAPHICS-RAM $3000 + C!
 $31 MAIN-GFX! $90 MAIN-MISC! $20 MAIN-WINDOW! 0 MAIN-GVRAM!
 $1000 READ $21 S" CPU currently sees ROM not physical backing" CHECK
 $1000 TEXT-DMA-READ $41 S" DMA bypasses CPU ROM" CHECK
 $8000 TEXT-DMA-READ $11 S" DMA bypasses CPU text window" CHECK
 $F000 READ $66 S" CPU currently sees GVRAM not Text" CHECK
 $F000 TEXT-DMA-READ $55 S" DMA selects dedicated Text regardless GVRAM and TMODE" CHECK
 3 MAIN-GVRAM! $F000 READ $44 S" CPU TMODE chooses backing main RAM" CHECK
 $F000 TEXT-DMA-READ $55 S" DMA remains Text when CPU TMODE selects main" CHECK
 $80 MAIN-MISC! $F000 READ $55 S" CPU TMODE can choose Text" CHECK
 $F000 TEXT-DMA-READ $55 S" DMA Text unchanged" CHECK
 0 HIGH-MEMORY ! $F000 TEXT-DMA-READ $44 S" low mode DMA reads physical main RAM" CHECK
 TRUE HIGH-MEMORY !
 $A0 MAIN-RAM $EFFE + C! $A1 MAIN-RAM $EFFF + C!
 $B0 TEXT-RAM C! $B1 TEXT-RAM 1+ C!
 $EFFE $8003 $44 DMA-A PROGRAM-DMA
 4 ROW-A TEXT-DMA-ROW TRUE S" row crosses MAIN to dedicated Text boundary" CHECK 4 S" boundary row count" CHECK
 BUFFER-A C@ $A0 S" pre-Text physical byte zero" CHECK BUFFER-A 1+ C@ $A1 S" pre-Text physical byte one" CHECK
 BUFFER-A 2 + C@ $B0 S" boundary selects Text zero" CHECK BUFFER-A 3 + C@ $B1 S" boundary selects Text one" CHECK
 $A1 TEXT-RAM $FFF + C! $B2 MAIN-RAM C!
 $FFFF $8001 $44 DMA-A PROGRAM-DMA
 2 ROW-A TEXT-DMA-ROW TRUE S" wrapping row complete" CHECK 2 S" wrapping row count" CHECK
 BUFFER-A C@ $A1 S" last Text address read" CHECK BUFFER-A 1+ C@ $B2 S" wrap reads physical main zero" CHECK
 2 DMA-A DMA-ADDRESS@ 1 S" DMA wrap end address" CHECK ;
: TEST-SHORT-ROW ( -- )
 PREPARE $1000 $8001 $44 DMA-A PROGRAM-DMA
 4 ROW-A TEXT-DMA-ROW FALSE S" early TC-stop leaves incomplete row" CHECK 2 S" early TC prefix count" CHECK
 BUFFER-A 2 S" AB" COMPARE 0 S" partial prefix retained" CHECK
 BUFFER-A 2 + C@ $EE S" short row does not overwrite remaining capacity" CHECK
 ROW-A TD>REASON + @ TD-DMA-DISABLED S" short row reason" CHECK
 ROW-A TD>TC-SEEN + @ TRUE S" short row records TC" CHECK
 CRTC-A CRTC-STATUS@ $98 S" active short row raises logical CRTC underflow" CHECK
 CRTC-A CRTC-STATUS-PEEK $90 S" status read clears underflow" CHECK
 PREPARE $1000 $8000 4 DMA-A PROGRAM-DMA
 3 ROW-A TEXT-DMA-ROW TRUE S" TC without stop can continue requested raw bytes" CHECK 3 S" non-stop prefix count" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" ABC" COMPARE 0 S" non-stop count wrap bytes" CHECK
 ROW-A TD>TC-SEEN + @ TRUE S" non-stop row observed intermediate TC" CHECK ;
: TEST-IDLE ( -- )
 PREPARE $1000 $C000 4 DMA-A PROGRAM-DMA 0 CRTC-A CRTC-COMMAND!
 DMA-A SNAP-DMA /DMA MOVE
 1 ROW-A TEXT-DMA-ROW FALSE S" display-off row incomplete" CHECK 0 S" display-off no transfer" CHECK
 DMA-A /DMA SNAP-DMA /DMA COMPARE 0 S" display-off leaves invalid unused DMA unchanged" CHECK
 CRTC-A CRTC-STATUS-PEEK CRTC-U AND 0 S" display-off raises no underflow" CHECK
 ROW-A TD>REASON + @ TD-DISPLAY-OFF S" display-off reason" CHECK
 $20 CRTC-A CRTC-COMMAND!
 0 ROW-A TEXT-DMA-ROW TRUE S" zero requested bytes complete despite unused invalid transfer" CHECK 0 S" zero requested count" CHECK
 CRTC-A CRTC-STATUS-PEEK CRTC-U AND 0 S" zero request raises no underflow" CHECK
 0 8 DMA-A DMA-WRITE
 1 ROW-A TEXT-DMA-ROW FALSE S" disabled DMA incomplete" CHECK 0 S" disabled DMA transfers nothing" CHECK
 CRTC-A CRTC-STATUS-PEEK CRTC-U AND CRTC-U S" enabled display with disabled DMA has row underflow" CHECK ;
: TEST-AUTOLOAD ( -- )
 PREPARE $1000 $8001 $C4 DMA-A PROGRAM-DMA
 $2000 6 DMA-A WORD! $8002 7 DMA-A WORD!
 5 ROW-A TEXT-DMA-ROW TRUE S" autoload fills row across TC boundary" CHECK 5 S" autoload complete count" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" ABXYZ" COMPARE 0 S" autoload raw byte sequence" CHECK
 3 DMA-A DMA-ADDRESS@ $2000 S" autoload does not advance reload source" CHECK
 2 DMA-A DMA-ADDRESS@ $2003 S" autoload current address after second block" CHECK
 DMA-A DMA-STATUS-PEEK $14 S" second terminal leaves update pending" CHECK
 2 ROW-A TEXT-DMA-ROW TRUE S" next row continues pending autoload" CHECK 2 S" next row count" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" XY" COMPARE 0 S" next row begins at reload source" CHECK
 ROW-A TD>TC-SEEN + @ FALSE S" next row ends before another terminal" CHECK
 DMA-A DMA-STATUS-PEEK 4 S" update completed without clearing latched TC" CHECK ;
: TOO-LARGE ( -- ) 17 ROW-A TEXT-DMA-ROW 2DROP ;
: NEGATIVE-SIZE ( -- ) -1 ROW-A TEXT-DMA-ROW 2DROP ;
: BAD-ROW ( -- ) 4 ROW-A TEXT-DMA-ROW 2DROP ;
: BAD-INIT ( -- ) CRTC-A DMA-A BUFFER-A -1 ROW-A TEXT-DMA-INIT ;
: TEST-ERRORS ( -- )
 PREPARE $1000 $800F $44 DMA-A PROGRAM-DMA
 16 ROW-A TEXT-DMA-ROW TRUE S" exact caller buffer capacity accepted" CHECK 16 S" exact capacity size" CHECK
 GUARDED CELL+ 16 + @ $5678 S" exact capacity preserves trailing guard" CHECK
 PREPARE $1000 $8003 $44 DMA-A PROGRAM-DMA 4 ROW-A TEXT-DMA-ROW 2DROP SNAPSHOT!
 ['] TOO-LARGE CATCH TEXT-DMA-CAPACITY-ERROR S" capacity overflow rejected" CHECK UNCHANGED
 ['] NEGATIVE-SIZE CATCH TEXT-DMA-ARGUMENT-ERROR S" negative row size rejected" CHECK UNCHANGED
 ['] BAD-INIT CATCH TEXT-DMA-ARGUMENT-ERROR S" invalid capacity initializer rejected" CHECK UNCHANGED
 $1000 $4003 4 DMA-A PROGRAM-DMA SNAPSHOT!
 ['] BAD-ROW CATCH TEXT-DMA-TRANSFER-ERROR S" wrong-direction initial transfer rejected" CHECK UNCHANGED
 $1000 $C003 4 DMA-A PROGRAM-DMA SNAPSHOT!
 ['] BAD-ROW CATCH TEXT-DMA-TRANSFER-ERROR S" illegal initial transfer rejected" CHECK UNCHANGED
 PREPARE $1000 $8001 $C4 DMA-A PROGRAM-DMA $2000 6 DMA-A WORD! $4001 7 DMA-A WORD!
 ['] BAD-ROW CATCH TEXT-DMA-TRANSFER-ERROR S" invalid next block rejected before invalid cycle" CHECK
 ROW-A TD>SIZE + @ 2 S" mid-row error retains prefix size" CHECK
 BUFFER-A 2 S" AB" COMPARE 0 S" mid-row error retains actual prefix" CHECK
 BUFFER-A 2 + C@ $EE S" rejected next block writes no byte" CHECK
 2 DMA-A DMA-ADDRESS@ $1002 S" mid-row error retains completed DMA progress" CHECK
 2 DMA-A DMA-TRANSFER@ 2 S" invalid reload did not replace valid old mode" CHECK
 DMA-A DMA-STATUS-PEEK $14 S" invalid reload leaves update pending" CHECK
 ROW-A TD>REASON + @ TD-BAD-TRANSFER S" invalid next-block reason" CHECK
 CRTC-A CRTC-STATUS-PEEK CRTC-U AND CRTC-U S" mid-row error raises underflow" CHECK ;
: TEST-INDEPENDENCE ( -- )
 PREPARE $1000 $8003 $44 DMA-A PROGRAM-DMA $2000 $8003 $44 DMA-B PROGRAM-DMA
 ROW-B SNAP-ROW /TEXT-DMA MOVE DMA-B SNAP-DMA /DMA MOVE CRTC-B SNAP-CRTC /CRTC MOVE
 MAIN-CPU CPU-SELECT 123 CYCLES ! $1111 R.PC ! CPU-FLUSH
 SUB-CPU CPU-SELECT 456 CYCLES ! $2222 R.PC ! CPU-FLUSH
 MAIN-CPU SNAP-MAIN /CPU MOVE SUB-CPU SNAP-SUB /CPU MOVE
 MAIN-RAM SNAP-MAIN-RAM 65536 MOVE SUB-RAM SNAP-SUB-RAM 65536 MOVE
 TEXT-RAM SNAP-TEXT /TEXT-RAM MOVE GRAPHICS-RAM SNAP-GVRAM /GVRAM-PLANE 3 * MOVE
 4 ROW-A TEXT-DMA-ROW 2DROP
 ACTIVE-CPU @ SUB-CPU S" physical read never selects CPU" CHECK
 CPU-FLUSH
 MAIN-CPU /CPU SNAP-MAIN /CPU COMPARE 0 S" entire main state and page maps unchanged" CHECK
 SUB-CPU /CPU SNAP-SUB /CPU COMPARE 0 S" entire sub state and page maps unchanged" CHECK
 MAIN-RAM 65536 SNAP-MAIN-RAM 65536 COMPARE 0 S" DMA read leaves physical main RAM unchanged" CHECK
 SUB-RAM 65536 SNAP-SUB-RAM 65536 COMPARE 0 S" DMA read leaves sub RAM unchanged" CHECK
 TEXT-RAM /TEXT-RAM SNAP-TEXT /TEXT-RAM COMPARE 0 S" DMA read leaves dedicated Text unchanged" CHECK
 GRAPHICS-RAM /GVRAM-PLANE 3 * SNAP-GVRAM /GVRAM-PLANE 3 * COMPARE 0 S" DMA read leaves GVRAM unchanged" CHECK
 ROW-B /TEXT-DMA SNAP-ROW /TEXT-DMA COMPARE 0 S" second raw-row context unchanged" CHECK
 DMA-B /DMA SNAP-DMA /DMA COMPARE 0 S" second DMA context unchanged" CHECK
 CRTC-B /CRTC SNAP-CRTC /CRTC COMPARE 0 S" second CRTC context unchanged" CHECK
 BUFFER-B C@ $DD S" second row buffer unchanged" CHECK
 4 ROW-B TEXT-DMA-ROW TRUE S" second context independently transfers" CHECK 4 S" second context count" CHECK
 ROW-B TEXT-DMA-BUFFER@ S" XYZa" COMPARE 0 S" second context actual raw bytes" CHECK
 ROW-A TEXT-DMA-BUFFER@ S" ABCD" COMPARE 0 S" second transfer preserves first context output" CHECK ;
TEST-TRANSFER TEST-PHYSICAL-MEMORY TEST-SHORT-ROW TEST-IDLE TEST-AUTOLOAD TEST-ERRORS TEST-INDEPENDENCE
TEST-END BYE
