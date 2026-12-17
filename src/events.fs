\ Bounded, ordered event records. New Forth code, MIT; see LICENSE.
[UNDEFINED] PC88-TIME [IF] INCLUDE ./time.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-EVENTS
ALSO PC88-TIME ALSO PC88-EVENTS DEFINITIONS

128 CONSTANT E-CAPACITY
0 CONSTANT E-TIME
1 CELLS CONSTANT E-CLASS
2 CELLS CONSTANT E-DEVICE
3 CELLS CONSTANT E-SERIAL
4 CELLS CONSTANT E-XT
5 CELLS CONSTANT E-PAYLOAD
6 CELLS CONSTANT /EVENT
0 CONSTANT E-DEVICE-DUE
1 CONSTANT E-CPU-NOTIFY
2 CONSTANT E-SAMPLE
-8850 CONSTANT E-ARGUMENT-ERROR
-8851 CONSTANT E-FULL-ERROR
-8852 CONSTANT E-EMPTY-ERROR
-8853 CONSTANT E-SERIAL-ERROR
CREATE E-QUEUE E-CAPACITY /EVENT * ALLOT
CREATE E-POPPED /EVENT ALLOT
VARIABLE E-COUNT
VARIABLE E-LAST-SERIAL 0 E-LAST-SERIAL !
\ 0 or ( -- ) called after every successful E-ADD; the scheduler uses it to end a CPU batch.
VARIABLE E-ADD-HOOK 0 E-ADD-HOOK !
: E-RESET ( -- )
 0 E-COUNT ! E-QUEUE E-CAPACITY /EVENT * ERASE E-POPPED /EVENT ERASE ;
: E-ENTRY ( index -- record ) /EVENT * E-QUEUE + ;
: E-BEFORE? { time class device serial record -- flag }
 time record E-TIME + @ <> IF time record E-TIME + @ < EXIT THEN
 class record E-CLASS + @ <> IF class record E-CLASS + @ < EXIT THEN
 device record E-DEVICE + @ <> IF device record E-DEVICE + @ < EXIT THEN
 serial record E-SERIAL + @ < ;
: E-INSERT-INDEX { time class device serial -- index }
 E-COUNT @ 0 ?DO
  time class device serial I E-ENTRY E-BEFORE? IF I UNLOOP EXIT THEN
 LOOP E-COUNT @ ;
: E-ADD { time class device xt payload | serial index record -- id }
 time 0< class 0 3 WITHIN 0= OR device 0< OR xt 0= OR IF E-ARGUMENT-ERROR THROW THEN
 E-COUNT @ E-CAPACITY >= IF E-FULL-ERROR THROW THEN
 E-LAST-SERIAL @ TIME-MAX = IF E-SERIAL-ERROR THROW THEN
 E-LAST-SERIAL @ 1+ TO serial
 time class device serial E-INSERT-INDEX TO index
 index E-ENTRY TO record
 record record /EVENT + E-COUNT @ index - /EVENT * MOVE
 time record E-TIME + ! class record E-CLASS + ! device record E-DEVICE + !
 serial record E-SERIAL + ! xt record E-XT + ! payload record E-PAYLOAD + !
 serial E-LAST-SERIAL ! 1 E-COUNT +!
 E-ADD-HOOK @ ?DUP IF EXECUTE THEN serial ;
: E-REMOVE ( index -- )
 { index -- }
 index 1+ E-ENTRY index E-ENTRY E-COUNT @ index - 1- /EVENT * MOVE
 -1 E-COUNT +! E-COUNT @ E-ENTRY /EVENT ERASE ;
: E-CANCEL { id -- flag }
 E-COUNT @ 0 ?DO
  I E-ENTRY E-SERIAL + @ id = IF I E-REMOVE TRUE UNLOOP EXIT THEN
 LOOP FALSE ;
: E-NEXT ( -- ns flag )
 E-COUNT @ IF E-QUEUE E-TIME + @ TRUE ELSE 0 FALSE THEN ;
: E-POP ( -- record )
 E-COUNT @ 0= IF E-EMPTY-ERROR THROW THEN
 E-QUEUE E-POPPED /EVENT MOVE 0 E-REMOVE E-POPPED ;
E-RESET

PREVIOUS PREVIOUS DEFINITIONS
BASE !
