INCLUDE ./../../src/audio/opn-phase.fs
INCLUDE ./../support/assert.fs
ALSO PC88-TIME ALSO PC88-OPN-PHASE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE PH-A /OPH ALLOT CREATE PH-B /OPH ALLOT CREATE PH-SAVED /OPH ALLOT
CREATE PH-SCALES 2 , 3 , 6 ,
CREATE PH-WRAP-COUNTS 715827883 , 477218589 , 238609295 ,
CREATE PH-MAX-COUNTS 1537228673524957184 , 1024819116399132672 , 512409559273308160 ,
CREATE PH-LAST-GRID-COUNTS 384307168381239296 , 256204779099783168 , 128102389818327040 ,
: PH-SAVE ( -- ) PH-A PH-SAVED /OPH MOVE ;
: PH-SAME ( -- ) PH-A /OPH PH-SAVED /OPH COMPARE 0 S" complete phase unchanged" CHECK ;
: PH-REF { index samples scale | count -- ticks }
 0 TO count samples 0 ?DO
  index scale 3 * MOD 0= IF count 1+ TO count THEN
  index 1+ OPH-INDEX-MASK AND TO index
 LOOP count ;
: PH-COUNT-ONE { index samples scale -- }
 index samples scale OPH-COUNT index samples scale PH-REF S" fast count equals bounded per-sample law" CHECK ;
: TEST-PH-COUNT ( -- )
 3 0 DO 36 0 DO 97 0 DO
 J I K CELLS PH-SCALES + @ PH-COUNT-ONE
 OPH-INDEX-MODULUS 36 - J + I K CELLS PH-SCALES + @ PH-COUNT-ONE
 LOOP LOOP LOOP ;
: TEST-PH-COLD ( -- )
 PH-A /OPH 255 FILL PH-A OPH-INIT PH-B OPH-INIT
 /OPH 48 S" six-cell phase layout" CHECK PH-A OPH>MARK + @ PH-A S" self marker" CHECK
 PH-A OPH-NOW@ 0 S" cold now" CHECK PH-A OPH-NEXT-SAMPLE@ 0 S" first sample at0" CHECK
 PH-A OPH-INDEX@ 0 S" cold index0" CHECK PH-A OPH-TICKS@ 0 S" cold count0" CHECK
 PH-A OPH-SCALE@ 6 S" cold scale6" CHECK PH-A OPH-NEXT-NATIVE@ 0 S" first sample native at0" CHECK
 0 PH-A OPH-BEFORE 0 PH-A OPH-BEFORE PH-A OPH-TICKS@ 0 S" repeat BEFORE0 excludes first sample" CHECK
 0 PH-A OPH-SAMPLE TRUE S" sample0 native" CHECK
 PH-A OPH-TICKS@ 1 S" first native count1" CHECK PH-A OPH-NEXT-SAMPLE@ 4 S" next grid4" CHECK
 PH-A OPH-NEXT-NATIVE@ 72 S" standard next native72" CHECK PH-B OPH-TICKS@ 0 S" independent context" CHECK
 1 PH-A OPH-BEFORE PH-A OPH-TICKS@ 1 S" before1 includes sample0" CHECK
 4 PH-A OPH-BEFORE 4 PH-A OPH-SAMPLE FALSE S" grid4 not native at scale6" CHECK
 72 PH-A OPH-BEFORE PH-A OPH-TICKS@ 1 S" write72 beforegenerate gets one tick" CHECK
 PH-A OPH-INDEX@ 18 S" index18 is next at72" CHECK
 72 PH-A OPH-SAMPLE TRUE S" sample72 native" CHECK PH-A OPH-TICKS@ 2 S" after sample72 count2" CHECK ;
: PH-MANUAL-BEFORE { at phase -- }
 BEGIN phase OPH-NEXT-SAMPLE@ at < WHILE phase OPH-NEXT-SAMPLE@ phase OPH-SAMPLE DROP REPEAT
 at phase OPH-BEFORE ;
: PH-MATCH ( -- )
 PH-A OPH-NOW@ PH-B OPH-NOW@ S" manual vs fast now" CHECK
 PH-A OPH-NEXT-SAMPLE@ PH-B OPH-NEXT-SAMPLE@ S" manual vs fast grid" CHECK
 PH-A OPH-INDEX@ PH-B OPH-INDEX@ S" manual vs fast index" CHECK
 PH-A OPH-TICKS@ PH-B OPH-TICKS@ S" manual vs fast count" CHECK
 PH-A OPH-SCALE@ PH-B OPH-SCALE@ S" manual vs fast scale" CHECK ;
: PH-TRANSITION { before after at -- }
 PH-A OPH-INIT PH-B OPH-INIT before 0 PH-A OPH-SCALE! before 0 PH-B OPH-SCALE!
 at PH-A OPH-BEFORE at PH-B PH-MANUAL-BEFORE
 after at PH-A OPH-SCALE! after at PH-B OPH-SCALE! PH-MATCH
 at 85 + PH-A OPH-BEFORE at 85 + PH-B PH-MANUAL-BEFORE PH-MATCH ;
: TEST-PH-TRANSITIONS ( -- )
 3 0 DO 3 0 DO 81 0 DO K CELLS PH-SCALES + @ J CELLS PH-SCALES + @ I PH-TRANSITION LOOP LOOP LOOP ;
: TEST-PH-SELECT ( -- )
 PH-A OPH-INIT 2 0 PH-A OPH-SCALE! 0 PH-A OPH-SAMPLE DROP
 3 1 PH-A OPH-SCALE! PH-A OPH-INDEX@ 1 S" scale change keeps index" CHECK
 PH-A OPH-NEXT-NATIVE@ 36 S" new multiple from global index" CHECK
 6 35 PH-A OPH-SCALE! PH-A OPH-TICKS@ 1 S" pending36 native not clocked before35" CHECK
 PH-A OPH-NEXT-NATIVE@ 72 S" scale6 cancels old native point36" CHECK
 2 36 PH-A OPH-SCALE! PH-A OPH-NEXT-NATIVE@ 48 S" scale2 uses index9 residue" CHECK
 36 PH-A OPH-SAMPLE FALSE S" sample36 not native under new scale2" CHECK
 48 PH-A OPH-BEFORE 48 PH-A OPH-SAMPLE TRUE S" sample48 native" CHECK
 PH-A OPH-TICKS@ 2 S" prescale sequence full count" CHECK ;
: TEST-PH-WRAP ( -- )
 3 0 DO
 PH-A OPH-INIT I CELLS PH-SCALES + @ 0 PH-A OPH-SCALE!
 OPH-INDEX-MODULUS 4 - 4 * { at -- }
 at PH-A OPH-BEFORE PH-A OPH-INDEX@ OPH-INDEX-MODULUS 4 - S" near-wrap index" CHECK
 PH-A OPH-NEXT-NATIVE@ at S" last native before wrap" CHECK
 at PH-A OPH-SAMPLE TRUE S" native before wrap" CHECK
 PH-A OPH-TICKS@ I CELLS PH-WRAP-COUNTS + @ S" native total before wrap" CHECK
 PH-A OPH-NEXT-NATIVE@ at 16 + S" wrap beats ordinary next multiple" CHECK
 at 16 + PH-A OPH-BEFORE PH-A OPH-INDEX@ 0 S" uint32 wraps to index0" CHECK
 at 16 + PH-A OPH-SAMPLE TRUE S" index0 clocks FM after wrap" CHECK
 PH-A OPH-TICKS@ I CELLS PH-WRAP-COUNTS + @ 1+ S" total FM ticks does not wrap" CHECK
 PH-A OPH-NEXT-NATIVE@ at 16 + I CELLS PH-SCALES + @ 12 * + S" next native from new index0 origin" CHECK
 at 17 + PH-A OPH-WARM-RESET
 PH-A OPH-INDEX@ 1 S" warm keeps wrapped index" CHECK
 PH-A OPH-TICKS@ I CELLS PH-WRAP-COUNTS + @ 1+ S" warm keeps full FM count" CHECK
 PH-A OPH-SCALE@ I CELLS PH-SCALES + @ S" warm keeps scale" CHECK
 LOOP ;
: TEST-PH-HUGE ( -- )
 3 0 DO I CELLS PH-SCALES + @ { scale -- }
 0 OPH-INDEX-MODULUS scale OPH-COUNT I CELLS PH-WRAP-COUNTS + @ S" complete32bit lap" CHECK
 0 OPH-INDEX-MODULUS 2* scale OPH-COUNT I CELLS PH-WRAP-COUNTS + @ 2* S" two complete laps" CHECK
 OPH-INDEX-MODULUS 4 - 8 scale OPH-COUNT 2 S" head tail native across wrap" CHECK
 0 TIME-MAX scale OPH-COUNT I CELLS PH-MAX-COUNTS + @ S" maximum sample count constant-time" CHECK
 OPH-INDEX-MASK TIME-MAX scale OPH-COUNT I CELLS PH-MAX-COUNTS + @ S" maximum count from last index" CHECK
 PH-A OPH-INIT scale 0 PH-A OPH-SCALE! TIME-MAX 3 - PH-A OPH-BEFORE
 PH-A OPH-NEXT-SAMPLE@ TIME-MAX 3 - S" last representable next grid" CHECK
 PH-A OPH-INDEX@ OPH-INDEX-MASK S" huge before index low32" CHECK
 PH-A OPH-TICKS@ I CELLS PH-LAST-GRID-COUNTS + @ S" huge before count64" CHECK
 LOOP ;
: PH-BEFORE0 ( -- ) 0 PH-A OPH-BEFORE ;
: PH-SCALE0 ( -- ) 6 0 PH-A OPH-SCALE! ;
: PH-WARM0 ( -- ) 0 PH-A OPH-WARM-RESET ;
: PH-SAMPLE0 ( -- ) 0 PH-A OPH-SAMPLE DROP ;
: PH-SAMPLE8 ( -- ) 8 PH-A OPH-SAMPLE DROP ;
: PH-NEGATIVE ( -- ) -1 PH-A OPH-BEFORE ;
: PH-BAD-SCALE ( -- ) 4 100 PH-A OPH-SCALE! ;
: PH-BAD-INDEX ( -- ) OPH-INDEX-MODULUS 1 6 OPH-COUNT DROP ;
: PH-BAD-SAMPLES ( -- ) 0 -1 6 OPH-COUNT DROP ;
: PH-BAD-CONTEXT ( -- ) 0 OPH-TICKS@ DROP ;
: PH-LAST-SAMPLE ( -- ) TIME-MAX 3 - PH-A OPH-SAMPLE DROP ;
: PH-LAST-NATIVE ( -- ) PH-A OPH-NEXT-NATIVE@ DROP ;
: PH-LAST-BEFORE ( -- ) TIME-MAX PH-A OPH-BEFORE ;
: PH-OVER-BEFORE ( -- ) 1 PH-A OPH-BEFORE ;
: TEST-PH-ERRORS ( -- )
 PH-A OPH-INIT 0 PH-A OPH-SAMPLE DROP PH-SAVE
 ['] PH-BEFORE0 CATCH -9142 S" BEFORE cannot return to sampled clock" CHECK PH-SAME
 ['] PH-SCALE0 CATCH -9142 S" SCALE cannot return to sampled clock" CHECK PH-SAME
 ['] PH-WARM0 CATCH -9142 S" WARM cannot return to sampled clock" CHECK PH-SAME
 ['] PH-SAMPLE0 CATCH -9142 S" double SAMPLE rejected" CHECK PH-SAME
 ['] PH-SAMPLE8 CATCH -9142 S" skipped sample rejected" CHECK PH-SAME
 ['] PH-NEGATIVE CATCH -8840 S" negative time rejected" CHECK PH-SAME
 ['] PH-BAD-SCALE CATCH -9140 S" invalid scale before advance" CHECK PH-SAME
 ['] PH-BAD-INDEX CATCH -9140 S" count index range" CHECK PH-SAME
 ['] PH-BAD-SAMPLES CATCH -8840 S" negative sample count" CHECK PH-SAME
 ['] PH-BAD-CONTEXT CATCH -9141 S" null phase rejected" CHECK PH-SAME
 PH-A OPH-INIT TIME-MAX 3 - PH-A OPH-BEFORE PH-SAVE
 ['] PH-LAST-SAMPLE CATCH -8840 S" last SAMPLE rejects unrepresentable next grid" CHECK PH-SAME
 ['] PH-LAST-NATIVE CATCH -8840 S" next native overflow is pure" CHECK PH-SAME
 ['] PH-LAST-BEFORE CATCH -8840 S" BEFORE preflights next grid overflow" CHECK PH-SAME
 TIME-MAX 3 - PH-A OPH-BEFORE PH-SAME
 PH-A OPH-INIT TIME-MAX PH-A OPH>TICKS + ! PH-SAVE
 ['] PH-SAMPLE0 CATCH -8840 S" native tick count overflow before SAMPLE commit" CHECK PH-SAME
 ['] PH-OVER-BEFORE CATCH -8840 S" native tick overflow before fast commit" CHECK PH-SAME
 PH-A OPH-INIT 0 PH-A OPH-SAMPLE DROP TIME-MAX PH-A OPH>TICKS + !
 4 PH-A OPH-SAMPLE FALSE S" nonnative sample may retain MAX ticks" CHECK
 PH-A OPH-TICKS@ TIME-MAX S" zero increment does not overflow" CHECK ;

: PH-REF-NEXT { index scale | distance -- samples }
 0 TO distance BEGIN index scale 3 * MOD 0<> WHILE
 index 1+ OPH-INDEX-MASK AND TO index distance 1+ TO distance REPEAT distance ;
: PH-NEXT-ONE { index scale | at -- }
 PH-A OPH-INIT scale 0 PH-A OPH-SCALE! index 4 * PH-A OPH-BEFORE
 PH-A OPH-NEXT-NATIVE@ index 4 * index scale PH-REF-NEXT 4 * + S" next native equals bounded search including wrap" CHECK
 PH-SAVE PH-A OPH-NOW@ DROP PH-A OPH-NEXT-SAMPLE@ DROP PH-A OPH-INDEX@ DROP
 PH-A OPH-TICKS@ DROP PH-A OPH-SCALE@ DROP PH-A OPH-NEXT-NATIVE@ DROP PH-SAME
 PH-A OPH-NEXT-NATIVE@ TO at at PH-A OPH-BEFORE at PH-A OPH-SAMPLE TRUE S" selected native actually clocks FM" CHECK ;
: TEST-PH-NEXT ( -- )
 3 0 DO 36 0 DO I J CELLS PH-SCALES + @ PH-NEXT-ONE
 OPH-INDEX-MODULUS 36 - I + J CELLS PH-SCALES + @ PH-NEXT-ONE LOOP LOOP ;
: PH-PAST ( -- ) 71 PH-A OPH-BEFORE ;
: PH-NATIVE72 ( -- ) 72 PH-A OPH-SAMPLE DROP ;
: TEST-PH-EXTRA-BOUND ( -- )
 PH-A OPH-INIT 72 PH-A OPH-BEFORE PH-SAVE
 ['] PH-PAST CATCH -9142 S" backwards BEFORE rejected before an unprocessed sample" CHECK PH-SAME
 PH-A OPH-INIT 0 PH-A OPH-SAMPLE DROP TIME-MAX PH-A OPH>TICKS + !
 72 PH-A OPH-BEFORE PH-A OPH-TICKS@ TIME-MAX S" zero-native fast advance may retain MAX count" CHECK PH-SAVE
 ['] PH-NATIVE72 CATCH -8840 S" next native overflow after zero-native interval" CHECK PH-SAME ;

TEST-PH-NEXT TEST-PH-EXTRA-BOUND TEST-PH-COUNT TEST-PH-COLD TEST-PH-TRANSITIONS TEST-PH-SELECT TEST-PH-WRAP TEST-PH-HUGE TEST-PH-ERRORS
TEST-END BYE
