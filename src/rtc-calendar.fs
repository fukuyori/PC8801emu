\ Normal Gregorian calendar model, new Forth code under MIT; see LICENSE.
\ This is not a claim about a uPD1990A's invalid-BCD or TEST-mode behavior.
[UNDEFINED] PC88-RTC [IF] INCLUDE ./rtc.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-RTC-CALENDAR
ALSO PC88-RTC ALSO PC88-RTC-CALENDAR DEFINITIONS
-8931 CONSTANT RTC-CALENDAR-ARGUMENT
-8932 CONSTANT RTC-CALENDAR-INVALID
-8933 CONSTANT RTC-CALENDAR-RANGE
3652059 CONSTANT RTC-CALENDAR-DAYS
-62135596800 CONSTANT RTC-UNIX-MIN
253402300799 CONSTANT RTC-UNIX-MAX
CREATE RTC-MONTH-LENGTHS 31 C, 28 C, 31 C, 30 C, 31 C, 30 C,
31 C, 31 C, 30 C, 31 C, 30 C, 31 C,
: RTC-LEAP? ( year -- flag )
 DUP 4 MOD 0= OVER 100 MOD 0<> ROT 400 MOD 0= OR AND ;
: RTC-YEAR-START ( year -- days )
 1- DUP 365 * OVER 4 / + OVER 100 / - SWAP 400 / + ;
: RTC-YEAR-CHECK ( year -- year )
 DUP 1 10000 WITHIN 0= IF RTC-CALENDAR-INVALID THROW THEN ;
: RTC-MONTH-DAYS { year month -- days }
 year RTC-YEAR-CHECK DROP
 month 1 13 WITHIN 0= IF RTC-CALENDAR-INVALID THROW THEN
 RTC-MONTH-LENGTHS month 1- + C@
 month 2 = IF year RTC-LEAP? IF 1+ THEN THEN ;
: RTC-DATE>DAYS { year month day | days -- days }
 day 1 year month RTC-MONTH-DAYS 1+ WITHIN 0=
 IF RTC-CALENDAR-INVALID THROW THEN
 year RTC-YEAR-START TO days
 month 1 ?DO year I RTC-MONTH-DAYS days + TO days LOOP days day 1- + ;
: RTC-DAYS>DATE { days | low high middle year month remaining count -- year month day }
 days 0 RTC-CALENDAR-DAYS WITHIN 0= IF RTC-CALENDAR-RANGE THROW THEN
 1 TO low 10000 TO high
 BEGIN high low - 1 > WHILE
  low high + 2 / TO middle
  middle RTC-YEAR-START days <= IF middle TO low ELSE middle TO high THEN
 REPEAT low TO year days year RTC-YEAR-START - TO remaining 1 TO month
 BEGIN year month RTC-MONTH-DAYS TO count remaining count >= WHILE
  remaining count - TO remaining month 1+ TO month
 REPEAT year month remaining 1+ ;
: RTC-BCD>NUMBER { byte maximum -- number }
 byte 15 AND 9 > byte 4 RSHIFT 9 > OR IF RTC-CALENDAR-INVALID THROW THEN
 byte 4 RSHIFT 10 * byte 15 AND +
 DUP maximum > IF RTC-CALENDAR-INVALID THROW THEN ;
: RTC-NUMBER>BCD ( number -- byte ) 10 /MOD 4 LSHIFT OR ;
: RTC-CALENDAR@ { rtc | second minute hour day month year weekday raw -- second minute hour day month year weekday }
 rtc RTC-YEAR@ RTC-YEAR-CHECK TO year rtc RTC-TIME DROP TO raw
 raw C@ 59 RTC-BCD>NUMBER TO second
 raw 1+ C@ 59 RTC-BCD>NUMBER TO minute
 raw 2 + C@ 23 RTC-BCD>NUMBER TO hour
 raw 3 + C@ 31 RTC-BCD>NUMBER TO day
 raw 4 + C@ DUP 4 RSHIFT TO month 15 AND TO weekday
 weekday 0 7 WITHIN 0= IF RTC-CALENDAR-INVALID THROW THEN
 year month day RTC-DATE>DAYS DROP
 second minute hour day month year weekday ;
\ All arguments here are already validated; no failure after the first write.
: RTC-CALENDAR-STORE { second minute hour day month year weekday rtc -- }
 second RTC-NUMBER>BCD rtc RTC>TIME + C!
 minute RTC-NUMBER>BCD rtc RTC>TIME + 1+ C!
 hour RTC-NUMBER>BCD rtc RTC>TIME + 2 + C!
 day RTC-NUMBER>BCD rtc RTC>TIME + 3 + C!
 month 4 LSHIFT weekday OR rtc RTC>TIME + 4 + C!
 year rtc RTC>YEAR + ! ;
: RTC-STORE-SECONDS { elapsed weekday rtc | day-number time second minute hour day month year -- }
 elapsed 86400 /MOD TO day-number TO time
 day-number RTC-DAYS>DATE TO day TO month TO year
 time 60 /MOD TO time TO second time 60 /MOD TO hour TO minute
 second minute hour day month year weekday rtc RTC-CALENDAR-STORE ;
: RTC-UNIX-SEED { seconds offset rtc | wall days weekday -- }
 offset -86400 86401 WITHIN 0= IF RTC-CALENDAR-ARGUMENT THROW THEN
 seconds RTC-UNIX-MIN offset - < seconds RTC-UNIX-MAX offset - > OR
 IF RTC-CALENDAR-RANGE THROW THEN
 seconds offset + RTC-UNIX-MIN - TO wall
 wall 86400 / TO days days 1+ 7 MOD TO weekday
 wall weekday rtc RTC-STORE-SECONDS ;
: RTC-ADVANCE { seconds rtc | second minute hour day month year weekday old-days elapsed new-days -- }
 seconds 0< IF RTC-CALENDAR-ARGUMENT THROW THEN
 rtc RTC-HELD? rtc RTC-TEST? OR IF EXIT THEN
 rtc RTC-CALENDAR@ TO weekday TO year TO month TO day TO hour TO minute TO second
 year month day RTC-DATE>DAYS TO old-days
 old-days 86400 * hour 3600 * + minute 60 * + second + TO elapsed
 seconds RTC-CALENDAR-DAYS 86400 * 1- elapsed - > IF RTC-CALENDAR-RANGE THROW THEN
 elapsed seconds + TO elapsed elapsed 86400 / TO new-days
 elapsed weekday new-days old-days - + 7 MOD rtc RTC-STORE-SECONDS ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
