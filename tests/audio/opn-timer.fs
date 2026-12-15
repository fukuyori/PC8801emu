INCLUDE ./../../src/audio/opn-timer.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME ALSO PC88-OPN-TIMER ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE TM-FM /FM ALLOT CREATE TM /OPT ALLOT CREATE TM-SAVED /OPT ALLOT CREATE TM-FMSAVED /FM ALLOT
: TM-FRESH ( -- ) TM-FM TM OPT-INIT ;
: TM-W ( value reg now ticks -- ) TM OPT-WRITE ;
: TM-ADV ( now -- ) TM OPT-ADVANCE ;
: TM-SAVE ( -- ) TM TM-SAVED /OPT MOVE TM-FM TM-FMSAVED /FM MOVE ;
: TM-SAME ( -- ) TM /OPT TM-SAVED /OPT COMPARE 0 S" whole timer unchanged" CHECK TM-FM /FM TM-FMSAVED /FM COMPARE 0 S" whole FM unchanged" CHECK ;
: MIN-A ( -- ) 255 36 0 0 TM-W 3 37 0 0 TM-W ;
: MIN-B ( -- ) 255 38 0 0 TM-W ;
: TEST-COLD ( -- )
 TM /OPT 255 FILL TM-FM /FM 255 FILL TM-FRESH
 /OPT 88 S" timer context11 cells" CHECK
 TM OPT>IRQ-XT + @ 0 S" observer field reserved zero" CHECK
 TM OPT>GUARD + @ 0 S" guard field initialized zero" CHECK
 TM OPT-NOW@ 0 S" cold now" CHECK TM OPT-SCALE@ 6 S" cold prescale6" CHECK
 TM OPT-STATUS@ 0 S" cold status" CHECK TM OPT-IRQ@ 0 S" cold IRQ" CHECK
 TM OPT-NEXT-DUE -1 S" no cold deadline" CHECK TM OPT-LAST-FM-TICKS@ 0 S" cold FM ticks" CHECK
 0 TM OPT-DEADLINE@ -1 S" cold A stopped" CHECK 1 TM OPT-DEADLINE@ -1 S" cold B stopped" CHECK
 0 0 TM-FM FM-CSM-LIVE@ 0 S" cold FM reset" CHECK ;
: TEST-A ( -- )
 TM-FRESH MIN-A 5 39 0 0 TM-W
 0 TM OPT-DEADLINE@ 72 S" A starts at72" CHECK 71 TM-ADV TM OPT-STATUS@ 0 S" before expiry" CHECK
 72 TM-ADV TM OPT-STATUS@ 1 S" A flag at expiry" CHECK TM OPT-IRQ@ 1 S" sticky flag asserts IRQ" CHECK
 0 TM OPT-DEADLINE@ 144 S" reload from deadline" CHECK
 0 39 80 0 TM-W 0 TM OPT-DEADLINE@ -1 S" clear load stops A" CHECK
 TM OPT-STATUS@ 1 S" stop and disable retain status" CHECK TM OPT-IRQ@ 1 S" disable does not mask sticky IRQ" CHECK
 32 39 80 0 TM-W TM OPT-STATUS@ 1 S" B reset does not clear A" CHECK
 16 39 80 0 TM-W TM OPT-STATUS@ 0 S" A reset clears A" CHECK TM OPT-IRQ@ 0 S" cleared status lowers IRQ" CHECK ;
: TEST-TIE-CSM ( -- )
 TM-FRESH MIN-A MIN-B 143 39 0 15 TM-W
 0 TM OPT-DEADLINE@ 72 S" A tie deadline" CHECK 1 TM OPT-DEADLINE@ 72 S" B shortened initial deadline" CHECK
 72 TM-ADV TM OPT-STATUS@ 3 S" both flags at same clock" CHECK
 0 TM OPT-DEADLINE@ 144 S" A tie reload" CHECK 1 TM OPT-DEADLINE@ 1224 S" B reload no initial phase subtraction" CHECK
 4 0 DO 2 I TM-FM FM-CSM-LIVE@ 1 S" TimerA actual expiry notifies all CSM slots" CHECK LOOP
 TM-FRESH MIN-A 129 39 0 0 TM-W 72 TM-ADV TM OPT-STATUS@ 0 S" IRQ-disabled expiry does not set flag" CHECK
 TM OPT-IRQ@ 0 S" IRQ remains low" CHECK
 4 0 DO 2 I TM-FM FM-CSM-LIVE@ 1 S" CSM expiry independent of IRQ enable" CHECK LOOP ;
: TEST-VALUE-SCALE ( -- )
 TM-FRESH 255 36 0 0 TM-W 2 37 0 0 TM-W 5 39 0 0 TM-W
 0 TM OPT-DEADLINE@ 144 S" original value period" CHECK
 3 37 20 0 TM-W 0 TM OPT-DEADLINE@ 144 S" running value change preserves old deadline" CHECK
 2 50 TM OPT-SCALE! 0 TM OPT-DEADLINE@ 144 S" running scale change preserves old deadline" CHECK
 144 TM-ADV 0 TM OPT-DEADLINE@ 168 S" reload uses new value and scale" CHECK
 3 168 TM OPT-SCALE! 0 TM OPT-DEADLINE@ 192 S" expiry at scale write happens first with old scale" CHECK
 192 TM-ADV 0 TM OPT-DEADLINE@ 228 S" subsequent reload uses scale3" CHECK
 TM-FRESH MIN-A 5 39 0 0 TM-W 16 39 72 0 TM-W
 TM OPT-STATUS@ 0 S" expiry then same-clock reset clears new flag" CHECK
 0 TM OPT-DEADLINE@ -1 S" same-clock mode stops reloaded timer" CHECK ;
: TEST-B-PHASE ( -- )
 3 0 DO 16 0 DO
 TM-FRESH MIN-B J CASE 0 OF 2 ENDOF 1 OF 3 ENDOF 2 OF 6 ENDOF ENDCASE { scale -- }
 scale 0 TM OPT-SCALE! 2 39 0 I TM-W
 1 TM OPT-DEADLINE@ 16 I - 12 * scale * S" every initial B phase and prescale" CHECK
 TM OPT-NEXT-DUE { due -- } due TM-ADV
 1 TM OPT-DEADLINE@ due 192 scale * + S" B reload full16 ticks at every phase" CHECK
 0 39 due I TM-W 2 39 due I 32 + TM-W
 1 TM OPT-DEADLINE@ due 16 I - 12 * scale * + S" B stop-start reapplies explicit totalFM phase" CHECK
 LOOP LOOP ;
: TEST-WARM ( -- )
 TM-FRESH MIN-A 3 0 TM OPT-SCALE! 5 39 0 9 TM-W 40 TM-ADV
 23 TM-FM FM-EG-COUNTER + ! 77 TM-FM FM-PREPARE-COUNT + !
 45 TM OPT-WARM-RESET
 TM OPT-NOW@ 45 S" warm now" CHECK TM OPT-SCALE@ 3 S" warm preserves prescale" CHECK
 TM OPT-LAST-FM-TICKS@ 9 S" warm preserves driver totalFM ticks" CHECK
 TM OPT-STATUS@ 0 S" warm clears flags" CHECK TM OPT-IRQ@ 0 S" warm clears IRQ" CHECK
 TM OPT-NEXT-DUE -1 S" warm cancels both timers" CHECK
 TM-FM FM-EG-COUNTER + @ 23 S" warm preserves FM EG counter" CHECK
 TM-FM FM-PREPARE-COUNT + @ 77 S" warm preserves prepare cadence" CHECK
 39 TM-FM FM-REG@ 0 S" warm clears mode" CHECK ;
: BAD-BYTE ( -- ) 256 36 0 0 TM-W ;
: BAD-REG ( -- ) 0 40 0 0 TM-W ;
: BAD-TIME ( -- ) -1 TM-ADV ;
: BACK-TIME ( -- ) 0 TM-ADV ;
: BACK-TICKS ( -- ) 0 36 10 9 TM-W ;
: BAD-SCALE ( -- ) 4 10 TM OPT-SCALE! ;
: BAD-TIMER ( -- ) 2 TM OPT-DEADLINE@ DROP ;
: TEST-BAD ( -- )
 TM-FRESH TM-SAVE ['] BAD-BYTE CATCH -9100 S" byte validation" CHECK TM-SAME
 ['] BAD-REG CATCH -9100 S" register validation" CHECK TM-SAME
 ['] BAD-TIME CATCH -8840 S" negative time" CHECK TM-SAME
 ['] BAD-TIMER CATCH -9100 S" timer id validation" CHECK TM-SAME
 0 36 10 10 TM-W TM-SAVE
 ['] BACK-TIME CATCH -9103 S" backwards time rejected" CHECK TM-SAME
 ['] BACK-TICKS CATCH -9103 S" backwards explicit FM ticks rejected" CHECK TM-SAME
 ['] BAD-SCALE CATCH -9100 S" scale validation before advance" CHECK TM-SAME ;
: START-OVERFLOW ( -- ) 3 39 TM OPT-NOW@ 0 TM-W ;
: EXPIRE-OVERFLOW ( -- ) TIME-MAX 28 - TM-ADV ;
: TEST-BOUND ( -- )
 TM-FRESH MIN-A MIN-B TIME-MAX 100 - TM-ADV TM-SAVE
 ['] START-OVERFLOW CATCH -8840 S" mode start preflights both deadlines" CHECK TM-SAME
 1 39 TM OPT-NOW@ 0 TM-W TM-SAVE
 ['] EXPIRE-OVERFLOW CATCH -8840 S" reload overflow before expiry effects" CHECK TM-SAME
 0 39 TIME-MAX 29 - 0 TM-W TM OPT-NEXT-DUE -1 S" stop before terminal overflow" CHECK ;

: TM-BAD-CONTEXT ( -- ) 0 OPT-STATUS@ DROP ;
: TM-GUARD-ADVANCE ( -- ) 0 TM OPT-ADVANCE ;
: TM-GUARD-WRITE ( -- ) 0 36 0 0 TM OPT-WRITE ;
: TM-GUARD-SCALE ( -- ) 6 0 TM OPT-SCALE! ;
: TM-GUARD-WARM ( -- ) 0 TM OPT-WARM-RESET ;
: TM-GUARD-INIT ( -- ) TM-FM TM OPT-INIT ;
: TEST-CONTEXT-GUARD ( -- )
 TM-FRESH TM-SAVE ['] TM-BAD-CONTEXT CATCH -9101 S" null context rejected" CHECK TM-SAME
 1 TM OPT>GUARD + ! TM-SAVE
 ['] TM-GUARD-ADVANCE CATCH -9102 S" guard blocks advance" CHECK TM-SAME
 ['] TM-GUARD-WRITE CATCH -9102 S" guard blocks write" CHECK TM-SAME
 ['] TM-GUARD-SCALE CATCH -9102 S" guard blocks scale" CHECK TM-SAME
 ['] TM-GUARD-WARM CATCH -9102 S" guard blocks warm reset" CHECK TM-SAME
 ['] TM-GUARD-INIT CATCH -9102 S" guard blocks reinitialization" CHECK TM-SAME
 TM OPT-IRQ@ 0 S" pure getter allowed with guard set" CHECK TM-SAME
 0 TM OPT>GUARD + ! ;

TEST-CONTEXT-GUARD TEST-COLD TEST-A TEST-TIE-CSM TEST-VALUE-SCALE TEST-B-PHASE TEST-WARM TEST-BAD TEST-BOUND
TEST-END BYE
