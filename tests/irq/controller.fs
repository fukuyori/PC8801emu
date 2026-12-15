INCLUDE ./../../src/irq.fs
INCLUDE ./../support/assert.fs
ALSO PC88-IRQ ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE IRQ-A /IRQ ALLOT CREATE IRQ-B /IRQ ALLOT CREATE IRQ-SNAPSHOT /IRQ ALLOT
: TEST-RESET ( -- )
 IRQ-A /IRQ 255 FILL IRQ-A IRQ-RESET
 IRQ-A IRQ>ENABLE + @ 0 S" reset lower-source enable" CHECK
 IRQ-A IRQ>PENDING + @ 0 S" reset pending" CHECK
 IRQ-A IRQ>REQUESTS + @ 0 S" reset active requests" CHECK
 IRQ-A IRQ>BLOCKED + @ 0 S" reset latch block" CHECK
 IRQ-A IRQ-LINE? 0 S" reset line" CHECK
 IRQ-A IRQ>LEVEL + @ 8 S" normalized reset bypass" CHECK
 IRQ-A IRQ>LATCH + @ -1 S" no selected source at reset" CHECK ;
: TEST-MASKS ( -- )
 8 0 DO
  IRQ-A IRQ-RESET I IRQ-A IRQ-MASK!
  3 0 DO
   I IRQ-A IRQ-EVENT
  LOOP
  I 4 AND 2 RSHIFT I 2 AND OR I 1 AND 2 LSHIFT OR { expected -- }
  IRQ-A IRQ>ENABLE + @ expected S" E6 bits reversed" CHECK
  IRQ-A IRQ>REQUESTS + @ expected S" enabled events assert requests" CHECK
  IRQ-A IRQ>PENDING + @ expected 7 XOR S" masked events coalesce pending" CHECK
  IRQ-A IRQ-RESET 3 0 DO I IRQ-A IRQ-EVENT I IRQ-A IRQ-EVENT LOOP
  IRQ-A IRQ>PENDING + @ 7 S" duplicate masked edges coalesce" CHECK
  I IRQ-A IRQ-MASK!
  IRQ-A IRQ>REQUESTS + @ expected S" enabling delivers previously masked events" CHECK
  IRQ-A IRQ>PENDING + @ expected 7 XOR S" delivery removes pending bits" CHECK
 LOOP ;
: TEST-PRIORITY ( -- )
 16 0 DO
  8 0 DO
   IRQ-A IRQ-RESET J IRQ-A IRQ-LEVEL! TRUE I IRQ-A IRQ-RAW!
   J 8 AND 0<> I J 7 AND < OR { eligible -- }
   IRQ-A IRQ-LINE? eligible S" threshold and SGS selection" CHECK
   eligible IF IRQ-A IRQ-ACK I 2* S" logical source vector" CHECK THEN
  LOOP
 LOOP
 256 1 DO
  IRQ-A IRQ-RESET I IRQ-A IRQ>REQUESTS + ! IRQ-A IRQ-RECHECK
  0 { first -- } BEGIN I 1 first LSHIFT AND 0= WHILE first 1+ TO first REPEAT
  IRQ-A IRQ>LATCH + @ first S" all nonempty request combinations choose highest logical priority" CHECK
 LOOP ;
: TEST-LATCH ( -- )
 IRQ-A IRQ-RESET 7 IRQ-A IRQ-MASK!
 IRQ-CLOCK IRQ-A IRQ-EVENT IRQ-RXRDY IRQ-A IRQ-EVENT
 IRQ-A IRQ>LATCH + @ IRQ-CLOCK S" already latched source does not change" CHECK
 IRQ-A IRQ-ACK 4 S" acknowledge old latched clock" CHECK
 IRQ-A IRQ>REQUESTS + @ 1 S" acknowledge removes only selected request" CHECK
 IRQ-A IRQ-LINE? TRUE S" remaining request retains held line while blocked" CHECK
 IRQ-A IRQ-ACK 4 S" repeated acknowledge before E4 retains vector" CHECK
 3 IRQ-A IRQ-LEVEL! IRQ-A IRQ>LATCH + @ IRQ-RXRDY S" E4 unlock reselects highest pending request" CHECK
 IRQ-A IRQ-ACK 0 S" receive new source after E4" CHECK
 IRQ-A IRQ-LINE? FALSE S" no requests clears line" CHECK
 IRQ-A IRQ>BLOCKED + @ FALSE S" no requests releases latch block" CHECK ;
: TEST-MASK-TRANSITIONS ( -- )
 IRQ-A IRQ-RESET 7 IRQ-A IRQ-MASK! IRQ-CLOCK IRQ-A IRQ-EVENT
 0 IRQ-A IRQ-MASK!
 IRQ-A IRQ-LINE? FALSE S" masking active sole request clears line" CHECK
 IRQ-A IRQ>PENDING + @ 0 S" masking active request does not requeue it" CHECK
 7 IRQ-A IRQ-MASK! IRQ-A IRQ-LINE? FALSE S" unmask does not resurrect cleared active event" CHECK
 0 IRQ-A IRQ-MASK! IRQ-CLOCK IRQ-A IRQ-EVENT
 IRQ-A IRQ>PENDING + @ 4 S" new masked clock retained" CHECK
 1 IRQ-A IRQ-MASK! IRQ-A IRQ-LINE? TRUE S" E6 bit0 enables clock" CHECK
 IRQ-A IRQ>PENDING + @ 0 S" unmasked clock consumes pending" CHECK
 IRQ-A IRQ-ACK 4 S" unmasked clock vector" CHECK
 IRQ-A IRQ-RESET 7 IRQ-A IRQ-MASK! 0 IRQ-A IRQ-LEVEL! IRQ-CLOCK IRQ-A IRQ-EVENT
 IRQ-A IRQ-LINE? FALSE S" threshold suppression keeps line inactive" CHECK
 IRQ-A IRQ>REQUESTS + @ 4 S" threshold suppression preserves request" CHECK
 2 IRQ-A IRQ-LEVEL! IRQ-A IRQ-LINE? FALSE S" threshold uses strict less-than" CHECK
 3 IRQ-A IRQ-LEVEL! IRQ-A IRQ-LINE? TRUE S" threshold enables source two at three" CHECK ;
: TEST-HELD-MASK ( -- )
 IRQ-A IRQ-RESET 7 IRQ-A IRQ-MASK! IRQ-CLOCK IRQ-A IRQ-EVENT
 TRUE IRQ-OPN IRQ-A IRQ-RAW! 0 IRQ-A IRQ-MASK!
 IRQ-A IRQ>REQUESTS + @ 16 S" masking latched clock preserves raw OPN request" CHECK
 IRQ-A IRQ>LATCH + @ IRQ-CLOCK S" masking latched clock does not reselect while blocked" CHECK
 IRQ-A IRQ-LINE? TRUE S" remaining raw request keeps held line" CHECK
 8 IRQ-A IRQ-LEVEL! IRQ-A IRQ>LATCH + @ IRQ-OPN S" E4 reselects raw OPN request" CHECK
 FALSE IRQ-OPN IRQ-A IRQ-RAW!
 IRQ-A IRQ-LINE? FALSE S" all raw requests clear held line" CHECK
 TRUE 7 IRQ-A IRQ-RAW! IRQ-A IRQ>LATCH + @ 7 S" new request latches without E4 after idle unlock" CHECK ;
: TEST-INDEPENDENCE ( -- )
 IRQ-A IRQ-RESET IRQ-B IRQ-RESET 7 IRQ-A IRQ-MASK! 1 IRQ-B IRQ-MASK!
 IRQ-RXRDY IRQ-A IRQ-EVENT IRQ-VRTC IRQ-B IRQ-EVENT
 IRQ-B IRQ-SNAPSHOT /IRQ MOVE IRQ-A IRQ-ACK DROP 0 IRQ-A IRQ-LEVEL! IRQ-A IRQ-RESET
 IRQ-B /IRQ IRQ-SNAPSHOT /IRQ COMPARE 0 S" other controller complete state unchanged" CHECK
 IRQ-B IRQ>PENDING + @ 2 S" other controller pending edge retained" CHECK ;
: BAD-SOURCE ( -- ) TRUE 8 IRQ-A IRQ-RAW! ;
: BAD-NEGATIVE ( -- ) -1 IRQ-A IRQ-EVENT ;
: BAD-MASK ( -- ) 256 IRQ-A IRQ-MASK! ;
: BAD-LEVEL ( -- ) -1 IRQ-A IRQ-LEVEL! ;
: EMPTY-ACK ( -- ) IRQ-A IRQ-ACK DROP ;
: TEST-ERRORS ( -- )
 IRQ-A IRQ-RESET IRQ-A IRQ-SNAPSHOT /IRQ MOVE
 ['] BAD-SOURCE CATCH IRQ-ARGUMENT-ERROR S" invalid raw source" CHECK
 ['] BAD-NEGATIVE CATCH IRQ-ARGUMENT-ERROR S" invalid event source" CHECK
 ['] BAD-MASK CATCH IRQ-ARGUMENT-ERROR S" invalid mask byte" CHECK
 ['] BAD-LEVEL CATCH IRQ-ARGUMENT-ERROR S" invalid level byte" CHECK
 ['] EMPTY-ACK CATCH IRQ-NOT-ACTIVE-ERROR S" no active acknowledge" CHECK
 IRQ-A /IRQ IRQ-SNAPSHOT /IRQ COMPARE 0 S" failed operations preserve controller" CHECK ;
TEST-RESET TEST-MASKS TEST-PRIORITY TEST-LATCH TEST-MASK-TRANSITIONS TEST-HELD-MASK TEST-INDEPENDENCE TEST-ERRORS
TEST-END BYE
