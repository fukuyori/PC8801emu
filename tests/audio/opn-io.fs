INCLUDE ./../../src/audio/opn-io.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FM-A /FM ALLOT CREATE FM-B /FM ALLOT
CREATE OPN-A /OPN ALLOT CREATE OPN-B /OPN ALLOT
CREATE SAVED /OPN ALLOT CREATE SAVED-FM /FM ALLOT
CREATE ZERO-OPN /OPN ALLOT ZERO-OPN /OPN ERASE
VARIABLE IN-A-COUNT VARIABLE IN-B-COUNT VARIABLE OUT-A-COUNT VARIABLE OUT-B-COUNT
VARIABLE SEEN-NOW VARIABLE SEEN-CONTEXT VARIABLE SEEN-DATA VARIABLE SEEN-BUSY
: INPUT-A ( now opn -- byte ) SEEN-CONTEXT ! SEEN-NOW ! 1 IN-A-COUNT +! $123 ;
: INPUT-B ( now opn -- byte ) SEEN-CONTEXT ! SEEN-NOW ! 1 IN-B-COUNT +! $45 ;
: OUTPUT-A ( byte now opn -- )
 DUP SEEN-CONTEXT ! OPN>BUSY-END + @ SEEN-BUSY ! SEEN-NOW ! SEEN-DATA ! 1 OUT-A-COUNT +! ;
: OUTPUT-B ( byte now opn -- ) SEEN-CONTEXT ! SEEN-NOW ! SEEN-DATA ! 1 OUT-B-COUNT +! ;
: THROW-IN ( now opn -- byte ) 2DROP -9018 THROW ;
: THROW-OUT ( byte now opn -- ) DROP 2DROP -9019 THROW ;
: FRESH ( -- )
 FM-A FM-RESET FM-B FM-RESET FM-A OPN-A OPN-INIT FM-B OPN-B OPN-INIT
 0 IN-A-COUNT ! 0 IN-B-COUNT ! 0 OUT-A-COUNT ! 0 OUT-B-COUNT ! ;
: SELECT-REG ( reg -- ) 0 OPN-A OPN-ADDRESS! ;
: WRITE-REG { value reg now opn -- }
 reg now opn OPN-ADDRESS! value now opn OPN-DATA! ;
: TEST-COLD ( -- )
 FRESH /OPN 104 S" OPN layout bytes" CHECK
 OPN-A OPN-ADDRESS@ 0 S" cold address" CHECK OPN-A OPN-PRESCALE@ 6 S" cold prescale" CHECK
 0 OPN-A OPN-STATUS@ 0 S" timer placeholder starts clear" CHECK
 16 0 DO I OPN-A OPN-SSG-REG@ 0 S" cold SSG registers" CHECK LOOP
 $77 40 FM-A FM-WRITE FM-A SAVED-FM /FM MOVE FM-A OPN-A OPN-INIT
 FM-A /FM SAVED-FM /FM COMPARE 0 S" cold bus init preserves borrowed FM" CHECK
 OPN-A OPN-FM-DIVIDER 72 S" native FM clock divisor default" CHECK
 OPN-A OPN-SSG-CLOCK-RATIO 2 S" SSG default denominator" CHECK 1 S" SSG default numerator" CHECK ;
: TEST-REGISTERS ( -- )
 FRESH
 14 0 DO
  256 0 DO
   I J 0 OPN-A WRITE-REG
   0 OPN-A OPN-DATA@ I S" SSG register raw bytes read without hardware masks" CHECK
  LOOP
 LOOP
 $1A5 $130 0 OPN-A WRITE-REG
 48 FM-A FM-REG@ $A5 S" FM write forwarding and byte normalization" CHECK
 0 OPN-A OPN-DATA@ 0 S" selected FM registers cannot be read through data bus" CHECK
 $FF $A4 0 OPN-A WRITE-REG $12 $A0 0 OPN-A WRITE-REG
 $A4 FM-A FM-REG@ $3F S" FM upper frequency latch handled by existing FM writer" CHECK
 $12 $B0 0 OPN-A WRITE-REG 0 FM-A FM-ALGORITHM@ 2 S" forwarded algorithm write changes FM state" CHECK ;
: TEST-GPIO ( -- )
 FRESH $E SELECT-REG 0 OPN-A OPN-DATA@ $FF S" inputA with null callback floats high" CHECK
 $F SELECT-REG 0 OPN-A OPN-DATA@ $FF S" inputB with null callback floats high" CHECK
 ['] INPUT-A ['] INPUT-B OPN-A OPN-INPUTS!
 ['] OUTPUT-A ['] OUTPUT-B OPN-A OPN-OUTPUTS!
 $AA $E 0 OPN-A WRITE-REG $BB $F 0 OPN-A WRITE-REG
 OUT-A-COUNT @ 0 S" input-mode writes latch without external A output" CHECK
 OUT-B-COUNT @ 0 S" input-mode writes latch without external B output" CHECK
 $E SELECT-REG 0 OPN-A OPN-DATA@ $23 S" input callback return is normalized" CHECK
 IN-A-COUNT @ 1 S" A input invoked" CHECK SEEN-CONTEXT @ OPN-A S" input gets own chip" CHECK
 $F SELECT-REG 0 OPN-A OPN-DATA@ $45 S" B input callback" CHECK
 IN-B-COUNT @ 1 S" B input invoked" CHECK
 $C0 7 0 OPN-A WRITE-REG
 OUT-A-COUNT @ 0 S" direction change does not flush A latch to callback" CHECK
 OUT-B-COUNT @ 0 S" direction change does not flush B latch" CHECK
 $E SELECT-REG 0 OPN-A OPN-DATA@ $AA S" outputA reads prior input-mode write latch" CHECK
 $F SELECT-REG 0 OPN-A OPN-DATA@ $BB S" outputB reads its latch" CHECK
 $5A $E 10 OPN-A WRITE-REG OUT-A-COUNT @ 1 S" outputA callback when output enabled" CHECK
 SEEN-DATA @ $5A S" output receives byte" CHECK SEEN-NOW @ 10 S" output receives requested clock" CHECK
 SEEN-BUSY @ 202 S" output observes committed BUSY end" CHECK
 $A5 $F 10 OPN-A WRITE-REG OUT-B-COUNT @ 1 S" outputB callback" CHECK
 $40 7 20 OPN-A WRITE-REG $F 20 OPN-A OPN-ADDRESS!
 20 OPN-A OPN-DATA@ $45 S" independent B returns to input" CHECK
 SEEN-NOW @ 20 S" input receives requested clock before NOW commit" CHECK
 $E 20 OPN-A OPN-ADDRESS! 20 OPN-A OPN-DATA@ $5A S" A stays in output mode" CHECK
 $80 7 30 OPN-A WRITE-REG $E 30 OPN-A OPN-ADDRESS!
 30 OPN-A OPN-DATA@ $23 S" A switches independently back to input" CHECK
 $F 30 OPN-A OPN-ADDRESS! 30 OPN-A OPN-DATA@ $A5 S" B remains latched output" CHECK
 $7E $E 30 OPN-A WRITE-REG OUT-A-COUNT @ 1 S" new input A write does not emit output" CHECK
 $7F $F 30 OPN-A WRITE-REG OUT-B-COUNT @ 2 S" new output B write emits callback" CHECK ;
: TEST-BUSY ( -- )
 FRESH $30 SELECT-REG 0 OPN-A OPN-STATUS@ 0 S" address write is not BUSY" CHECK
 $11 0 OPN-A OPN-DATA! 0 OPN-A OPN-STATUS@ $80 S" data write marks BUSY immediately" CHECK
 191 OPN-A OPN-STATUS@ $80 S" BUSY before end" CHECK 192 OPN-A OPN-STATUS@ 0 S" BUSY end is exclusive" CHECK
 $2F 192 OPN-A OPN-ADDRESS! OPN-A OPN-PRESCALE@ 2 S" address2F prescale2" CHECK
 193 OPN-A OPN-STATUS@ 0 S" prescale select does not mark BUSY" CHECK
 $44 193 OPN-A OPN-DATA! 3 OPN-A OPN-STATUS-FLAGS!
 256 OPN-A OPN-STATUS@ $83 S" injected timer flags combined with BUSY" CHECK
 257 OPN-A OPN-STATUS@ 3 S" prescale2 BUSY length64" CHECK
 258 OPN-A OPN-STATUS@ 3 S" status read does not clear injected flags" CHECK
 FRESH $44 $E 10 OPN-A WRITE-REG $55 $F 100 OPN-A WRITE-REG
 OPN-A OPN>BUSY-END + @ 292 S" later data write replaces busy deadline" CHECK ;
: TEST-PRESCALE ( -- )
 FRESH $2E SELECT-REG OPN-A OPN-PRESCALE@ 3 S" 6 then2E selects3" CHECK
 OPN-A OPN-FM-DIVIDER 36 S" native FM divisor at3" CHECK
 OPN-A OPN-SSG-CLOCK-RATIO 1 S" SSG3 denominator" CHECK 1 S" SSG3 numerator" CHECK
 $2E SELECT-REG OPN-A OPN-PRESCALE@ 3 S" repeated2E retains3" CHECK
 $2F SELECT-REG $2E SELECT-REG OPN-A OPN-PRESCALE@ 2 S" 2E does not change2" CHECK
 OPN-A OPN-FM-DIVIDER 24 S" native FM divisor at2" CHECK
 OPN-A OPN-SSG-CLOCK-RATIO 1 S" SSG2 denominator" CHECK 2 S" SSG2 numerator" CHECK
 $2D SELECT-REG OPN-A OPN-PRESCALE@ 6 S" 2D selects6 from2" CHECK ;
: REMEMBER ( -- ) OPN-A SAVED /OPN MOVE FM-A SAVED-FM /FM MOVE ;
: CHECK-UNCHANGED ( -- )
 OPN-A /OPN SAVED /OPN COMPARE 0 S" failed operation preserves complete OPN" CHECK
 FM-A /FM SAVED-FM /FM COMPARE 0 S" failed operation preserves borrowed FM" CHECK ;
: BAD-INPUT ( -- ) 100 OPN-A OPN-DATA@ DROP ;
: BAD-OUTPUT ( -- ) $66 100 OPN-A OPN-DATA! ;
: PAST-ADDRESS ( -- ) $20 99 OPN-A OPN-ADDRESS! ;
: PAST-DATA ( -- ) $11 99 OPN-A OPN-DATA! ;
: PAST-STATUS ( -- ) 99 OPN-A OPN-STATUS@ DROP ;
: PAST-READ ( -- ) 99 OPN-A OPN-DATA@ DROP ;
: NEGATIVE-STATUS ( -- ) -1 OPN-A OPN-STATUS@ DROP ;
: NULL-CONTEXT ( -- ) 0 0 OPN-STATUS@ DROP ;
: HUGE-DATA ( -- ) $11 OPN-TIME-MAX OPN-A OPN-DATA! ;
: NULL-FM ( -- ) 0 OPN-A OPN-INIT ;
: COLD-STATUS ( -- ) 0 ZERO-OPN OPN-STATUS@ DROP ;
: TEST-ERRORS ( -- )
 FRESH ['] THROW-IN 0 OPN-A OPN-INPUTS! $E SELECT-REG REMEMBER
 ['] BAD-INPUT CATCH -9018 S" input callback exception propagates" CHECK CHECK-UNCHANGED
 $30 100 OPN-A OPN-ADDRESS! REMEMBER
 ['] PAST-ADDRESS CATCH OPN-TIME-ERROR S" past address rejected" CHECK CHECK-UNCHANGED
 ['] PAST-DATA CATCH OPN-TIME-ERROR S" past data rejected" CHECK CHECK-UNCHANGED
 ['] PAST-STATUS CATCH OPN-TIME-ERROR S" past status rejected" CHECK CHECK-UNCHANGED
 ['] PAST-READ CATCH OPN-TIME-ERROR S" past data read rejected" CHECK CHECK-UNCHANGED
 ['] NEGATIVE-STATUS CATCH OPN-TIME-ERROR S" negative chipclock rejected" CHECK CHECK-UNCHANGED
 ['] NULL-CONTEXT CATCH OPN-STATE-ERROR S" null chip rejected before memory access" CHECK CHECK-UNCHANGED
 ['] HUGE-DATA CATCH OPN-TIME-ERROR S" busy end overflow rejected before write" CHECK CHECK-UNCHANGED
 ['] NULL-FM CATCH OPN-STATE-ERROR S" null borrowed FM rejected before erase" CHECK CHECK-UNCHANGED
 ['] COLD-STATUS CATCH OPN-STATE-ERROR S" zero uninitialized chip rejected" CHECK
 FRESH $40 7 0 OPN-A WRITE-REG $E SELECT-REG ['] THROW-OUT 0 OPN-A OPN-OUTPUTS!
 ['] BAD-OUTPUT CATCH -9019 S" output observer exception propagates after commit" CHECK
 $E OPN-A OPN-SSG-REG@ $66 S" output exception retains new latch" CHECK
 OPN-A OPN>NOW + @ 100 S" output exception retains time" CHECK
 OPN-A OPN>BUSY-END + @ 292 S" output exception retains BUSY" CHECK ;
: TEST-INDEPENDENCE ( -- )
 FRESH OPN-B SAVED /OPN MOVE FM-B SAVED-FM /FM MOVE
 $34 $30 0 OPN-A WRITE-REG $A5 $E 10 OPN-A WRITE-REG $2F 20 OPN-A OPN-ADDRESS!
 OPN-B /OPN SAVED /OPN COMPARE 0 S" independent other chip complete state" CHECK
 FM-B /FM SAVED-FM /FM COMPARE 0 S" independent other borrowed FM" CHECK ;
: TEST-WARM ( -- )
 FRESH ['] INPUT-A ['] INPUT-B OPN-A OPN-INPUTS!
 ['] OUTPUT-A ['] OUTPUT-B OPN-A OPN-OUTPUTS!
 $2F 100 OPN-A OPN-ADDRESS! $C0 7 100 OPN-A WRITE-REG $55 $E 100 OPN-A WRITE-REG
 3 OPN-A OPN-STATUS-FLAGS! FM-A /FM $5A FILL $12345678 FM-A FM-EG-COUNTER + !
 3123 FM-A FM-PREPARE-COUNT + !
 OPN-A OPN-WARM-RESET
 OPN-A OPN-ADDRESS@ $E S" warm reset retains address" CHECK
 OPN-A OPN-PRESCALE@ 2 S" warm reset retains prescale" CHECK
 OPN-A OPN>NOW + @ 100 S" warm reset retains host time" CHECK
 OPN-A OPN>BUSY-END + @ 164 S" warm reset retains host BUSY deadline" CHECK
 OPN-A OPN>INPUT-A + @ ['] INPUT-A S" warm reset retains input configuration" CHECK
 OPN-A OPN>OUTPUT-A + @ ['] OUTPUT-A S" warm reset retains output configuration" CHECK
 OPN-A OPN>FM + @ FM-A S" warm reset retains FM binding" CHECK
 OPN-A OPN>STATUS + @ 0 S" warm reset clears represented status flags" CHECK
 FM-A FM-EG-COUNTER + @ $12345678 S" warm reset retains EG counter" CHECK
 FM-A FM-PREPARE-COUNT + @ 3123 S" warm reset retains prepare cadence" CHECK
 FM-A FM-MODIFIED + @ 7 S" warm reset invalidates all channel caches" CHECK
 16 0 DO I OPN-A OPN-SSG-REG@ 0 S" warm reset clears raw SSG registers" CHECK LOOP
 3 0 DO
  I FM-A FM-CHANNEL FM-CH-FB-PENDING + @ 0 S" warm reset clears pending capture bookkeeping" CHECK
 LOOP
 FM-B FM-RESET $12345678 FM-B FM-EG-COUNTER + ! 3123 FM-B FM-PREPARE-COUNT + !
 FM-A /FM FM-B /FM COMPARE 0 S" all other represented FM fields return to reset state" CHECK
 OUT-A-COUNT @ 1 S" warm reset does not emit GPIO callback" CHECK
 100 OPN-A OPN-DATA@ $23 S" cleared direction returns port to configured input" CHECK
 OPN-A OPN-WARM-RESET 100 OPN-A OPN-STATUS@ $80 S" repeated warm reset keeps host BUSY" CHECK ;
TEST-COLD TEST-REGISTERS TEST-GPIO TEST-BUSY TEST-PRESCALE TEST-ERRORS TEST-INDEPENDENCE TEST-WARM TEST-END BYE
