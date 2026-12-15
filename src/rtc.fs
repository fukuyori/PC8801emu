\ uPD1990A serial register state, derived from fixed MAME upd1990a.cpp/.h.
\ MAME 922fe7634458e210f17941c021cf597fa391323e, BSD-3-Clause.
\ Copyright holders: Curt Coder, hap. See LICENSES/BSD-3-Clause-RTC.txt.
\ Local changes: caller-owned 1990-only state, raw seed API and validation.
\ No clock progression, TP/test clock or periodic DOUT pulses implemented here.
BASE @ DECIMAL
VOCABULARY PC88-RTC
ALSO PC88-RTC DEFINITIONS
-8930 CONSTANT RTC-ARGUMENT-ERROR
5 CONSTANT RTC-SERIAL-BYTES
0 CONSTANT RTC>TIME
5 CONSTANT RTC>SHIFT
10 ALIGNED CONSTANT RTC>YEAR
RTC>YEAR CELL+ CONSTANT RTC>COMMAND
RTC>COMMAND CELL+ CONSTANT RTC>UNLATCHED
RTC>UNLATCHED CELL+ CONSTANT RTC>DIN
RTC>DIN CELL+ CONSTANT RTC>STB
RTC>STB CELL+ CONSTANT RTC>CLK
RTC>CLK CELL+ CONSTANT RTC>DOUT
RTC>DOUT CELL+ CONSTANT RTC>HELD
RTC>HELD CELL+ CONSTANT RTC>TP-HZ
RTC>TP-HZ CELL+ CONSTANT RTC>TEST
RTC>TEST CELL+ CONSTANT /RTC
\ Software initialization with PC-88 CS/OE tied high, not a hardware RESET pin.
: RTC-INIT ( rtc -- ) /RTC ERASE ;
: RTC-SEED { raw year rtc -- }
 raw 0= year 0 10000 WITHIN 0= OR IF RTC-ARGUMENT-ERROR THROW THEN
 raw rtc RTC>TIME + RTC-SERIAL-BYTES MOVE year rtc RTC>YEAR + ! ;
: RTC-TIME ( rtc -- addr bytes ) RTC>TIME + RTC-SERIAL-BYTES ;
: RTC-SHIFT-DATA ( rtc -- addr bytes ) RTC>SHIFT + RTC-SERIAL-BYTES ;
: RTC-YEAR@ ( rtc -- year ) RTC>YEAR + @ ;
: RTC-COMMAND@ ( rtc -- command ) RTC>COMMAND + @ ;
: RTC-HELD? ( rtc -- flag ) RTC>HELD + @ ;
: RTC-TEST? ( rtc -- flag ) RTC>TEST + @ ;
: RTC-TP-HZ@ ( rtc -- hz|0 ) RTC>TP-HZ + @ ;
: RTC-DATA@ ( rtc -- bit ) RTC>DOUT + @ ;
: RTC-CONTROL! { value rtc -- }
 value 255 AND TO value
 value 7 AND rtc RTC>UNLATCHED + ! value 3 RSHIFT 1 AND rtc RTC>DIN + ! ;
: RTC-LSB ( rtc -- ) DUP RTC>SHIFT + C@ 1 AND SWAP RTC>DOUT + ! ;
: RTC-APPLY { rtc | command was-test -- }
 rtc RTC-TEST? TO was-test
 rtc RTC>UNLATCHED + @ TO command command rtc RTC>COMMAND + !
 command 0= command 4 7 WITHIN OR IF FALSE rtc RTC>TEST + ! THEN
 command CASE
  0 OF FALSE rtc RTC>HELD + !
       was-test rtc RTC-TP-HZ@ 0= OR IF 64 rtc RTC>TP-HZ + ! THEN ENDOF
  1 OF FALSE rtc RTC>HELD + ! rtc RTC-LSB
       was-test IF 32 rtc RTC>TP-HZ + ! THEN ENDOF
  2 OF TRUE rtc RTC>HELD + !
       rtc RTC>SHIFT + rtc RTC>TIME + RTC-SERIAL-BYTES MOVE rtc RTC-LSB
       was-test IF 0 rtc RTC>TP-HZ + ! THEN ENDOF
  3 OF FALSE rtc RTC>HELD + !
       rtc RTC>TIME + rtc RTC>SHIFT + RTC-SERIAL-BYTES MOVE
       was-test IF 32 rtc RTC>TP-HZ + ! THEN ENDOF
  4 OF 64 rtc RTC>TP-HZ + ! ENDOF
  5 OF 256 rtc RTC>TP-HZ + ! ENDOF
  6 OF 2048 rtc RTC>TP-HZ + ! ENDOF
  7 OF TRUE rtc RTC>TEST + ! ENDOF
 ENDCASE ;
: RTC-STB! { state rtc -- }
 state 0<> 1 AND TO state
 rtc RTC>STB + @ 0= state AND IF rtc RTC-APPLY THEN
 state rtc RTC>STB + ! ;
: RTC-SHIFT-ONE { rtc | data -- }
 rtc RTC>SHIFT + TO data
 4 0 DO data I + DUP C@ 1 RSHIFT OVER 1+ C@ 1 AND 7 LSHIFT OR SWAP C! LOOP
 data 4 + DUP C@ 1 RSHIFT rtc RTC>DIN + @ 7 LSHIFT OR SWAP C!
 rtc RTC-LSB ;
: RTC-CLK! { state rtc -- }
 state 0<> 1 AND TO state
 rtc RTC>CLK + @ 0= state AND IF
  rtc RTC-COMMAND@ 1 = IF rtc RTC-SHIFT-ONE THEN
 THEN state rtc RTC>CLK + ! ;
PREVIOUS DEFINITIONS
BASE !
