INCLUDE ./../../src/dma.fs
INCLUDE ./../support/assert.fs
ALSO PC88-DMA ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /DMA ALLOT $5678 ,
GUARDED CELL+ CONSTANT DMA-A
CREATE DMA-B /DMA ALLOT CREATE SNAPSHOT /DMA ALLOT
: PREPARE ( -- ) DMA-A DMA-INIT DMA-B DMA-INIT ;
: WORD! { value register context -- }
 value 255 AND register context DMA-WRITE value 8 RSHIFT register context DMA-WRITE ;
: MODE! ( value -- ) 8 DMA-A DMA-WRITE ;
: STEP-A ( channel -- address transfer terminal performed ) DMA-A DMA-STEP ;
: SNAPSHOT! ( -- ) DMA-A SNAPSHOT /DMA MOVE ;
: UNCHANGED ( -- ) DMA-A /DMA SNAPSHOT /DMA COMPARE 0 S" rejected operation preserves complete DMA state" CHECK ;
: DISABLED ( -- )
 FALSE S" disabled performed flag" CHECK FALSE S" disabled terminal placeholder" CHECK
 0 S" disabled transfer placeholder" CHECK 0 S" disabled address placeholder" CHECK ;
: TEST-REGISTERS ( -- )
 PREPARE GUARDED @ $1234 S" leading context guard" CHECK
 GUARDED CELL+ /DMA + @ $5678 S" trailing context guard" CHECK
 DMA-A DMA-MODE@ 0 S" all channels initially disabled" CHECK
 8 0 DO I DMA-A DMA-REGISTER @ 0 S" registers initially zero" CHECK LOOP
 4 0 DO
  $1234 I + I 2* DMA-A WORD!
  $A567 I + I 2* 1+ DMA-A WORD!
  I DMA-A DMA-ADDRESS@ $1234 I + S" address round trip" CHECK
  I DMA-A DMA-COUNT@ $2567 I + S" count only fourteen bits" CHECK
  I DMA-A DMA-TRANSFER@ 2 S" read operation from high count bits" CHECK
  I 2* DMA-A DMA-READ $34 I + S" low address byte read" CHECK
  I 2* DMA-A DMA-READ $12 S" high address byte read" CHECK
  I 2* 1+ DMA-A DMA-READ $67 I + S" low count byte read" CHECK
  I 2* 1+ DMA-A DMA-READ $A5 S" high count byte includes operation" CHECK
 LOOP
 $1FF 0 DMA-A DMA-WRITE 0 DMA-A DMA-ADDRESS@ $12FF S" write byte masked" CHECK
 DMA-A DMA>FLIP + @ 1 S" low write toggles shared byte phase" CHECK
 2 DMA-A DMA-READ $12 S" other channel read uses high phase" CHECK
 DMA-A DMA>FLIP + @ 0 S" read toggles phase shared with writes" CHECK
 $AB 7 DMA-A DMA-WRITE
 3 DMA-A DMA-COUNT@ $25AB S" count register shares low phase" CHECK
 DMA-A DMA>FLIP + @ 1 S" odd byte access leaves high phase" CHECK
 $5A MODE! DMA-A DMA>FLIP + @ 0 S" mode write resets F/L per Intel manual" CHECK
 $EE 2 DMA-A DMA-WRITE 1 DMA-A DMA-ADDRESS@ $12EE S" mode reset restores low write" CHECK
 8 DMA-A DMA-READ DROP DMA-A DMA>FLIP + @ 1 S" status read does not toggle byte phase" CHECK
 $99 MODE! DMA-A DMA>FLIP + @ 0 S" all mode writes reset phase" CHECK ;
: TEST-MODES ( -- )
 PREPARE 256 0 DO
  I MODE! DMA-A DMA-MODE@ I S" all mode bits retained" CHECK
  DMA-A DMA>FLIP + @ 0 S" mode writes leave low phase" CHECK
  4 0 DO I DMA-A DMA-ENABLED? J 1 I LSHIFT AND 0<> S" each channel enable bit independent" CHECK LOOP
 LOOP ;
: TEST-TRANSFER-TYPES ( -- )
 3 0 DO 4 0 DO
  PREPARE $4000 I + I 2* DMA-A WORD!
  J 14 LSHIFT I 2* 1+ DMA-A WORD!
  1 I LSHIFT MODE!
  I STEP-A TRUE S" enabled channel performed" CHECK TRUE S" count zero means one cycle and TC" CHECK
  J S" returned transfer operation" CHECK $4000 I + S" returned pre-cycle address" CHECK
  I DMA-A DMA-ADDRESS@ $4001 I + S" address advanced" CHECK
  I DMA-A DMA-COUNT@ $3FFF S" count wraps at fourteen bits" CHECK
  I DMA-A DMA-TRANSFER@ J S" transfer type preserved by decrement" CHECK
  DMA-A DMA-STATUS-PEEK 1 I LSHIFT S" corresponding TC status latched" CHECK
  I DMA-A DMA-ENABLED? TRUE S" no TC-stop leaves channel enabled" CHECK
 LOOP LOOP ;
: TEST-COUNT-AND-STOP ( -- )
 PREPARE $FFFF 0 DMA-A WORD! 1 1 DMA-A WORD! $41 MODE!
 0 STEP-A TRUE S" first cycle performed" CHECK FALSE S" count one is not terminal yet" CHECK
 0 S" verify operation" CHECK $FFFF S" cycle at final address" CHECK
 0 DMA-A DMA-ADDRESS@ 0 S" address wraps sixteen bits" CHECK
 0 DMA-A DMA-COUNT@ 0 S" count reaches zero before final cycle" CHECK
 0 STEP-A TRUE S" last cycle performed" CHECK TRUE S" final cycle asserts TC" CHECK 2DROP
 0 DMA-A DMA-ENABLED? FALSE S" TC-stop disables completed channel" CHECK
 SNAPSHOT! 0 STEP-A DISABLED UNCHANGED
 PREPARE $3FFF 1 DMA-A WORD! 1 MODE!
 16383 0 DO 0 STEP-A 2DROP 2DROP LOOP
 0 DMA-A DMA-COUNT@ 0 S" maximum block has one cycle left after 16383" CHECK
 DMA-A DMA-STATUS-PEEK 0 S" maximum block not terminal early" CHECK
 0 STEP-A TRUE S" 16384th cycle performed" CHECK TRUE S" maximum block terminal at exactly 16384" CHECK 2DROP ;
: TEST-STATUS ( -- )
 PREPARE $0F MODE! $12 0 DMA-A DMA-WRITE
 0 STEP-A 2DROP 2DROP 2 STEP-A 2DROP 2DROP
 DMA-A DMA-STATUS-PEEK 5 S" TC latches accumulate independently" CHECK
 8 DMA-A DMA-READ 5 S" status read returns old TC flags" CHECK
 DMA-A DMA-STATUS-PEEK 0 S" status read clears TC low four bits" CHECK
 DMA-A DMA>FLIP + @ 1 S" TC status read preserves current high phase" CHECK
 1 MODE! 0 STEP-A 2DROP 2DROP
 DMA-A DMA-STATUS-PEEK 0 S" wrapped count does not falsely reassert TC" CHECK ;
: TEST-AUTOLOAD ( -- )
 PREPARE $C4 MODE!
 $1000 4 DMA-A WORD! $8000 5 DMA-A WORD!
 3 DMA-A DMA-ADDRESS@ $1000 S" autoload channel2 writes mirror address to channel3" CHECK
 3 DMA-A DMA-COUNT-WORD@ $8000 S" autoload mirror includes transfer type" CHECK
 $2000 6 DMA-A WORD! $4001 7 DMA-A WORD!
 2 STEP-A TRUE S" autoload terminal cycle performed" CHECK TRUE S" autoload first block TC" CHECK
 2 S" first block read type" CHECK $1000 S" first block address" CHECK
 2 DMA-A DMA-ADDRESS@ $1001 S" terminal cycle increments old address before deferred reload" CHECK
 2 DMA-A DMA-COUNT@ $3FFF S" terminal count wraps before deferred reload" CHECK
 2 DMA-A DMA-ENABLED? TRUE S" autoload channel2 overrides TC-stop" CHECK
 DMA-A DMA-STATUS-PEEK $14 S" terminal sets TC2 and update pending" CHECK
 8 DMA-A DMA-READ $14 S" status observes TC and pending update" CHECK
 DMA-A DMA-STATUS-PEEK $10 S" status read clears TC but preserves update" CHECK
 0 STEP-A DISABLED DMA-A DMA-STATUS-PEEK $10 S" disabled other channel does not complete update" CHECK
 2 STEP-A TRUE S" first new block cycle performed" CHECK FALSE S" new count one not terminal" CHECK
 1 S" reload replaces transfer type" CHECK $2000 S" reload occurs before selecting new cycle address" CHECK
 2 DMA-A DMA-ADDRESS@ $2001 S" new block address incremented" CHECK
 2 DMA-A DMA-COUNT@ 0 S" new block count decremented" CHECK
 DMA-A DMA-STATUS-PEEK 0 S" first new block completion clears update" CHECK
 3 DMA-A DMA-ADDRESS@ $2000 S" reload leaves channel3 address unchanged" CHECK
 3 DMA-A DMA-COUNT-WORD@ $4001 S" reload leaves channel3 count and transfer unchanged" CHECK
 2 STEP-A TRUE S" next terminal cycle performed" CHECK TRUE S" chained block terminal" CHECK 2DROP
 DMA-A DMA-STATUS-PEEK $14 S" next terminal sets update again" CHECK
 $44 MODE! DMA-A DMA-STATUS-PEEK 4 S" disabling autoload clears only update" CHECK
 2 DMA-A DMA-ADDRESS@ $2002 S" disabling autoload cancels pending reload" CHECK
 2 STEP-A TRUE S" non-autoload channel can continue wrapped count" CHECK FALSE S" canceled reload not terminal" CHECK
 1 S" canceled reload preserves prior transfer type" CHECK $2002 S" canceled reload preserves current address" CHECK ;
: TEST-AUTOLOAD-EDGES ( -- )
 PREPARE $ABCD 6 DMA-A WORD! $84 MODE!
 $12 4 DMA-A DMA-WRITE
 3 DMA-A DMA-ADDRESS@ $AB12 S" low mirror preserves channel3 high byte" CHECK
 $34 4 DMA-A DMA-WRITE
 3 DMA-A DMA-ADDRESS@ $3412 S" high mirror follows shared phase" CHECK
 PREPARE $C4 MODE! $1000 4 DMA-A WORD! 0 5 DMA-A WORD!
 $2000 6 DMA-A WORD! $8000 7 DMA-A WORD!
 2 STEP-A 2DROP 2DROP
 2 STEP-A TRUE S" one-byte reload performed" CHECK TRUE S" one-byte new block terminal immediately" CHECK
 2 S" one-byte reload changes operation" CHECK $2000 S" one-byte reload address" CHECK
 DMA-A DMA-STATUS-PEEK $14 S" consecutive one-byte block leaves next update pending" CHECK
 $C8 MODE!
 DMA-A DMA-STATUS-PEEK $14 S" mode write keeping AL preserves update" CHECK
 3 STEP-A TRUE S" channel3 remains usable during autoload" CHECK TRUE S" channel3 terminal" CHECK
 2 S" channel3 transfer operation" CHECK $2000 S" channel3 current address" CHECK
 3 DMA-A DMA-ENABLED? FALSE S" TC-stop still applies to channel3 in autoload mode" CHECK
 DMA-A DMA-STATUS-PEEK $1C S" channel3 cycle does not complete channel2 update" CHECK
 $C4 MODE! 2 STEP-A TRUE S" channel2 can reload updated channel3" CHECK FALSE S" channel3 wrapped count supplies nonterminal block" CHECK
 2 S" updated channel3 operation retained" CHECK $2001 S" updated channel3 address supplies next block" CHECK
 DMA-A DMA-STATUS-PEEK $0C S" channel2 completion clears only update retaining TC latches" CHECK ;
: ILLEGAL-STEP ( -- ) 0 STEP-A 2DROP 2DROP ;
: ILLEGAL-RELOAD ( -- ) 2 STEP-A 2DROP 2DROP ;
: BAD-OFFSET ( -- ) $FF 9 DMA-A DMA-WRITE ;
: NEGATIVE-OFFSET ( -- ) -1 DMA-A DMA-READ DROP ;
: BAD-CHANNEL ( -- ) 4 DMA-A DMA-STEP 2DROP 2DROP ;
: NULL-CONTEXT ( -- ) 0 DMA-MODE@ DROP ;
: TEST-ERRORS-AND-CONTEXTS ( -- )
 PREPARE $C000 1 DMA-A WORD!
 SNAPSHOT! 0 STEP-A DISABLED UNCHANGED
 1 MODE! SNAPSHOT!
 ['] ILLEGAL-STEP CATCH DMA-TRANSFER-ERROR S" reserved operation rejected at execution" CHECK UNCHANGED
 0 DMA-A DMA-COUNT-WORD@ $C000 S" illegal operation remains readable" CHECK
 ['] BAD-OFFSET CATCH DMA-INDEX-ERROR S" bad write offset rejected" CHECK UNCHANGED
 ['] NEGATIVE-OFFSET CATCH DMA-INDEX-ERROR S" negative read offset rejected" CHECK UNCHANGED
 ['] BAD-CHANNEL CATCH DMA-INDEX-ERROR S" bad channel rejected" CHECK UNCHANGED
 ['] NULL-CONTEXT CATCH DMA-STATE-ERROR S" null context rejected" CHECK
 PREPARE $84 MODE! $8000 5 DMA-A WORD! $C000 7 DMA-A WORD!
 2 STEP-A 2DROP 2DROP SNAPSHOT!
 ['] ILLEGAL-RELOAD CATCH DMA-TRANSFER-ERROR S" illegal pending reload rejected before mutation" CHECK UNCHANGED
 SNAPSHOT!
 256 0 DO I 8 DMA-B DMA-WRITE 8 0 DO I J + I DMA-B DMA-WRITE LOOP LOOP
 DMA-A /DMA SNAPSHOT /DMA COMPARE 0 S" independent context registers mode phase and status" CHECK
 GUARDED @ $1234 S" leading guard after transfer corpus" CHECK
 GUARDED CELL+ /DMA + @ $5678 S" trailing guard after transfer corpus" CHECK ;
TEST-REGISTERS TEST-MODES TEST-TRANSFER-TYPES TEST-COUNT-AND-STOP TEST-STATUS TEST-AUTOLOAD TEST-AUTOLOAD-EDGES TEST-ERRORS-AND-CONTEXTS
TEST-END BYE
