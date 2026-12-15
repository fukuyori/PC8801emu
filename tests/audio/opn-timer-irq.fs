INCLUDE ./../../src/audio/opn-timer.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME ALSO PC88-OPN-TIMER ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE TI-FM /FM ALLOT CREATE TI-A /OPT ALLOT
CREATE TI-FM-B /FM ALLOT CREATE TI-B /OPT ALLOT
CREATE TI-SAVED /OPT ALLOT CREATE TI-FM-SAVED /FM ALLOT
CREATE TI-EVENTS 128 CELLS ALLOT VARIABLE TI-COUNT
-9198 CONSTANT TI-OBSERVER-ERROR
: TI-RECORD { index field -- addr } index 8 * field + CELLS TI-EVENTS + ;
: TI-LOG { line now timer | record -- }
 timer TI-A S" observer receives its context" CHECK
 line timer OPT-IRQ@ S" observer sees committed line" CHECK
 now timer OPT-NOW@ S" observer sees committed time" CHECK
 timer OPT>GUARD + @ 1 S" callback runs with guard set" CHECK
 TI-COUNT @ 0 TI-RECORD TO record
 line record ! now record CELL+ ! timer OPT-STATUS@ record 2 CELLS + !
 0 timer OPT-DEADLINE@ record 3 CELLS + ! 1 timer OPT-DEADLINE@ record 4 CELLS + !
 39 TI-FM FM-REG@ record 5 CELLS + ! 2 0 TI-FM FM-CSM-LIVE@ record 6 CELLS + !
 timer OPT>GUARD + @ record 7 CELLS + ! 1 TI-COUNT +! ;
: TI-THROW { line now timer -- } line now timer TI-LOG TI-OBSERVER-ERROR THROW ;
: TI-FRESH ( -- )
 TI-FM TI-A OPT-INIT TI-FM-B TI-B OPT-INIT 0 TI-COUNT ! TI-EVENTS 128 CELLS ERASE ;
: TI-W ( value reg now ticks -- ) TI-A OPT-WRITE ;
: TI-MIN-A ( -- ) 255 36 0 0 TI-W 3 37 0 0 TI-W ;
: TI-MIN-B ( -- ) 255 38 0 0 TI-W ;
: TI-CLEAN-GUARD ( -- ) TI-A OPT>GUARD + @ 0 S" guard cleaned up" CHECK ;
: TI-ADV72 ( -- ) 72 TI-A OPT-ADVANCE ;
: TI-CLEAR72 ( -- ) 16 39 72 22 TI-A OPT-WRITE ;
: TI-SCALE100 ( -- ) 3 100 TI-A OPT-SCALE! ;
: TI-WARM100 ( -- ) 100 TI-A OPT-WARM-RESET ;
: TI-WRITE-FIRST ( -- ) 16 39 72 7 TI-A OPT-WRITE ;
: TEST-TI-ATTACH-COLD ( -- )
 TI-FRESH TI-MIN-A ['] TI-LOG TI-A OPT-IRQ-OBSERVER!
 TI-COUNT @ 0 S" attach low is quiet" CHECK TI-A OPT-IRQ@ 0 S" caller can synchronize low getter" CHECK
 5 39 0 0 TI-W 72 TI-A OPT-ADVANCE TI-COUNT @ 1 S" expiry high edge once" CHECK
 ['] TI-THROW TI-A OPT-IRQ-OBSERVER! TI-COUNT @ 1 S" replacing high observer is quiet" CHECK
 TI-A OPT-IRQ@ 1 S" caller can synchronize high getter" CHECK
 0 TI-A OPT-IRQ-OBSERVER! 16 39 72 0 TI-W TI-COUNT @ 1 S" detached low edge is silent" CHECK
 TI-FRESH TI-MIN-A ['] TI-LOG TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W 72 TI-A OPT-ADVANCE
 TI-FM TI-A OPT-INIT TI-COUNT @ 1 S" cold reconstruct does not call old observer" CHECK
 TI-A OPT-IRQ@ 0 S" cold external line needs caller synchronization" CHECK
 TI-A OPT>IRQ-XT + @ 0 S" cold removes observer" CHECK TI-CLEAN-GUARD ;
: TEST-TI-WARM ( -- )
 TI-FRESH TI-MIN-A ['] TI-LOG TI-A OPT-IRQ-OBSERVER! 133 39 0 31 TI-W 72 TI-A OPT-ADVANCE
 0 3 TI-RECORD @ 144 S" expiry callback sees committed reload" CHECK
 0 6 TI-RECORD @ 1 S" expiry callback sees committed CSM notification" CHECK
 17 TI-FM FM-EG-COUNTER + ! 200 TI-FM FM-PREPARE-COUNT + !
 100 TI-A OPT-WARM-RESET
 TI-COUNT @ 2 S" warm emits one falling edge" CHECK
 1 0 TI-RECORD @ 0 S" warm callback line low" CHECK 1 1 TI-RECORD @ 100 S" warm callback time" CHECK
 1 2 TI-RECORD @ 0 S" warm callback flags cleared" CHECK
 1 3 TI-RECORD @ -1 S" warm callback A cancelled" CHECK 1 4 TI-RECORD @ -1 S" warm callback B cancelled" CHECK
 1 5 TI-RECORD @ 0 S" warm callback FM mode reset" CHECK 1 6 TI-RECORD @ 0 S" warm callback CSM cleared" CHECK
 TI-A OPT>IRQ-XT + @ ['] TI-LOG S" warm retains observer" CHECK
 TI-A OPT-LAST-FM-TICKS@ 31 S" warm retains total ticks" CHECK
 TI-FM FM-EG-COUNTER + @ 17 S" warm retains EG counter" CHECK
 TI-FM FM-PREPARE-COUNT + @ 200 S" warm retains prepare count" CHECK TI-CLEAN-GUARD ;
: TEST-TI-TIE-THROW ( -- )
 TI-FRESH TI-MIN-A TI-MIN-B ['] TI-THROW TI-A OPT-IRQ-OBSERVER! 143 39 0 15 TI-W
 ['] TI-ADV72 CATCH TI-OBSERVER-ERROR S" original observer exception propagated" CHECK
 TI-COUNT @ 1 S" first tie event threw once" CHECK TI-CLEAN-GUARD
 TI-A OPT-NOW@ 72 S" exception leaves time at committed A expiry" CHECK
 TI-A OPT-STATUS@ 1 S" A flag committed and B flag not yet set" CHECK TI-A OPT-IRQ@ 1 S" A IRQ committed" CHECK
 0 TI-A OPT-DEADLINE@ 144 S" A reloaded before exception" CHECK
 1 TI-A OPT-DEADLINE@ 72 S" equal-time B remains pending" CHECK TI-A OPT-NEXT-DUE 72 S" pending B is next due" CHECK
 4 0 DO 2 I TI-FM FM-CSM-LIVE@ 1 S" A CSM all slots committed" CHECK LOOP
 0 3 TI-RECORD @ 144 S" throwing observer saw reloaded A" CHECK
 0 4 TI-RECORD @ 72 S" throwing observer saw unconsumed B" CHECK
 TI-A OPT>IRQ-XT + @ ['] TI-THROW S" failing observer not silently detached" CHECK
 0 TI-A OPT-IRQ-OBSERVER! 72 TI-A OPT-ADVANCE
 TI-A OPT-STATUS@ 3 S" explicit recovery after detach processes remaining B" CHECK
 1 TI-A OPT-DEADLINE@ 1224 S" recovered B reload" CHECK
 TI-COUNT @ 1 S" recovery does not replay committed A IRQ" CHECK TI-CLEAN-GUARD ;
: TEST-TI-WRITE-THROW ( -- )
 TI-FRESH TI-MIN-A ['] TI-THROW TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W
 ['] TI-WRITE-FIRST CATCH TI-OBSERVER-ERROR S" pre-write expiry exception propagated" CHECK TI-CLEAN-GUARD
 39 TI-FM FM-REG@ 5 S" write not applied after prior expiry observer throw" CHECK
 TI-A OPT-LAST-FM-TICKS@ 0 S" unexecuted write did not commit its ticks" CHECK
 0 TI-A OPT-DEADLINE@ 144 S" prior expiry remains reloaded" CHECK
 0 TI-A OPT-IRQ-OBSERVER! 16 39 72 7 TI-W
 TI-A OPT-STATUS@ 0 S" caller-directed recovery clear" CHECK
 TI-FRESH TI-MIN-A 5 39 0 0 TI-W 72 TI-A OPT-ADVANCE ['] TI-THROW TI-A OPT-IRQ-OBSERVER!
 ['] TI-CLEAR72 CATCH TI-OBSERVER-ERROR S" mode observer exception propagated after commit" CHECK TI-CLEAN-GUARD
 39 TI-FM FM-REG@ 16 S" mode write remains committed" CHECK
 TI-A OPT-LAST-FM-TICKS@ 22 S" mode ticks committed" CHECK
 TI-A OPT-STATUS@ 0 S" mode clear committed" CHECK TI-A OPT-IRQ@ 0 S" mode low committed" CHECK
 0 TI-A OPT-DEADLINE@ -1 S" mode cancellation committed" CHECK
 0 5 TI-RECORD @ 16 S" observer saw committed new mode" CHECK ;
: TEST-TI-SCALE-WARM-THROW ( -- )
 TI-FRESH TI-MIN-A ['] TI-THROW TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W
 ['] TI-SCALE100 CATCH TI-OBSERVER-ERROR S" scale advance exception" CHECK TI-CLEAN-GUARD
 TI-A OPT-NOW@ 72 S" scale target100 not reached after expiry callback failed" CHECK
 TI-A OPT-SCALE@ 6 S" future scale mutation not committed" CHECK
 0 TI-A OPT-DEADLINE@ 144 S" completed expiry reload retained old scale" CHECK
 0 TI-A OPT-IRQ-OBSERVER! 3 100 TI-A OPT-SCALE!
 TI-A OPT-SCALE@ 3 S" caller-directed repaired scale update" CHECK
 TI-FRESH TI-MIN-A 133 39 0 5 TI-W 72 TI-A OPT-ADVANCE ['] TI-THROW TI-A OPT-IRQ-OBSERVER!
 ['] TI-WARM100 CATCH TI-OBSERVER-ERROR S" warm falling observer exception" CHECK TI-CLEAN-GUARD
 TI-A OPT-NOW@ 100 S" warm timestamp committed" CHECK
 TI-A OPT-STATUS@ 0 S" warm flags committed" CHECK TI-A OPT-IRQ@ 0 S" warm line committed" CHECK
 TI-A OPT-NEXT-DUE -1 S" warm deadlines committed" CHECK
 39 TI-FM FM-REG@ 0 S" warm FM reset committed" CHECK
 2 0 TI-FM FM-CSM-LIVE@ 0 S" warm CSM reset committed" CHECK
 TI-A OPT>IRQ-XT + @ ['] TI-THROW S" failed warm retains observer" CHECK ;
: TI-BAD-ADVANCE ( -- ) TI-A OPT-NOW@ TI-A OPT-ADVANCE ;
: TI-BAD-WRITE ( -- ) 0 36 TI-A OPT-NOW@ 0 TI-A OPT-WRITE ;
: TI-BAD-SCALE ( -- ) 6 TI-A OPT-NOW@ TI-A OPT-SCALE! ;
: TI-BAD-WARM ( -- ) TI-A OPT-NOW@ TI-A OPT-WARM-RESET ;
: TI-BAD-INIT ( -- ) TI-FM TI-A OPT-INIT ;
: TI-BAD-ATTACH ( -- ) 0 TI-A OPT-IRQ-OBSERVER! ;
: TI-CONTEXT-SAME ( -- )
 TI-A /OPT TI-SAVED /OPT COMPARE 0 S" rejected callback mutation leaves timer unchanged" CHECK
 TI-FM /FM TI-FM-SAVED /FM COMPARE 0 S" rejected callback mutation leaves FM unchanged" CHECK ;
: TI-REENTER { line now timer -- }
 line now timer TI-LOG TI-A TI-SAVED /OPT MOVE TI-FM TI-FM-SAVED /FM MOVE
 ['] TI-BAD-ADVANCE CATCH -9102 S" callback advance rejected" CHECK TI-CONTEXT-SAME
 ['] TI-BAD-WRITE CATCH -9102 S" callback write rejected" CHECK TI-CONTEXT-SAME
 ['] TI-BAD-SCALE CATCH -9102 S" callback scale rejected" CHECK TI-CONTEXT-SAME
 ['] TI-BAD-WARM CATCH -9102 S" callback warm rejected" CHECK TI-CONTEXT-SAME
 ['] TI-BAD-INIT CATCH -9102 S" callback cold rejected" CHECK TI-CONTEXT-SAME
 ['] TI-BAD-ATTACH CATCH -9102 S" callback attach/detach rejected" CHECK TI-CONTEXT-SAME
 23 36 0 0 TI-B OPT-WRITE ;
: TEST-TI-REENTRY ( -- )
 TI-FRESH TI-MIN-A ['] TI-REENTER TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W 72 TI-A OPT-ADVANCE
 TI-COUNT @ 1 S" handled reentry errors allow observer to finish" CHECK TI-CLEAN-GUARD
 36 TI-FM-B FM-REG@ 23 S" independent context mutation remains allowed" CHECK
 TI-B OPT>GUARD + @ 0 S" independent context guard restored" CHECK
 TI-A OPT-STATUS@ 1 S" outer expiry remains committed after handled reentry" CHECK ;

: TEST-TI-WRITE-DOUBLE-EDGE ( -- )
 TI-FRESH TI-MIN-A ['] TI-LOG TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W
 16 39 72 0 TI-W TI-COUNT @ 2 S" one write dispatches expiry high then clear low" CHECK
 0 0 TI-RECORD @ 1 S" due-before-write first edge high" CHECK
 1 0 TI-RECORD @ 0 S" due-before-write second edge low" CHECK
 0 1 TI-RECORD @ 72 S" first edge same clock" CHECK 1 1 TI-RECORD @ 72 S" second edge same clock" CHECK
 0 5 TI-RECORD @ 5 S" expiry observer sees previous mode before write" CHECK
 0 3 TI-RECORD @ 144 S" expiry observer sees reload before write" CHECK
 1 5 TI-RECORD @ 16 S" clear observer sees new mode" CHECK
 1 3 TI-RECORD @ -1 S" clear observer sees stop" CHECK TI-CLEAN-GUARD ;
: TEST-TI-WARM-BEFORE-THROW ( -- )
 TI-FRESH TI-MIN-A ['] TI-THROW TI-A OPT-IRQ-OBSERVER! 5 39 0 0 TI-W
 ['] TI-WARM100 CATCH TI-OBSERVER-ERROR S" warm prior expiry observer error propagated" CHECK TI-CLEAN-GUARD
 TI-A OPT-NOW@ 72 S" warm target not reached on prior expiry error" CHECK
 39 TI-FM FM-REG@ 5 S" warm not executed after prior expiry error" CHECK
 0 TI-A OPT-DEADLINE@ 144 S" completed prior expiry retained before warm" CHECK
 TI-A OPT-STATUS@ 1 S" warm prior expiry flags committed" CHECK
 TI-A OPT-IRQ@ 1 S" warm prior expiry high committed" CHECK ;


VARIABLE TI-NEST-COUNT
: TI-THROW-B { line now timer -- }
 timer TI-B S" nested observer receives B context" CHECK
 timer OPT>GUARD + @ 1 S" nested B guard active" CHECK
 TI-A OPT>GUARD + @ 1 S" outer A guard remains active" CHECK
 line timer OPT-IRQ@ S" nested B IRQ committed" CHECK
 1 TI-NEST-COUNT +! TI-OBSERVER-ERROR THROW ;
: TI-CALL-B { line now timer -- } line now timer TI-LOG 72 TI-B OPT-ADVANCE ;
: TEST-TI-NESTED-THROW ( -- )
 TI-FRESH TI-MIN-A 0 TI-NEST-COUNT !
 255 36 0 0 TI-B OPT-WRITE 3 37 0 0 TI-B OPT-WRITE 5 39 0 0 TI-B OPT-WRITE
 ['] TI-THROW-B TI-B OPT-IRQ-OBSERVER! ['] TI-CALL-B TI-A OPT-IRQ-OBSERVER!
 5 39 0 0 TI-W ['] TI-ADV72 CATCH TI-OBSERVER-ERROR S" nested original error preserved" CHECK
 TI-CLEAN-GUARD TI-B OPT>GUARD + @ 0 S" nested B guard cleaned" CHECK
 TI-A OPT-STATUS@ 1 S" outer A event remains committed" CHECK
 TI-B OPT-STATUS@ 1 S" nested B event remains committed" CHECK
 0 TI-A OPT-DEADLINE@ 144 S" outer A reload retained" CHECK
 0 TI-B OPT-DEADLINE@ 144 S" nested B reload retained" CHECK
 TI-A OPT-NOW@ 72 S" outer A committed time" CHECK TI-B OPT-NOW@ 72 S" nested B committed time" CHECK
 TI-COUNT @ 1 S" outer observer external effect retained" CHECK
 TI-NEST-COUNT @ 1 S" nested observer external effect retained" CHECK ;

TEST-TI-NESTED-THROW TEST-TI-WRITE-DOUBLE-EDGE TEST-TI-WARM-BEFORE-THROW TEST-TI-ATTACH-COLD TEST-TI-WARM TEST-TI-TIE-THROW TEST-TI-WRITE-THROW TEST-TI-SCALE-WARM-THROW TEST-TI-REENTRY
TEST-END BYE
