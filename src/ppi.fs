\ Intel 8255A caller-owned state. New code, MIT; see LICENSE.
\ Mode/BSR facts: Intel 8255A/8255A-5 figs6-16, pp3-104/105,3-110..114.
\ Handshake INTR includes STB/ACK-high gates from primary Intel diagrams.
\ Control readback follows fixed MAME i8255; not a hardware read guarantee.
BASE @ DECIMAL
VOCABULARY PC88-PPI
ALSO PC88-PPI DEFINITIONS
-9040 CONSTANT PPI-STATE-ERROR
-9041 CONSTANT PPI-ARGUMENT-ERROR
-9042 CONSTANT PPI-UNSUPPORTED-ERROR
-9043 CONSTANT PPI-REENTRY-ERROR
$825541 CONSTANT PPI-MAGIC
0 CONSTANT PPI>MARK
1 CELLS CONSTANT PPI>CONTROL
2 CELLS CONSTANT PPI>OUTPUT
5 CELLS CONSTANT PPI>PINS
8 CELLS CONSTANT PPI>INPUT-LATCH
10 CELLS CONSTANT PPI>IBF
12 CELLS CONSTANT PPI>OBF
14 CELLS CONSTANT PPI>INTE
16 CELLS CONSTANT PPI>INTE1
17 CELLS CONSTANT PPI>INTE2
18 CELLS CONSTANT PPI>INTR
20 CELLS CONSTANT PPI>OBSERVER
21 CELLS CONSTANT PPI>NOTIFYING
32 CELLS CONSTANT /PPI
: PPI-CHECK ( ppi -- ppi )
 DUP 0= IF PPI-STATE-ERROR THROW THEN
 DUP PPI>MARK + @ PPI-MAGIC <> IF PPI-STATE-ERROR THROW THEN ;
: PPI-IDLE ( ppi -- ) PPI-CHECK PPI>NOTIFYING + @ IF PPI-REENTRY-ERROR THROW THEN ;
: PPI-PORT-CHECK ( port -- ) 0 3 WITHIN 0= IF PPI-ARGUMENT-ERROR THROW THEN ;
: PPI-REGISTER-CHECK ( reg -- ) 0 4 WITHIN 0= IF PPI-ARGUMENT-ERROR THROW THEN ;
: PPI-CONTROL@ ( ppi -- byte ) PPI-CHECK PPI>CONTROL + @ ;
: PPI-OUTPUT@ { port ppi -- byte }
 ppi PPI-CHECK DROP port PPI-PORT-CHECK ppi PPI>OUTPUT + port CELLS + @ ;
: PPI-INPUT@ { port ppi -- byte }
 ppi PPI-CHECK DROP port PPI-PORT-CHECK ppi PPI>PINS + port CELLS + @ ;
: PPI-GROUP-MODE { port ppi | mode -- mode }
 ppi PPI-CHECK DROP port 0 2 WITHIN 0= IF PPI-ARGUMENT-ERROR THROW THEN
 ppi PPI-CONTROL@ port 0= IF 5 RSHIFT 3 AND 2 MIN ELSE 2 RSHIFT 1 AND THEN ;
: PPI-PORT-INPUT? { port ppi -- flag }
 ppi PPI-CONTROL@ port 0= IF $10 ELSE 2 THEN AND 0<> ;
: PPI-FLAG@ { port field ppi -- value } ppi field + port CELLS + @ ;
: PPI-FLAG! { value port field ppi -- } value 0<> 1 AND ppi field + port CELLS + ! ;
: PPI-INTR@ { port ppi -- bit }
 ppi PPI-CHECK DROP port 0 2 WITHIN 0= IF PPI-ARGUMENT-ERROR THROW THEN
 port PPI>INTR ppi PPI-FLAG@ ;
: PPI-PC-HIGH? { bit ppi -- flag } 2 ppi PPI-INPUT@ 1 bit LSHIFT AND 0<> ;
: PPI-INTR-UPDATE { port ppi | mode level -- }
 port ppi PPI-GROUP-MODE TO mode 0 TO level
 mode 1 = IF
  port ppi PPI-PORT-INPUT? IF
   port PPI>IBF ppi PPI-FLAG@ port 0= IF 4 ELSE 2 THEN ppi PPI-PC-HIGH? AND
  ELSE
   port PPI>OBF ppi PPI-FLAG@ port 0= IF 6 ELSE 2 THEN ppi PPI-PC-HIGH? AND
  THEN port PPI>INTE ppi PPI-FLAG@ AND TO level
 THEN
 mode 2 = IF
  \ Input and output requests share INTRA but retain independent enables.
  0 PPI>IBF ppi PPI-FLAG@ ppi PPI>INTE2 + @ AND 4 ppi PPI-PC-HIGH? AND
  0 PPI>OBF ppi PPI-FLAG@ ppi PPI>INTE1 + @ AND 6 ppi PPI-PC-HIGH? AND OR TO level
 THEN level port PPI>INTR ppi PPI-FLAG! ;
: PPI-PC-FREE-MASK { ppi | mode upper lower -- mask }
 0 ppi PPI-GROUP-MODE TO mode
 mode CASE 0 OF $F0 ENDOF 1 OF 0 ppi PPI-PORT-INPUT? IF $C0 ELSE $30 THEN ENDOF 2 OF 0 ENDOF ENDCASE TO upper
 1 ppi PPI-GROUP-MODE IF mode 0= IF 8 ELSE 0 THEN
 ELSE mode 0= IF $0F ELSE 7 THEN THEN TO lower upper lower OR ;
: PPI-PC-FLAGS { include-inte ppi | mode value -- byte }
 0 TO value 0 ppi PPI-GROUP-MODE TO mode
 mode IF
  0 ppi PPI-INTR@ 3 LSHIFT TO value
  mode 2 = 0 ppi PPI-PORT-INPUT? OR IF
   value 0 PPI>IBF ppi PPI-FLAG@ 5 LSHIFT OR TO value
  ELSE value 0 PPI>OBF ppi PPI-FLAG@ 7 LSHIFT OR TO value THEN
  mode 2 = IF value 0 PPI>OBF ppi PPI-FLAG@ 7 LSHIFT OR TO value THEN
  include-inte IF
   mode 2 = IF value ppi PPI>INTE1 + @ 6 LSHIFT OR ppi PPI>INTE2 + @ 4 LSHIFT OR
   ELSE value 0 PPI>INTE ppi PPI-FLAG@ 0 ppi PPI-PORT-INPUT? IF 4 ELSE 6 THEN LSHIFT OR THEN TO value
  THEN
 THEN
 1 ppi PPI-GROUP-MODE IF
  value 1 ppi PPI-INTR@ OR
  1 ppi PPI-PORT-INPUT? IF 1 PPI>IBF ppi PPI-FLAG@ ELSE 1 PPI>OBF ppi PPI-FLAG@ THEN 1 LSHIFT OR TO value
  include-inte IF value 1 PPI>INTE ppi PPI-FLAG@ 2 LSHIFT OR TO value THEN
 THEN value ;
: PPI-DRIVE-MASK { port ppi | control -- mask }
 ppi PPI-CHECK DROP port PPI-PORT-CHECK ppi PPI-CONTROL@ TO control
 port CASE
  \ In mode2 D4 is ignored: ACK low enables A, ACK high tri-states it.
  0 OF 0 ppi PPI-GROUP-MODE 2 = IF 6 ppi PPI-PC-HIGH? IF 0 ELSE 255 THEN
       ELSE control $10 AND IF 0 ELSE 255 THEN THEN ENDOF
  1 OF control 2 AND IF 0 ELSE 255 THEN ENDOF
  2 OF control 8 AND IF 0 ELSE $F0 THEN control 1 AND IF 0 ELSE $0F THEN OR ppi PPI-PC-FREE-MASK AND
       0 ppi PPI-GROUP-MODE CASE
        0 OF 0 ENDOF 1 OF 0 ppi PPI-PORT-INPUT? IF $28 ELSE $88 THEN ENDOF 2 OF $A8 ENDOF
       ENDCASE OR 1 ppi PPI-GROUP-MODE IF 3 OR THEN ENDOF
 ENDCASE ;
: PPI-DRIVE@ { port ppi | mask -- byte mask }
 port ppi PPI-DRIVE-MASK TO mask
 port ppi PPI-OUTPUT@ port 2 = IF ppi PPI-PC-FREE-MASK AND FALSE ppi PPI-PC-FLAGS OR THEN
 mask AND mask 255 XOR OR mask ;
: (PPI-NOTIFY) { port ppi -- }
 port ppi PPI-DRIVE@ port ppi ppi PPI>OBSERVER + @ EXECUTE ;
: PPI-NOTIFY { port ppi | error -- }
 ppi PPI-IDLE port PPI-PORT-CHECK
 ppi PPI>OBSERVER + @ IF
  TRUE ppi PPI>NOTIFYING + ! port ppi ['] (PPI-NOTIFY) CATCH
  DUP IF >R 2DROP R> THEN TO error
  FALSE ppi PPI>NOTIFYING + ! error THROW
 THEN ;
: PPI-OBSERVE! { xt ppi -- } ppi PPI-IDLE xt ppi PPI>OBSERVER + ! ;
: PPI-SAMPLE-PINS { ppi | mode strobe -- }
 2 0 DO
  I ppi PPI-GROUP-MODE TO mode
  mode IF
   mode 2 = I ppi PPI-PORT-INPUT? OR IF
    I 0= IF 4 ELSE 2 THEN TO strobe
    strobe ppi PPI-PC-HIGH? 0= IF
     I ppi PPI-INPUT@ ppi PPI>INPUT-LATCH + I CELLS + ! 1 I PPI>IBF ppi PPI-FLAG!
    THEN
   THEN
   mode 2 = I ppi PPI-PORT-INPUT? 0= OR IF
    I 0= IF 6 ELSE 2 THEN ppi PPI-PC-HIGH? 0= IF 1 I PPI>OBF ppi PPI-FLAG! THEN
   THEN
   I ppi PPI-INTR-UPDATE
  THEN
 LOOP ;
: PPI-INPUT! { byte port ppi | av am cv cm -- }
 ppi PPI-IDLE port PPI-PORT-CHECK
 0 ppi PPI-DRIVE@ TO am TO av 2 ppi PPI-DRIVE@ TO cm TO cv
 byte 255 AND ppi PPI>PINS + port CELLS + ! ppi PPI-SAMPLE-PINS
 \ Commit all pin/flag changes before publishing A drive then C status.
 0 ppi PPI-DRIVE@ am <> SWAP av <> OR IF 0 ppi PPI-NOTIFY THEN
 2 ppi PPI-DRIVE@ cm <> SWAP cv <> OR IF 2 ppi PPI-NOTIFY THEN ;
: PPI-MODE! { byte ppi -- }
 ppi PPI-IDLE byte 255 AND TO byte
 byte 128 AND 0= IF PPI-ARGUMENT-ERROR THROW THEN
 byte ppi PPI>CONTROL + !
 ppi PPI>OUTPUT + 3 CELLS ERASE
 ppi PPI>INPUT-LATCH + 12 CELLS ERASE
 1 ppi PPI>OBF + ! 1 ppi PPI>OBF + CELL+ !
 3 0 DO I ppi PPI-NOTIFY LOOP ;
: PPI-RESET ( ppi -- ) $9B SWAP PPI-MODE! ;
: PPI-INIT { ppi -- }
 ppi 0= IF PPI-STATE-ERROR THROW THEN
 ppi PPI>MARK + @ PPI-MAGIC = IF ppi PPI-IDLE THEN
 ppi /PPI ERASE PPI-MAGIC ppi PPI>MARK + !
 3 0 DO 255 ppi PPI>PINS + I CELLS + ! LOOP ppi PPI-RESET ;
: PPI-READ { reg ppi | mask -- byte }
 ppi PPI-CHECK DROP reg PPI-REGISTER-CHECK
 reg 3 = IF ppi PPI-CONTROL@ EXIT THEN
 reg 2 < IF
  reg ppi PPI-GROUP-MODE DUP 2 = SWAP 1 = reg ppi PPI-PORT-INPUT? AND OR IF
   ppi PPI-IDLE ppi PPI>INPUT-LATCH + reg CELLS + @
   0 reg PPI>IBF ppi PPI-FLAG! reg ppi PPI-INTR-UPDATE
   0 ppi PPI>INPUT-LATCH + reg CELLS + ! 2 ppi PPI-NOTIFY EXIT
  THEN
 ELSE
  ppi PPI-PC-FREE-MASK TO mask
  2 ppi PPI-DRIVE-MASK mask AND TO mask
  2 ppi PPI-OUTPUT@ mask AND 2 ppi PPI-INPUT@ ppi PPI-PC-FREE-MASK mask 255 XOR AND AND OR
  TRUE ppi PPI-PC-FLAGS OR EXIT
 THEN
 reg ppi PPI-DRIVE-MASK TO mask
 reg ppi PPI-OUTPUT@ mask AND reg ppi PPI-INPUT@ mask 255 XOR AND OR ;
: PPI-BSR! { byte ppi | mask -- }
 ppi PPI-IDLE 1 byte 1 RSHIFT 7 AND LSHIFT TO mask
 2 ppi PPI-OUTPUT@ mask INVERT AND byte 1 AND IF mask OR THEN
 ppi PPI>OUTPUT + 2 CELLS + !
 byte 1 RSHIFT 7 AND { bit -- } byte 1 AND { state -- }
 0 ppi PPI-GROUP-MODE { mode -- }
 mode IF
  bit 3 = IF state 0 PPI>INTR ppi PPI-FLAG! THEN
  mode 2 = IF
   bit 4 = IF state ppi PPI>INTE2 + ! 0 ppi PPI-INTR-UPDATE THEN
   bit 6 = IF state ppi PPI>INTE1 + ! 0 ppi PPI-INTR-UPDATE THEN
   bit 5 = IF state 0 PPI>IBF ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
   bit 7 = IF state 0 PPI>OBF ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
  ELSE
   0 ppi PPI-PORT-INPUT? IF
    bit 4 = IF state 0 PPI>INTE ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
    bit 5 = IF state 0 PPI>IBF ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
   ELSE
    bit 6 = IF state 0 PPI>INTE ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
    bit 7 = IF state 0 PPI>OBF ppi PPI-FLAG! 0 ppi PPI-INTR-UPDATE THEN
   THEN
  THEN
 THEN
 1 ppi PPI-GROUP-MODE IF
  bit 0 = IF state 1 PPI>INTR ppi PPI-FLAG! THEN
  bit 1 = IF state 1 1 ppi PPI-PORT-INPUT? IF PPI>IBF ELSE PPI>OBF THEN ppi PPI-FLAG! 1 ppi PPI-INTR-UPDATE THEN
  bit 2 = IF state 1 PPI>INTE ppi PPI-FLAG! 1 ppi PPI-INTR-UPDATE THEN
 THEN 2 ppi PPI-NOTIFY ;
: PPI-WRITE { byte reg ppi -- }
 ppi PPI-IDLE reg PPI-REGISTER-CHECK byte 255 AND TO byte
 reg 3 = IF byte 128 AND IF byte ppi PPI-MODE! ELSE byte ppi PPI-BSR! THEN EXIT THEN
 reg 2 = reg 0= IF 0 ppi PPI-GROUP-MODE 2 = ELSE FALSE THEN OR reg ppi PPI-DRIVE-MASK 0<> OR IF
  byte ppi PPI>OUTPUT + reg CELLS + !
  reg 2 < IF reg ppi PPI-GROUP-MODE IF 0 reg PPI>OBF ppi PPI-FLAG! reg ppi PPI-INTR-UPDATE THEN THEN
  reg ppi PPI-NOTIFY
  reg 2 < IF reg ppi PPI-GROUP-MODE IF 2 ppi PPI-NOTIFY THEN THEN
 THEN ;
PREVIOUS DEFINITIONS
BASE !
