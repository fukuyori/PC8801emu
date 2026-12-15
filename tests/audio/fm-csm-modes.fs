INCLUDE ./../../src/audio/fm-channel.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE MM-A /FM ALLOT CREATE MM-PHASES 4 CELLS ALLOT CREATE MM-SAVED /FM ALLOT
: MM-W ( value reg -- ) MM-A FM-WRITE ;
: MM-PAIR { packed low -- } packed 8 RSHIFT low 4 OR MM-W packed 255 AND low MM-W ;
: MM-TICK ( -- ) MM-A FM-CHANNEL-CLOCK MM-A FM-CHANNEL-CAPTURE-ALL ;
: MM-SETUP { mode -- }
 MM-A FM-RESET 8809 169 MM-PAIR 9001 170 MM-PAIR 9213 168 MM-PAIR 8571 162 MM-PAIR
 4 0 DO 1 48 2 I FM-OP-OFFSET + MM-W 31 80 2 I FM-OP-OFFSET + MM-W LOOP
 mode 39 MM-W MM-TICK
 4 0 DO 2 I MM-A FM-PHASE@ I CELLS MM-PHASES + ! LOOP ;
: MM-MODE-PAIR { before after | flags -- }
 before MM-SETUP
 17 164 MM-W 63 167 MM-W 66 162 MM-W
 2 MM-A FM-CH-FREQ@ 4418 S" ignored A7 high preserves shared normal latch" CHECK
 35 173 MM-W 34 170 MM-W 35 169 MM-W
 170 MM-A FM-PAIR@ 8994 S" special high shared into O2 low" CHECK
 169 MM-A FM-PAIR@ 8995 S" special high remains for O1 low" CHECK
 18 164 MM-W 36 170 MM-W 67 160 MM-W
 0 MM-A FM-CH-FREQ@ 4675 S" normal latch shared across channels" CHECK
 170 MM-A FM-PAIR@ 8996 S" normal high does not change special latch" CHECK
 2 MM-A FM-CH-FREQ@ 4418 S" other channel low does not alter committed CH3 pair" CHECK
 before 6 RSHIFT 4 * after 6 RSHIFT 16 * OR TO flags
 after flags OR 39 MM-W
 4 0 DO
 2 I MM-A FM-PHASE@ I CELLS MM-PHASES + @ S" latch and mode writes do not reset phase" CHECK
 2 I MM-A FM-OP-FREQ@ after IF I CASE 0 OF 8995 ENDOF 1 OF 8996 ENDOF 2 OF 9213 ENDOF 3 OF 4418 ENDOF ENDCASE ELSE 4418 THEN
 S" every mode transition selects committed slot frequency" CHECK
 LOOP
 0 MM-A FM-CSM-TIMER-EXPIRED
 4 0 DO 2 I MM-A FM-CSM-LIVE@ after 128 = 1 AND S" status reset and IRQ bits do not alter CSM selection" CHECK LOOP
 MM-TICK
 4 0 DO 2 I MM-A FM-EG-KEY@ after 128 = 1 AND S" mode CSM union applied after latch changes" CHECK LOOP
 MM-A MM-SAVED /FM MOVE 1 MM-A FM-CSM-TIMER-EXPIRED
 MM-A /FM MM-SAVED /FM COMPARE 0 S" TimerB preserves complete state for every mode edge" CHECK ;
: TEST-ALL-MODES ( -- ) 4 0 DO 4 0 DO J 64 * I 64 * MM-MODE-PAIR LOOP LOOP ;
TEST-ALL-MODES TEST-END BYE
