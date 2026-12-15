INCLUDE ./../../src/audio/fm-channel.fs
INCLUDE ./../../src/audio/opn-io.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR ALSO PC88-FM-CHANNEL ALSO PC88-OPN ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE FP-OPN /OPN ALLOT
CREATE FP-A /FM ALLOT CREATE FP-B /FM ALLOT CREATE FP-SAVED /FM ALLOT
: FP-TICK ( -- ) FP-A FM-CHANNEL-CLOCK FP-A FM-CHANNEL-CAPTURE-ALL ;
: FP-BAD ( -- ) -1 40 FP-A FM-WRITE ;
: FP-UNCAPTURED ( -- ) FP-A FM-CHANNEL-CLOCK ;
: FP-SAME ( -- ) FP-A /FM FP-SAVED /FM COMPARE 0 S" rejected operation preserves all state" CHECK ;
: TEST-DIRTY ( -- )
 FP-A FM-RESET FP-B FM-RESET
 /FM 2024 S" caller allocation includes two header cells" CHECK
 FP-A FM-PREPARE-COUNT + @ 0 S" cold prepare count zero" CHECK
 FP-A FM-MODIFIED + @ 7 S" cold all channels dirty" CHECK
 256 0 DO 0 FP-A FM-MODIFIED + ! 0 I FP-A FM-WRITE
 FP-A FM-MODIFIED + @ 7 S" every valid engine write dirties even ignored registers" CHECK LOOP
 0 FP-A FM-MODIFIED + ! FP-A FP-SAVED /FM MOVE ['] FP-BAD CATCH -8900 S" invalid byte rejected before dirty" CHECK FP-SAME
 FP-B FM-PREPARE-COUNT + @ 0 S" other context count untouched" CHECK
 FP-B FM-MODIFIED + @ 7 S" other context dirty untouched" CHECK ;
: TEST-CADENCE ( -- )
 FP-A FM-RESET 999 FP-A FM-PREPARE-COUNT + ! FP-TICK
 FP-A FM-PREPARE-COUNT + @ 0 S" dirty short circuits counter increment and resets" CHECK
 FP-A FM-MODIFIED + @ 0 S" prepare clears dirty" CHECK
 -1 0 0 FP-A FM-OPERATOR !
 4096 0 DO FP-TICK LOOP
 FP-A FM-PREPARE-COUNT + @ 4096 S" clean 4096 clocks have not prepared" CHECK
 0 0 FP-A FM-EG-KEY@ 0 S" diagnostic direct key injection waits for prepare" CHECK
 FP-TICK
 FP-A FM-PREPARE-COUNT + @ 0 S" 4097th clean tick prepares" CHECK
 0 0 FP-A FM-EG-KEY@ 1 S" periodic prepare applies pending key" CHECK
 0 40 FP-A FM-WRITE FP-TICK
 0 0 FP-A FM-EG-KEY@ 0 S" normal KEY write prepares immediately next clock" CHECK
 FP-A FM-CHANNEL-CLOCK FP-A FP-SAVED /FM MOVE
 ['] FP-UNCAPTURED CATCH -8907 S" capture guard before prepare bookkeeping" CHECK FP-SAME
 FP-A FM-CHANNEL-CAPTURE-ALL ;
: TEST-WARM ( -- )
 FP-A FM-RESET 12345 FP-A FM-EG-COUNTER + ! 4096 FP-A FM-PREPARE-COUNT + !
 31 80 FP-A FM-WRITE 240 40 FP-A FM-WRITE
 FP-A FM-WARM-RESET
 FP-A FM-EG-COUNTER + @ 12345 S" warm retains EG counter" CHECK
 FP-A FM-PREPARE-COUNT + @ 4096 S" warm retains prepare count" CHECK
 FP-A FM-MODIFIED + @ 7 S" warm dirties all channels" CHECK
 0 0 FP-A FM-EG-ATTEN@ 1023 S" warm resets envelope" CHECK
 0 0 FP-A FM-KEY@ 0 S" warm resets normal key" CHECK
 FP-TICK FP-A FM-PREPARE-COUNT + @ 0 S" first warm tick dirty prepare" CHECK
 FP-A FM-RESET FP-A FM-EG-COUNTER + @ 0 S" cold resets EG counter" CHECK
 FP-A FM-PREPARE-COUNT + @ 0 S" cold resets prepare count" CHECK ;
: TEST-SSG ( -- )
 FP-A FM-RESET FP-A FP-OPN OPN-INIT FP-TICK
 123 FP-A FM-PREPARE-COUNT + ! FP-A FP-SAVED /FM MOVE
 16 0 DO I 0 FP-OPN OPN-ADDRESS! 0 0 FP-OPN OPN-DATA! FP-SAME LOOP ;
TEST-DIRTY TEST-CADENCE TEST-WARM TEST-SSG TEST-END BYE
