\ Virtual RTC normal clock. Timing policy from fixed MAME upd1990a.cpp.
\ BSD-3-Clause, copyright holders: Curt Coder, hap; conditions in
\ LICENSES/BSD-3-Clause-RTC.txt. Gregorian helpers are this project's model.
\ TEST raw40/carry, normal timer resume and TEST READ pulse composition.
[UNDEFINED] PC88-RTC-CALENDAR [IF] INCLUDE ./rtc-calendar.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-RTC-CLOCK
ALSO PC88-RTC ALSO PC88-RTC-CALENDAR ALSO PC88-RTC-CLOCK DEFINITIONS
-8934 CONSTANT RTC-CLOCK-TIME-ERROR
-8935 CONSTANT RTC-CLOCK-STATE-ERROR
0 CONSTANT RTC-CLOCK>CORE
1 CELLS CONSTANT RTC-CLOCK>NOW
2 CELLS CONSTANT RTC-CLOCK>NEXT
3 CELLS CONSTANT RTC-CLOCK>NORMAL
RTC-CLOCK>NORMAL /RTC + CONSTANT RTC-CLOCK>DATA-PERIOD
RTC-CLOCK>DATA-PERIOD CELL+ CONSTANT RTC-CLOCK>DATA-ORIGIN
RTC-CLOCK>DATA-ORIGIN CELL+ CONSTANT RTC-CLOCK>DATA-BASE
RTC-CLOCK>DATA-BASE CELL+ CONSTANT RTC-CLOCK>TP-PERIOD
RTC-CLOCK>TP-PERIOD CELL+ CONSTANT RTC-CLOCK>TP-ORIGIN
RTC-CLOCK>TP-ORIGIN CELL+ CONSTANT RTC-CLOCK>TP-BASE
RTC-CLOCK>TP-BASE CELL+ CONSTANT RTC-CLOCK>TP-VALUE
RTC-CLOCK>TP-VALUE CELL+ CONSTANT RTC-CLOCK>TEST-ORIGIN
RTC-CLOCK>TEST-ORIGIN CELL+ CONSTANT RTC-CLOCK>TEST-DONE
RTC-CLOCK>TEST-DONE CELL+ CONSTANT RTC-CLOCK>TEST-LAST
RTC-CLOCK>TEST-LAST CELL+ CONSTANT RTC-CLOCK>TEST-VALUE
RTC-CLOCK>TEST-VALUE CELL+ CONSTANT RTC-CLOCK>TEST-VALID
RTC-CLOCK>TEST-VALID CELL+ CONSTANT /RTC-CLOCK
: RTC-NS>TICKS ( ns -- ticks )
 DUP 0< IF RTC-CLOCK-TIME-ERROR THROW THEN
 1000000000 /MOD 32768 * SWAP 32768 * 1000000000 / + ;
: RTC-CLOCK-CORE ( clock -- rtc )
 RTC-CLOCK>CORE + @ DUP 0= IF RTC-CLOCK-STATE-ERROR THROW THEN ;
: RTC-CLOCK-NORMAL ( clock -- rtc ) RTC-CLOCK>NORMAL + ;
: RTC-CLOCK-NOW@ ( clock -- ns ) RTC-CLOCK>NOW + @ ;
: RTC-CLOCK-DATA@ ( clock -- bit ) RTC-CLOCK-CORE RTC-DATA@ ;
: RTC-CLOCK-TP@ ( clock -- bit ) DUP RTC-CLOCK-CORE DROP RTC-CLOCK>TP-VALUE + @ ;
: RTC-CLOCK-WAVE-BIT { now origin period initial -- bit }
 now origin - RTC-NS>TICKS period / 1+ 1 AND initial XOR ;
: RTC-CLOCK-WAVES { now clock | period -- }
 clock RTC-CLOCK>DATA-PERIOD + @ TO period
 period IF
  now clock RTC-CLOCK>DATA-ORIGIN + @ period clock RTC-CLOCK>DATA-BASE + @ RTC-CLOCK-WAVE-BIT
  clock RTC-CLOCK-CORE RTC>DOUT + !
 THEN
 clock RTC-CLOCK>TP-PERIOD + @ TO period
 period IF
  now clock RTC-CLOCK>TP-ORIGIN + @ period clock RTC-CLOCK>TP-BASE + @ RTC-CLOCK-WAVE-BIT
  clock RTC-CLOCK>TP-VALUE + !
 THEN ;
: RTC-CLOCK-DATA-START { period now clock -- }
 clock RTC-CLOCK-DATA@ clock RTC-CLOCK>DATA-BASE + !
 now clock RTC-CLOCK>DATA-ORIGIN + ! period clock RTC-CLOCK>DATA-PERIOD + ! ;
: RTC-CLOCK-TP-START { period now clock -- }
 clock RTC-CLOCK-TP@ clock RTC-CLOCK>TP-BASE + !
 now clock RTC-CLOCK>TP-ORIGIN + ! period clock RTC-CLOCK>TP-PERIOD + ! ;
: RTC-CLOCK-DATA-REBASE { now clock | period parity -- }
 clock RTC-CLOCK>DATA-PERIOD + @ TO period
 period IF
  now clock RTC-CLOCK>DATA-ORIGIN + @ - RTC-NS>TICKS period / 1+ 1 AND TO parity
  clock RTC-CLOCK-DATA@ parity XOR clock RTC-CLOCK>DATA-BASE + !
 THEN ;
: RTC-CLOCK-COPY-TIME { source target -- }
 source RTC>TIME + target RTC>TIME + RTC-SERIAL-BYTES MOVE
 source RTC-YEAR@ target RTC>YEAR + ! ;
: RTC-CLOCK-RAW40@ { rtc | raw -- value }
 0 TO raw 5 0 DO rtc RTC>TIME + I + C@ I 8 * LSHIFT raw OR TO raw LOOP raw ;
: RTC-CLOCK-RAW40! { value rtc -- }
 5 0 DO value I 8 * RSHIFT 255 AND rtc RTC>TIME + I + C! LOOP ;
: RTC-CLOCK-TEST-ADVANCE { now clock | core count delta before -- }
 clock RTC-CLOCK-CORE TO core
 core RTC-TEST? IF
  now clock RTC-CLOCK>TEST-ORIGIN + @ - RTC-NS>TICKS 32 / 1+ TO count
  count clock RTC-CLOCK>TEST-DONE + @ - TO delta
  core RTC-HELD? 0= delta 0> AND IF
   core RTC-CLOCK-RAW40@ TO before
   before delta + 1- 32 RSHIFT 255 AND 0= 1 AND
   DUP clock RTC-CLOCK>TEST-VALUE + ! core RTC>DOUT + !
   count 1- clock RTC-CLOCK>TEST-LAST + ! TRUE clock RTC-CLOCK>TEST-VALID + !
   before delta + core RTC-CLOCK-RAW40!
  THEN count clock RTC-CLOCK>TEST-DONE + !
 THEN ;
\ A TEST period is exactly 976562.5ns. Store its last time as integer ns plus
\ one half-ns bit, avoiding overflow from an absolute ns*2 or ns*32768.
: RTC-CLOCK-TEST-LAST-TIME { clock | index -- ns half }
 clock RTC-CLOCK>TEST-LAST + @ TO index
 index 2 / 1953125 * index 1 AND 976562 * + clock RTC-CLOCK>TEST-ORIGIN + @ +
 index 1 AND ;
: RTC-CLOCK-PULSES-THROUGH { ns half origin | delta remainder pairs -- count }
 ns origin - TO delta delta 0< IF 0 EXIT THEN
 delta 1953125 /MOD TO pairs TO remainder
 pairs 2 * 1+
 remainder 976562 > remainder 976562 = half AND OR IF 1+ THEN ;
: RTC-CLOCK-TEST-DATA { now clock | core ns half before total -- }
 clock RTC-CLOCK-CORE TO core
 core RTC-TEST? clock RTC-CLOCK>TEST-VALID + @ AND
 clock RTC-CLOCK>DATA-PERIOD + @ 32 = AND IF
  clock RTC-CLOCK-TEST-LAST-TIME TO half TO ns
  ns half clock RTC-CLOCK>DATA-ORIGIN + @ RTC-CLOCK-PULSES-THROUGH TO before
  \ Coincident events execute TEST assignment first, then the pulse toggle.
  ns clock RTC-CLOCK>DATA-ORIGIN + @ >=
  clock RTC-CLOCK>TEST-ORIGIN + @ clock RTC-CLOCK>DATA-ORIGIN + @ - 1953125 MOD 0= AND
  IF before 1- TO before THEN
  now 0 clock RTC-CLOCK>DATA-ORIGIN + @ RTC-CLOCK-PULSES-THROUGH TO total
  clock RTC-CLOCK>TEST-VALUE + @ total before - 1 AND XOR core RTC>DOUT + !
 THEN ;
\ Call only after an explicit valid raw seed; no host wall clock is consulted.
: RTC-CLOCK-INIT { now rtc clock | ticks -- }
 rtc 0= IF RTC-CLOCK-STATE-ERROR THROW THEN
 now RTC-NS>TICKS TO ticks
 rtc RTC-CALENDAR@ 2DROP 2DROP 2DROP DROP
 clock /RTC-CLOCK ERASE rtc clock RTC-CLOCK>CORE + !
 now clock RTC-CLOCK>NOW + ! ticks 32768 + clock RTC-CLOCK>NEXT + !
 now clock RTC-CLOCK>TEST-ORIGIN + !
 rtc clock RTC-CLOCK-NORMAL RTC-CLOCK-COPY-TIME ;
: RTC-CLOCK-ADVANCE { now clock | core ticks next count normal -- }
 clock RTC-CLOCK-CORE TO core
 now RTC-NS>TICKS TO ticks
 now clock RTC-CLOCK-NOW@ < IF RTC-CLOCK-TIME-ERROR THROW THEN
 core RTC-HELD? core RTC-TEST? OR 0= IF
  clock RTC-CLOCK>NEXT + @ TO next
  ticks next >= IF
   ticks next - 32768 / 1+ TO count
   clock RTC-CLOCK-NORMAL TO normal
   \ RTC-ADVANCE validates every field and range before its first write.
   \ An error leaves normal, borrowed core and timing fields unchanged.
   count normal RTC-ADVANCE
   normal core RTC-CLOCK-COPY-TIME
   next count 32768 * + clock RTC-CLOCK>NEXT + !
  THEN
 THEN now clock RTC-CLOCK-WAVES now clock RTC-CLOCK-TEST-ADVANCE
 now clock RTC-CLOCK-TEST-DATA now clock RTC-CLOCK>NOW + ! ;
: RTC-CLOCK-DATA-AT ( now clock -- bit ) DUP >R RTC-CLOCK-ADVANCE R> RTC-CLOCK-DATA@ ;
: RTC-CLOCK-TP-AT ( now clock -- bit ) DUP >R RTC-CLOCK-ADVANCE R> RTC-CLOCK-TP@ ;
: RTC-CLOCK-CONTROL! { value now clock -- }
 now clock RTC-CLOCK-ADVANCE value clock RTC-CLOCK-CORE RTC-CONTROL! ;
: RTC-CLOCK-CLK! { state now clock -- }
 now clock RTC-CLOCK-ADVANCE state clock RTC-CLOCK-CORE RTC-CLK! ;
: RTC-CLOCK-RELEASE { now clock -- }
 now RTC-NS>TICKS 1024 / 1+ 1024 * 31744 + clock RTC-CLOCK>NEXT + ! ;
: RTC-CLOCK-COMMAND-WAVES { now was-test clock | core -- }
 clock RTC-CLOCK-CORE TO core
 core RTC-COMMAND@ CASE
  0 OF 16384 now clock RTC-CLOCK-DATA-START
       was-test clock RTC-CLOCK>TP-PERIOD + @ 0= OR IF 256 now clock RTC-CLOCK-TP-START THEN ENDOF
  1 OF 0 clock RTC-CLOCK>DATA-PERIOD + !
       core RTC-TEST? IF 512 now clock RTC-CLOCK-TP-START THEN ENDOF
  2 OF 0 clock RTC-CLOCK>DATA-PERIOD + !
       core RTC-TEST? IF 0 clock RTC-CLOCK>TP-PERIOD + ! 0 clock RTC-CLOCK>TP-VALUE + ! THEN ENDOF
  3 OF core RTC-TEST? IF 32 ELSE 32768 THEN now clock RTC-CLOCK-DATA-START
       core RTC-TEST? IF 512 now clock RTC-CLOCK-TP-START THEN ENDOF
  4 OF 256 now clock RTC-CLOCK-TP-START ENDOF
  5 OF 64 now clock RTC-CLOCK-TP-START ENDOF
  6 OF 8 now clock RTC-CLOCK-TP-START ENDOF
  7 OF 0 clock RTC-CLOCK>DATA-PERIOD + ! ENDOF
 ENDCASE
 \ MAME adjust(zero) is processed once before returning from the command.
 now clock RTC-CLOCK-WAVES ;
: RTC-CLOCK-CHECK-NORMAL { count clock | second minute hour day month year weekday elapsed -- }
 clock RTC-CLOCK-NORMAL RTC-CALENDAR@
 TO weekday TO year TO month TO day TO hour TO minute TO second
 year month day RTC-DATE>DAYS 86400 * hour 3600 * + minute 60 * + second + TO elapsed
 count RTC-CALENDAR-DAYS 86400 * 1- elapsed - > IF RTC-CALENDAR-RANGE THROW THEN ;
: RTC-CLOCK-EXIT-CHECK { state now clock | core command ticks next -- }
 clock RTC-CLOCK-CORE TO core now RTC-NS>TICKS TO ticks
 now clock RTC-CLOCK-NOW@ < IF RTC-CLOCK-TIME-ERROR THROW THEN
 core RTC>STB + @ state 0= OR IF EXIT THEN
 core RTC-TEST? 0= core RTC-HELD? OR IF EXIT THEN
 core RTC>UNLATCHED + @ TO command
 command 0= command 4 7 WITHIN OR IF
  clock RTC-CLOCK>NEXT + @ TO next
  ticks next >= IF ticks next - 32768 / 1+ clock RTC-CLOCK-CHECK-NORMAL THEN
 THEN ;
: RTC-CLOCK-STB! { state now clock | core rising held test -- }
 state now clock RTC-CLOCK-EXIT-CHECK
 now clock RTC-CLOCK-ADVANCE clock RTC-CLOCK-CORE TO core
 core RTC>STB + @ 0= state 0<> AND TO rising
 core RTC-HELD? TO held core RTC-TEST? TO test
 state core RTC-STB!
 rising IF
  FALSE clock RTC-CLOCK>TEST-VALID + !
  core RTC-COMMAND@ 2 = IF core clock RTC-CLOCK-NORMAL RTC-CLOCK-COPY-TIME THEN
  held core RTC-HELD? 0= AND core RTC-TEST? 0= AND IF now clock RTC-CLOCK-RELEASE THEN
  \ A TP command can leave the TEST READ data timer enabled. Keep its origin,
  \ but rebase the bit after TEST assignments so future toggles retain it.
  test core RTC-TEST? 0= AND IF now clock RTC-CLOCK-DATA-REBASE THEN
  now test clock RTC-CLOCK-COMMAND-WAVES
  core RTC-COMMAND@ 7 = IF
   now clock RTC-CLOCK>TEST-ORIGIN + ! 0 clock RTC-CLOCK>TEST-DONE + !
   now clock RTC-CLOCK-TEST-ADVANCE
  THEN
  \ Enabling the normal timer preserves its original expiration. If overdue,
  \ process all due seconds now. A real TIME_SET release above resets it first.
  test core RTC-TEST? 0= AND IF now clock RTC-CLOCK-ADVANCE THEN
 THEN ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
