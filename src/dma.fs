\ Intel 8257 register facts, new caller-owned Forth state machine. MIT; see LICENSE.
\ References and differences: docs/DMA.md. No source translation/text included.
BASE @ DECIMAL
VOCABULARY PC88-DMA
ALSO PC88-DMA DEFINITIONS
-8890 CONSTANT DMA-STATE-ERROR
-8891 CONSTANT DMA-INDEX-ERROR
-8892 CONSTANT DMA-TRANSFER-ERROR
$8257 CONSTANT DMA-MAGIC
0 CONSTANT DMA>MAGIC
1 CELLS CONSTANT DMA>MODE
2 CELLS CONSTANT DMA>FLIP
3 CELLS CONSTANT DMA>STATUS
4 CELLS CONSTANT DMA>REGISTERS
12 CELLS CONSTANT /DMA
$10 CONSTANT DMA-UPDATE
$40 CONSTANT DMA-TC-STOP
$80 CONSTANT DMA-AUTOLOAD
: DMA-CHECK ( context -- context )
 DUP 0= IF DMA-STATE-ERROR THROW THEN
 DUP DMA>MAGIC + @ DMA-MAGIC <> IF DMA-STATE-ERROR THROW THEN ;
: DMA-CHANNEL-CHECK ( channel -- channel )
 DUP 0 4 WITHIN 0= IF DMA-INDEX-ERROR THROW THEN ;
: DMA-REGISTER-CHECK ( register -- register )
 DUP 0 8 WITHIN 0= IF DMA-INDEX-ERROR THROW THEN ;
: DMA-OFFSET-CHECK ( offset -- offset )
 DUP 0 9 WITHIN 0= IF DMA-INDEX-ERROR THROW THEN ;
: DMA-INIT ( context -- )
 DUP 0= IF DMA-STATE-ERROR THROW THEN
 DUP /DMA ERASE DMA-MAGIC SWAP DMA>MAGIC + ! ;
: DMA-REGISTER ( register context -- addr )
 DMA-CHECK SWAP DMA-REGISTER-CHECK CELLS + DMA>REGISTERS + ;
: DMA-ADDRESS@ ( channel context -- address )
 DMA-CHECK SWAP DMA-CHANNEL-CHECK 2* SWAP DMA-REGISTER @ ;
: DMA-COUNT-WORD@ ( channel context -- word )
 DMA-CHECK SWAP DMA-CHANNEL-CHECK 2* 1+ SWAP DMA-REGISTER @ ;
: DMA-COUNT@ ( channel context -- count ) DMA-COUNT-WORD@ $3FFF AND ;
: DMA-TRANSFER@ ( channel context -- transfer ) DMA-COUNT-WORD@ 14 RSHIFT ;
: DMA-MODE@ ( context -- byte ) DMA-CHECK DMA>MODE + @ ;
: DMA-ENABLED? ( channel context -- flag )
 DMA-CHECK SWAP DMA-CHANNEL-CHECK 1 SWAP LSHIFT SWAP DMA-MODE@ AND 0<> ;
: DMA-STATUS-PEEK ( context -- byte ) DMA-CHECK DMA>STATUS + @ ;
: DMA-STATUS@ ( context -- byte )
 DMA-CHECK DMA>STATUS + DUP @ SWAP DUP @ $F0 AND SWAP ! ;
: DMA-READ ( offset context -- byte )
 DMA-CHECK SWAP DMA-OFFSET-CHECK SWAP { offset context -- }
 offset 8 = IF context DMA-STATUS@ EXIT THEN
 offset context DMA-REGISTER @ context DMA>FLIP + @ 8 * RSHIFT 255 AND
 context DMA>FLIP + DUP @ 1 XOR SWAP ! ;
: DMA-REPLACE-BYTE { byte register context | destination shift mask -- }
 register context DMA-REGISTER TO destination
 context DMA>FLIP + @ 8 * TO shift 255 shift LSHIFT TO mask
 destination @ mask INVERT AND byte shift LSHIFT OR $FFFF AND destination ! ;
: DMA-WRITE ( byte offset context -- )
 DMA-CHECK SWAP DMA-OFFSET-CHECK SWAP { byte offset context -- }
 byte 255 AND TO byte
 offset 8 = IF
  byte context DMA>MODE + ! 0 context DMA>FLIP + !
  byte DMA-AUTOLOAD AND 0= IF context DMA>STATUS + DUP @ $0F AND SWAP ! THEN
  EXIT
 THEN
 byte offset context DMA-REPLACE-BYTE
 context DMA-MODE@ DMA-AUTOLOAD AND offset 4 6 WITHIN AND IF
  byte offset 2 + context DMA-REPLACE-BYTE
 THEN
 context DMA>FLIP + DUP @ 1 XOR SWAP ! ;
: DMA-STEP ( channel context -- address transfer terminal performed )
 DMA-CHECK SWAP DMA-CHANNEL-CHECK SWAP
 { channel context | reload word address transfer terminal count-register -- }
 channel context DMA-ENABLED? 0= IF 0 0 FALSE FALSE EXIT THEN
 channel 2 = context DMA-MODE@ DMA-AUTOLOAD AND 0<> AND
 context DMA-STATUS-PEEK DMA-UPDATE AND 0<> AND TO reload
 reload IF 3 ELSE channel THEN context DMA-COUNT-WORD@ TO word
 word 14 RSHIFT TO transfer
 transfer 3 = IF DMA-TRANSFER-ERROR THROW THEN
 reload IF
  6 context DMA-REGISTER 4 context DMA-REGISTER 2 CELLS MOVE
  context DMA>STATUS + DUP @ $0F AND SWAP !
 THEN
 channel context DMA-ADDRESS@ TO address
 word $3FFF AND 0= TO terminal
 channel 2* context DMA-REGISTER address 1+ $FFFF AND SWAP !
 channel 2* 1+ context DMA-REGISTER TO count-register
 word $C000 AND word 1- $3FFF AND OR count-register !
 terminal IF
  context DMA>STATUS + DUP @ 1 channel LSHIFT OR SWAP !
  channel 2 = context DMA-MODE@ DMA-AUTOLOAD AND 0<> AND IF
   context DMA>STATUS + DUP @ DMA-UPDATE OR SWAP !
  ELSE
   context DMA-MODE@ DMA-TC-STOP AND IF
    context DMA>MODE + DUP @ 1 channel LSHIFT INVERT AND SWAP !
   THEN
  THEN
 THEN
 address transfer terminal TRUE ;
PREVIOUS DEFINITIONS
BASE !
