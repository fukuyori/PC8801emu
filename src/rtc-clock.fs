\ Virtual RTC normal clock. Timing policy from fixed MAME upd1990a.cpp.
\ BSD-3-Clause, copyright holders: Curt Coder, hap; conditions in
\ LICENSES/BSD-3-Clause-RTC.txt. Gregorian helpers are this project's model.
\ DOUT/TP waveforms and TEST raw-counter progression are separate tasks.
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
RTC-CLOCK>NORMAL /RTC + CONSTANT /RTC-CLOCK
: RTC-NS>TICKS ( ns -- ticks )
 DUP 0< IF RTC-CLOCK-TIME-ERROR THROW THEN
 1000000000 /MOD 32768 * SWAP 32768 * 1000000000 / + ;
: RTC-CLOCK-CORE ( clock -- rtc )
 RTC-CLOCK>CORE + @ DUP 0= IF RTC-CLOCK-STATE-ERROR THROW THEN ;
: RTC-CLOCK-NORMAL ( clock -- rtc ) RTC-CLOCK>NORMAL + ;
: RTC-CLOCK-NOW@ ( clock -- ns ) RTC-CLOCK>NOW + @ ;
: RTC-CLOCK-COPY-TIME { source target -- }
 source RTC>TIME + target RTC>TIME + RTC-SERIAL-BYTES MOVE
 source RTC-YEAR@ target RTC>YEAR + ! ;
\ Call only after an explicit valid raw seed; no host wall clock is consulted.
: RTC-CLOCK-INIT { now rtc clock | ticks -- }
 rtc 0= IF RTC-CLOCK-STATE-ERROR THROW THEN
 now RTC-NS>TICKS TO ticks
 rtc RTC-CALENDAR@ 2DROP 2DROP 2DROP DROP
 clock /RTC-CLOCK ERASE rtc clock RTC-CLOCK>CORE + !
 now clock RTC-CLOCK>NOW + ! ticks 32768 + clock RTC-CLOCK>NEXT + !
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
 THEN now clock RTC-CLOCK>NOW + ! ;
: RTC-CLOCK-CONTROL! { value now clock -- }
 now clock RTC-CLOCK-ADVANCE value clock RTC-CLOCK-CORE RTC-CONTROL! ;
: RTC-CLOCK-CLK! { state now clock -- }
 now clock RTC-CLOCK-ADVANCE state clock RTC-CLOCK-CORE RTC-CLK! ;
: RTC-CLOCK-RELEASE { now clock -- }
 now RTC-NS>TICKS 1024 / 1+ 1024 * 31744 + clock RTC-CLOCK>NEXT + ! ;
: RTC-CLOCK-STB! { state now clock | core rising held test -- }
 now clock RTC-CLOCK-ADVANCE clock RTC-CLOCK-CORE TO core
 core RTC>STB + @ 0= state 0<> AND TO rising
 core RTC-HELD? TO held core RTC-TEST? TO test
 state core RTC-STB!
 rising IF
  core RTC-COMMAND@ 2 = IF core clock RTC-CLOCK-NORMAL RTC-CLOCK-COPY-TIME THEN
  held core RTC-HELD? 0= AND IF now clock RTC-CLOCK-RELEASE THEN
  \ Provisional TEST policy: frozen normal calendar, fresh 1s on leaving TEST.
  \ TEST raw-counter and reference timer-resume semantics are added separately.
  test core RTC-TEST? 0= AND IF
   now RTC-NS>TICKS 32768 + clock RTC-CLOCK>NEXT + !
  THEN
 THEN ;
PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
