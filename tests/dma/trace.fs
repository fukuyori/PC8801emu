INCLUDE ./../../src/dma-trace.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-MEMORY ALSO PC88-CRTC ALSO PC88-DMA
ALSO PC88-TEXT-DMA ALSO PC88-TIME ALSO PC88-DMA-TRACE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE C /CRTC ALLOT CREATE D /DMA ALLOT CREATE R /TEXT-DMA ALLOT CREATE BUF 16 ALLOT
CREATE TR /DT ALLOT /DT-RECORD ALLOT CREATE DATA 4 /DT-RECORD * ALLOT CREATE REC /DT-RECORD ALLOT
CREATE DS /DMA ALLOT CREATE RS /TEXT-DMA ALLOT CREATE BS 16 ALLOT
: WORD! { value register -- } value 255 AND register D DMA-WRITE value 8 RSHIFT register D DMA-WRITE ;
: FRESH ( -- ) DT-ACTIVE @ IF TR DT-DETACH THEN
 C CRTC-INIT $20 C CRTC-COMMAND! D DMA-INIT C D BUF 16 R TEXT-DMA-INIT
 TRUE HIGH-MEMORY ! $41 MAIN-RAM $1000 + C! $42 MAIN-RAM $1001 + C! $55 TEXT-RAM C!
 4 8 D DMA-WRITE $1000 4 WORD! $8001 5 WORD! DATA 4 TR DT-INIT TR DT-ATTACH ;
: ROW ( -- ) 4 R TEXT-DMA-ROW 2DROP ;
: POP ( -- ) REC TR DT-POP TRUE S" record available" CHECK ;
: FIELD@ ( offset -- n ) REC + @ ;
: TEST-PERFORMED ( -- )
 FRESH 2 R TEXT-DMA-ROW TRUE S" row complete" CHECK 2 S" actual bytes" CHECK POP
 DTR>ROW FIELD@ R S" row identity" CHECK DTR>ADDRESS FIELD@ $1000 S" physical address" CHECK
 DTR>TRANSFER FIELD@ 2 S" read transfer" CHECK DTR>TERMINAL FIELD@ FALSE S" first nonterminal" CHECK
 DTR>SOURCE FIELD@ 0 S" main physical source" CHECK DTR>MARKER FIELD@ 0 S" explicit manual marker" CHECK
 DTR>AT FIELD@ -1 S" no invented occurrence" CHECK DTR>APPLIED FIELD@ -1 S" no invented applied time" CHECK
 POP DTR>TERMINAL FIELD@ TRUE S" actual terminal" CHECK
 FRESH $F000 4 WORD! $8000 5 WORD! 1 R TEXT-DMA-ROW 2DROP POP
 DTR>SOURCE FIELD@ 1 S" dedicated text physical source" CHECK BUF C@ $55 S" text actual byte" CHECK
 FRESH FALSE HIGH-MEMORY ! $F000 4 WORD! 1 R TEXT-DMA-ROW 2DROP POP DTR>SOURCE FIELD@ 0 S" low mode uses main physical source" CHECK ;
: TEST-DISABLED ( -- )
 FRESH 0 8 D DMA-WRITE ROW TR DT-COUNT@ 0 S" disabled no performed record" CHECK
 FRESH 0 C CRTC-COMMAND! ROW TR DT-COUNT@ 0 S" display off no performed record" CHECK
 FRESH 0 R TEXT-DMA-ROW 2DROP TR DT-COUNT@ 0 S" zero length no performed record" CHECK ;
: TEST-AUTOLOAD ( -- )
 FRESH $C4 8 D DMA-WRITE $2000 6 WORD! $8000 7 WORD! ROW
 TR DT-COUNT@ 4 S" four performed across autoload" CHECK
 POP DTR>ADDRESS FIELD@ $1000 S" first block start" CHECK POP DTR>TERMINAL FIELD@ TRUE S" first block TC" CHECK
 POP DTR>ADDRESS FIELD@ $2000 S" reloaded actual address" CHECK DTR>TERMINAL FIELD@ TRUE S" one byte reload TC" CHECK
 POP DTR>ADDRESS FIELD@ $2000 S" next reload repeats address" CHECK
 FRESH $C4 8 D DMA-WRITE $2000 6 WORD! $4000 7 WORD!
 ['] ROW CATCH TEXT-DMA-TRANSFER-ERROR S" invalid autoload preserves original error" CHECK
 R TD>SIZE + @ 2 S" successful byte prefix retained" CHECK TR DT-COUNT@ 2 S" failed transfer no fake record" CHECK
 TD-TRACE-BUSY @ FALSE S" row guard cleaned after transfer error" CHECK ;
: FAIL-OBSERVER ( address transfer terminal source row -- ) 2DROP 2DROP DROP -7788 THROW ;
: REENTER ( address transfer terminal source row -- ) 2DROP 2DROP DROP ROW ;
: TEST-THROW ( -- )
 FRESH ['] FAIL-OBSERVER IS TD-BYTE-OBSERVER ['] ROW CATCH -7788 S" observer original error" CHECK
 R TD>SIZE + @ 1 S" observer error after buffer commit" CHECK 2 D DMA-ADDRESS@ $1001 S" DMA address committed before error" CHECK
 BUF C@ $41 S" actual read retained" CHECK TD-TRACE-BUSY @ FALSE S" observer throw cleans row guard" CHECK
 ['] DT-RECORD IS TD-BYTE-OBSERVER TR DT-DETACH
 FRESH ['] REENTER IS TD-BYTE-OBSERVER ['] ROW CATCH DT-REENTRY-ERROR S" recursive row rejected" CHECK
 TD-TRACE-BUSY @ FALSE S" recursion cleans row guard" CHECK ['] DT-RECORD IS TD-BYTE-OBSERVER ;
: TEST-OVERFLOW ( -- )
 FRESH 6 R TEXT-DMA-ROW 2DROP TR DT-COUNT@ 4 S" bounded trace keeps prefix" CHECK TR DT-DROPPED@ 2 S" loss counted" CHECK
 POP POP 2 R TEXT-DMA-ROW 2DROP TR DT-COUNT@ 4 S" FIFO slots reused" CHECK
 TIME-MAX TR DT>DROPPED + ! ROW TR DT-DROPPED@ TIME-MAX S" dropped saturation" CHECK ;
: FOREIGN ( address transfer terminal source row -- ) 2DROP 2DROP DROP ;
: DETACH ( -- ) TR DT-DETACH ; : ATTACH ( -- ) TR DT-ATTACH ;
: TEST-OWNER ( -- )
 FRESH ['] FOREIGN IS TD-BYTE-OBSERVER ['] DETACH CATCH DT-OWNER-ERROR S" foreign hook refusal" CHECK
 ['] TD-BYTE-OBSERVER DEFER@ ['] FOREIGN S" foreign hook preserved" CHECK DT-ACTIVE @ TR S" owner retained" CHECK
 ['] DT-RECORD IS TD-BYTE-OBSERVER TR DT-DETACH ['] FOREIGN IS TD-BYTE-OBSERVER
 ['] ATTACH CATCH DT-OWNER-ERROR S" attach does not replace foreign hook" CHECK
 ['] (NO-TD-BYTE-OBSERVER) IS TD-BYTE-OBSERVER TR DT-ATTACH ;
: TEST-NONINTERFERENCE ( -- )
 FRESH TR DT-DETACH ROW D DS /DMA MOVE R RS /TEXT-DMA MOVE BUF BS 16 MOVE
 FRESH ROW D /DMA DS /DMA COMPARE 0 S" DMA identical recorded/noop" CHECK
 R /TEXT-DMA RS /TEXT-DMA COMPARE 0 S" row identical recorded/noop" CHECK BUF 16 BS 16 COMPARE 0 S" buffer identical recorded/noop" CHECK ;
TEST-PERFORMED TEST-DISABLED TEST-AUTOLOAD TEST-THROW TEST-OVERFLOW TEST-OWNER TEST-NONINTERFERENCE
TR DT-DETACH DEPTH 0 S" balanced stack" CHECK TEST-END BYE
