INCLUDE ./../../src/events.fs
INCLUDE ./../support/assert.fs
ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-TEST DEFINITIONS DECIMAL

VARIABLE CALLBACK-COUNT
: HANDLER ( payload -- ) DROP 1 CALLBACK-COUNT +! ;
: OTHER-HANDLER ( payload -- ) DROP 100 CALLBACK-COUNT +! ;
: ADD ( time class device payload -- id ) ['] HANDLER SWAP E-ADD ;
: POP-VALUE ( -- value ) E-POP E-PAYLOAD + @ ;
VARIABLE ID-A VARIABLE ID-B VARIABLE ID-C
CREATE QUEUE-SNAPSHOT E-CAPACITY /EVENT * ALLOT
VARIABLE COUNT-SNAPSHOT VARIABLE SERIAL-SNAPSHOT
: SNAPSHOT ( -- )
 E-QUEUE QUEUE-SNAPSHOT E-CAPACITY /EVENT * MOVE
 E-COUNT @ COUNT-SNAPSHOT ! E-LAST-SERIAL @ SERIAL-SNAPSHOT ! ;
: UNCHANGED ( -- )
 E-QUEUE E-CAPACITY /EVENT * QUEUE-SNAPSHOT E-CAPACITY /EVENT * COMPARE 0 S" rejected operation preserves complete queue" CHECK
 E-COUNT @ COUNT-SNAPSHOT @ S" rejected operation preserves count" CHECK
 E-LAST-SERIAL @ SERIAL-SNAPSHOT @ S" rejected operation preserves serial" CHECK ;
: TEST-EMPTY-ZERO ( -- )
 E-RESET E-COUNT @ 0 S" reset empty count" CHECK
 E-NEXT FALSE S" empty next flag" CHECK 0 S" empty next placeholder" CHECK
 0 E-DEVICE-DUE 0 41 ADD ID-A !
 E-NEXT TRUE S" zero-time event is present" CHECK 0 S" zero-time event timestamp" CHECK
 E-COUNT @ 1 S" one queued event" CHECK
 E-POP { record -- }
 record E-TIME + @ 0 S" record timestamp" CHECK
 record E-CLASS + @ E-DEVICE-DUE S" record class" CHECK
 record E-DEVICE + @ 0 S" record device" CHECK
 record E-SERIAL + @ ID-A @ S" record ID" CHECK
 record E-XT + @ ['] HANDLER S" record handler retained" CHECK
 record E-PAYLOAD + @ 41 S" record payload retained" CHECK
 E-COUNT @ 0 S" pop removes event" CHECK
 CALLBACK-COUNT @ 0 S" pop does not execute callback" CHECK ;
: EMPTY-POP ( -- ) E-POP DROP ;

: TEST-ORDER ( -- )
 E-RESET
 20 0 0 7 ADD DROP
 10 E-SAMPLE 0 6 ADD DROP
 10 E-CPU-NOTIFY 0 5 ADD DROP
 10 E-DEVICE-DUE 2 4 ADD DROP
 10 E-DEVICE-DUE 1 2 ADD DROP
 10 E-DEVICE-DUE 1 3 ADD DROP
 0 E-SAMPLE TIME-MAX 1 ADD DROP
 8 1 DO POP-VALUE I S" timestamp class device serial order" CHECK LOOP
 E-COUNT @ 0 S" all sorted events popped" CHECK
 CALLBACK-COUNT @ 0 S" ordering never invokes callback" CHECK ;
: TEST-CANCEL ( -- )
 E-RESET 10 0 0 1 ADD ID-A ! 20 0 0 2 ADD ID-B ! 30 0 0 3 ADD ID-C !
 ID-B @ E-CANCEL TRUE S" cancel middle ID" CHECK
 ID-B @ E-CANCEL FALSE S" canceled ID cannot cancel twice" CHECK
 0 E-CANCEL FALSE S" zero ID absent" CHECK
 -1 E-CANCEL FALSE S" unknown ID absent" CHECK
 E-COUNT @ 2 S" cancellation decrements count once" CHECK
 POP-VALUE 1 S" cancellation preserves earlier event" CHECK
 POP-VALUE 3 S" cancellation preserves later event" CHECK
 E-RESET 3 0 0 3 ADD ID-C ! 1 0 0 1 ADD ID-A ! 2 0 0 2 ADD ID-B !
 ID-A @ E-CANCEL TRUE S" cancel first sorted event" CHECK
 ID-C @ E-CANCEL TRUE S" cancel last sorted event" CHECK
 POP-VALUE 2 S" surviving event retained" CHECK ;
: TEST-RESET-IDS ( -- )
 E-RESET 5 0 0 1 ADD ID-A ! E-RESET 5 0 0 2 ADD ID-B !
 ID-B @ ID-A @ > TRUE S" reset does not rewind IDs" CHECK
 ID-A @ E-CANCEL FALSE S" stale ID cannot cancel replacement event" CHECK
 POP-VALUE 2 S" replacement event survives stale cancel" CHECK ;
: TEST-BORROWED ( -- )
 E-RESET 2 0 0 2 ADD ID-A ! 1 0 0 1 ADD DROP
 E-POP { record -- }
 0 0 0 0 ADD DROP ID-A @ E-CANCEL TRUE S" cancel while popped record borrowed" CHECK
 record E-PAYLOAD + @ 1 S" add and cancel preserve borrowed scratch" CHECK
 E-POP DUP record S" pop reuses fixed scratch" CHECK
 E-PAYLOAD + @ 0 S" next pop replaces scratch contents" CHECK ;
: TEST-CAPACITY ( -- )
 E-RESET E-CAPACITY 0 DO E-CAPACITY I - 0 0 I ADD DROP LOOP
 E-COUNT @ E-CAPACITY S" full capacity accepted" CHECK
 E-NEXT TRUE S" full queue has next" CHECK 1 S" full queue sorted oldest timestamp" CHECK
 E-CAPACITY 0 DO POP-VALUE E-CAPACITY I - 1- S" reverse insertion shifts preserve every record" CHECK LOOP
 E-COUNT @ 0 S" full queue drained" CHECK
 E-CAPACITY 0 DO I 0 0 I ADD ID-A ! LOOP
 ID-A @ E-CANCEL TRUE S" cancel frees full queue slot" CHECK
 0 0 0 999 ADD DROP E-COUNT @ E-CAPACITY S" freed slot accepts replacement" CHECK
 POP-VALUE 0 S" replacement preserves stable existing same-time event" CHECK
 POP-VALUE 999 S" replacement inserted in sorted position" CHECK ;

: BAD-TIME ( -- ) -1 0 0 1 ADD DROP ;
: BAD-CLASS ( -- ) 0 -1 0 1 ADD DROP ;
: UNKNOWN-CLASS ( -- ) 0 3 0 1 ADD DROP ;
: BAD-DEVICE ( -- ) 0 0 -1 1 ADD DROP ;
: BAD-XT ( -- ) 0 0 0 0 1 E-ADD DROP ;
: EXTRA-EVENT ( -- ) 0 0 0 1 ADD DROP ;
: TEST-FAILURES ( -- )
 E-RESET 12 0 0 99 ADD DROP SNAPSHOT
 ['] BAD-TIME CATCH E-ARGUMENT-ERROR S" reject negative time" CHECK UNCHANGED
 ['] BAD-CLASS CATCH E-ARGUMENT-ERROR S" reject negative class" CHECK UNCHANGED
 ['] UNKNOWN-CLASS CATCH E-ARGUMENT-ERROR S" reject undefined class" CHECK UNCHANGED
 ['] BAD-DEVICE CATCH E-ARGUMENT-ERROR S" reject negative device" CHECK UNCHANGED
 ['] BAD-XT CATCH E-ARGUMENT-ERROR S" reject null handler" CHECK UNCHANGED
 E-RESET E-CAPACITY 0 DO I 0 0 I ADD DROP LOOP SNAPSHOT
 ['] EXTRA-EVENT CATCH E-FULL-ERROR S" reject full queue" CHECK UNCHANGED
 E-RESET E-LAST-SERIAL @ { saved-serial -- }
 TIME-MAX 1- E-LAST-SERIAL !
 TIME-MAX E-SAMPLE TIME-MAX ['] OTHER-HANDLER -1 E-ADD TIME-MAX S" last representable ID issued" CHECK
 SNAPSHOT ['] EXTRA-EVENT CATCH E-SERIAL-ERROR S" exhausted serial rejected" CHECK UNCHANGED
 E-POP DUP E-TIME + @ TIME-MAX S" maximum time retained" CHECK
 DUP E-CLASS + @ E-SAMPLE S" defined class retained at maximum time" CHECK
 DUP E-DEVICE + @ TIME-MAX S" maximum device retained" CHECK
 E-PAYLOAD + @ -1 S" opaque payload may be negative" CHECK
 E-RESET SNAPSHOT
 ['] EXTRA-EVENT CATCH E-SERIAL-ERROR S" reset cannot revive exhausted serial" CHECK UNCHANGED
 saved-serial E-LAST-SERIAL ! ;

TEST-EMPTY-ZERO
' EMPTY-POP CATCH E-EMPTY-ERROR S" empty pop rejected" CHECK
TEST-ORDER TEST-CANCEL TEST-RESET-IDS TEST-BORROWED TEST-CAPACITY TEST-FAILURES
CALLBACK-COUNT @ 0 S" no queue operation ran callbacks" CHECK
TEST-END BYE
