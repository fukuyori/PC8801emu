INCLUDE ./../../src/audio/opn-timed-bus.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE ALSO PC88-OPN-TIMED-BUS ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE TB-FM /FM ALLOT CREATE TB-O /OPN ALLOT CREATE TB-T /OPT ALLOT CREATE TB-P /OPH ALLOT CREATE TB-B /OTB ALLOT
CREATE TB-FM2 /FM ALLOT CREATE TB-O2 /OPN ALLOT CREATE TB-T2 /OPT ALLOT CREATE TB-P2 /OPH ALLOT CREATE TB-B2 /OTB ALLOT
CREATE TB-SF /FM ALLOT CREATE TB-SO /OPN ALLOT CREATE TB-ST /OPT ALLOT CREATE TB-SP /OPH ALLOT CREATE TB-SB /OTB ALLOT
VARIABLE TB-CALLS VARIABLE TB-SEEN-TIME VARIABLE TB-SEEN-VALUE
: TB-FRESH ( -- )
 TB-FM TB-T OPT-INIT TB-FM TB-O OPN-INIT TB-P OPH-INIT TB-O TB-T TB-P TB-B OTB-INIT
 TB-FM2 TB-T2 OPT-INIT TB-FM2 TB-O2 OPN-INIT TB-P2 OPH-INIT TB-O2 TB-T2 TB-P2 TB-B2 OTB-INIT 0 TB-CALLS ! ;
: TB-W { value reg now -- } reg now TB-B OTB-ADDRESS! value now TB-B OTB-DATA! ;
: TB-MIN-A ( -- ) 255 36 0 TB-W 3 37 0 TB-W ;
: TB-SAVE ( -- ) TB-FM TB-SF /FM MOVE TB-O TB-SO /OPN MOVE TB-T TB-ST /OPT MOVE TB-P TB-SP /OPH MOVE TB-B TB-SB /OTB MOVE ;
: TB-SAME ( -- )
 TB-FM /FM TB-SF /FM COMPARE 0 S" FM unchanged" CHECK TB-O /OPN TB-SO /OPN COMPARE 0 S" bus unchanged" CHECK
 TB-T /OPT TB-ST /OPT COMPARE 0 S" timer unchanged" CHECK TB-P /OPH TB-SP /OPH COMPARE 0 S" phase unchanged" CHECK
 TB-B /OTB TB-SB /OTB COMPARE 0 S" binding unchanged" CHECK ;
: TB-CLEAN ( -- ) TB-B OTB>GUARD + @ 0 S" timed guard clear" CHECK
 /OPH 0 DO TB-B OTB>WORK + I + C@ 0 S" work phase cleared" CHECK LOOP ;
: TB-INPUT { now opn -- value }
 opn TB-O S" input context" CHECK now TB-SEEN-TIME ! 1 TB-CALLS +!
 TB-T OPT-NOW@ now S" input timer already advanced" CHECK TB-P OPH-NOW@ now S" input phase already advanced" CHECK
 TB-B OTB>GUARD + @ 1 S" input guard active" CHECK 165 ;
: TB-THROW-INPUT ( now opn -- value ) TB-INPUT DROP -9195 THROW ;
: TB-OUTPUT { value now opn -- }
 opn TB-O S" output context" CHECK value TB-SEEN-VALUE ! now TB-SEEN-TIME ! 1 TB-CALLS +!
 opn OPN>NOW + @ now S" output bus time committed" CHECK
 opn OPN>BUSY-END + @ now opn OPN-PRESCALE@ 32 * + S" output BUSY committed" CHECK
 14 opn OPN-SSG-REG@ value S" output latch committed" CHECK
 TB-B OTB>GUARD + @ 1 S" output guard active" CHECK ;
: TB-THROW-OUTPUT ( value now opn -- ) TB-OUTPUT -9195 THROW ;
: TEST-TB-COLD ( -- )
 TB-B /OTB ERASE TB-B2 /OTB ERASE TB-FRESH
 /OTB 96 S" binding plus private phase work" CHECK TB-B OTB-GENERATION@ 0 S" initial generation" CHECK
 TB-B OTB-OPN@ TB-O S" bound bus" CHECK TB-B OTB-TIMER@ TB-T S" bound timer" CHECK TB-B OTB-PHASE@ TB-P S" real provider bound" CHECK
 TB-O TB-T TB-P TB-B OTB-INIT TB-B OTB-GENERATION@ 1 S" rebind increments generation" CHECK TB-CLEAN ;
: TEST-TB-STATUS ( -- )
 TB-FRESH TB-MIN-A 5 39 0 TB-W
 71 TB-B OTB-STATUS@ 128 S" BUSY before expiry" CHECK
 72 TB-B OTB-STATUS@ 129 S" due-at-read timer flag plus BUSY" CHECK
 TB-P OPH-TICKS@ 1 S" native ticks before sample72" CHECK
 192 TB-B OTB-STATUS@ 1 S" BUSY strict end and sticky flag" CHECK
 TB-T OPT-IRQ@ 1 S" front internal IRQ state" CHECK TB-T OPT>IRQ-XT + @ 0 S" no front IRQ observer" CHECK
 TB-FRESH TB-MIN-A 133 39 0 TB-W 0 39 72 TB-W
 TB-T OPT-STATUS@ 1 S" expiry used old enable before incoming mode0" CHECK
 0 TB-T OPT-DEADLINE@ -1 S" new mode stopped reloaded timer" CHECK
 4 0 DO 2 I TB-FM FM-CSM-LIVE@ 1 S" old CSM mode applied before new FM mode write" CHECK LOOP
 TB-FRESH 255 36 0 TB-W 2 37 0 TB-W 5 39 0 TB-W 3 37 144 TB-W
 0 TB-T OPT-DEADLINE@ 288 S" due-at-value-write reload uses old value" CHECK
 288 TB-B OTB-ADVANCE 0 TB-T OPT-DEADLINE@ 360 S" later reload uses new value" CHECK TB-CLEAN ;
: TEST-TB-PRESCALE ( -- )
 TB-FRESH 255 38 0 TB-W 2 39 72 TB-W
 TB-P OPH-TICKS@ 1 S" B load uses actual provider count1" CHECK
 1 TB-T OPT-DEADLINE@ 1152 S" B initial period from native phase1" CHECK
 47 73 TB-B OTB-ADDRESS! TB-O OPN-PRESCALE@ 2 S" bus scale2" CHECK
 TB-T OPT-SCALE@ 2 S" timer scale2" CHECK TB-P OPH-SCALE@ 2 S" phase scale2" CHECK
 46 73 TB-B OTB-ADDRESS! TB-P OPH-SCALE@ 2 S" 2e at scale2 unchanged" CHECK
 1 TB-T OPT-DEADLINE@ 1152 S" prescale change did not alter live deadline" CHECK
 1152 TB-B OTB-ADVANCE 1 TB-T OPT-DEADLINE@ 1536 S" reload now uses scale2" CHECK
 TB-P OPH-TICKS@ 0> TRUE S" front counts native clocks" CHECK
 0 0 TB-FM FM-OPERATOR FM-OP-PHASE + @ 0 S" front FM remains raw shadow not PCM oscillator" CHECK TB-CLEAN ;
: TB-READ72 ( -- ) 72 TB-B OTB-DATA@ DROP ;
: TB-OUT72 ( -- ) 165 72 TB-B OTB-DATA! ;
: TB-PAST50 ( -- ) 50 TB-B OTB-STATUS@ DROP ;
: TEST-TB-GPIO-THROW ( -- )
 TB-FRESH TB-MIN-A 5 39 0 TB-W 14 0 TB-B OTB-ADDRESS! ['] TB-THROW-INPUT 0 TB-B OTB-INPUTS!
 ['] TB-READ72 CATCH -9195 S" input error preserved" CHECK TB-CLEAN
 TB-CALLS @ 1 S" input external effect retained" CHECK TB-O OPN>NOW + @ 0 S" input failure keeps old bus NOW" CHECK
 TB-T OPT-NOW@ 72 S" input failure keeps completed timer progress" CHECK TB-P OPH-NOW@ 72 S" input failure keeps phase progress" CHECK
 TB-O OPN>STATUS + @ 1 S" input failure keeps due timer status" CHECK
 TB-SAVE ['] TB-PAST50 CATCH -9103 S" source time prevents past retry despite old bus NOW" CHECK TB-SAME
 ['] TB-INPUT 0 TB-B OTB-INPUTS! 72 TB-B OTB-DATA@ 165 S" explicit repaired input read" CHECK
 TB-FRESH TB-MIN-A 5 39 0 TB-W 64 7 0 TB-W 14 0 TB-B OTB-ADDRESS! ['] TB-THROW-OUTPUT 0 TB-B OTB-OUTPUTS!
 ['] TB-OUT72 CATCH -9195 S" output error preserved" CHECK TB-CLEAN
 14 TB-O OPN-SSG-REG@ 165 S" output latch retained" CHECK TB-O OPN>NOW + @ 72 S" output NOW retained" CHECK
 TB-O OPN>BUSY-END + @ 264 S" output BUSY retained" CHECK TB-T OPT-STATUS@ 1 S" prior expiry retained" CHECK ;
: TEST-TB-WARM ( -- )
 TB-FRESH TB-MIN-A 133 39 0 TB-W 64 7 0 TB-W 165 14 0 TB-W 14 0 TB-B OTB-ADDRESS!
 ['] TB-OUTPUT 0 TB-B OTB-OUTPUTS! 100 TB-B OTB-WARM-RESET
 TB-CALLS @ 0 S" warm calls no GPIO observer" CHECK TB-O OPN-ADDRESS@ 14 S" warm preserves address" CHECK
 TB-O OPN>BUSY-END + @ 192 S" warm preserves BUSY deadline" CHECK
 TB-P OPH-TICKS@ 2 S" warm preserves progressed FM counter" CHECK
 TB-P OPH-INDEX@ 25 S" warm preserves sample index" CHECK
 TB-T OPT-NEXT-DUE -1 S" warm cancels timers" CHECK TB-T OPT-STATUS@ 0 S" warm clears sticky status" CHECK
 100 TB-B OTB-STATUS@ 128 S" warm BUSY remains active" CHECK
 14 TB-O OPN-SSG-REG@ 0 S" warm clears SSG latch" CHECK TB-CLEAN ;
: TB-BAD-ADDRESS ( -- ) 0 0 TB-B OTB-ADDRESS! ;
: TB-BAD-DATA ( -- ) 0 0 TB-B OTB-DATA! ;
: TB-BAD-READ ( -- ) 0 TB-B OTB-DATA@ DROP ;
: TB-BAD-STATUS ( -- ) 0 TB-B OTB-STATUS@ DROP ;
: TB-BAD-ADVANCE ( -- ) 0 TB-B OTB-ADVANCE ;
: TB-BAD-WARM ( -- ) 0 TB-B OTB-WARM-RESET ;
: TB-BAD-INIT ( -- ) TB-O TB-T TB-P TB-B OTB-INIT ;
: TB-BAD-INPUTS ( -- ) 0 0 TB-B OTB-INPUTS! ;
: TB-BAD-OUTPUTS ( -- ) 0 0 TB-B OTB-OUTPUTS! ;
: TB-REENTER { value now opn -- }
 value now opn TB-OUTPUT TB-SAVE
 ['] TB-BAD-ADDRESS CATCH -9151 S" GPIO address reentry rejected" CHECK TB-SAME
 ['] TB-BAD-DATA CATCH -9151 S" GPIO data reentry rejected" CHECK TB-SAME
 ['] TB-BAD-READ CATCH -9151 S" GPIO read reentry rejected" CHECK TB-SAME
 ['] TB-BAD-STATUS CATCH -9151 S" GPIO status reentry rejected" CHECK TB-SAME
 ['] TB-BAD-ADVANCE CATCH -9151 S" GPIO advance reentry rejected" CHECK TB-SAME
 ['] TB-BAD-WARM CATCH -9151 S" GPIO warm reentry rejected" CHECK TB-SAME
 ['] TB-BAD-INIT CATCH -9151 S" GPIO bind reentry rejected" CHECK TB-SAME
 ['] TB-BAD-INPUTS CATCH -9151 S" GPIO input reconfigure rejected" CHECK TB-SAME
 ['] TB-BAD-OUTPUTS CATCH -9151 S" GPIO output reconfigure rejected" CHECK TB-SAME
 TB-B OTB-PHASE@ TB-P S" GPIO pure getter permitted" CHECK ;
: TEST-TB-REENTRY ( -- )
 TB-FRESH 64 7 0 TB-W ['] TB-REENTER 0 TB-B OTB-OUTPUTS! 165 14 72 TB-W TB-CLEAN
 TB-CALLS @ 1 S" handled callback reentry returned normally" CHECK ;
: TB-BUSY-OVER ( -- ) 0 TIME-MAX 100 - TB-B OTB-DATA! ;
: TB-PHASE-OVER ( -- ) TIME-MAX TB-B OTB-STATUS@ DROP ;
: TB-TIMER-OVER ( -- ) TIME-MAX 4 - TB-B OTB-STATUS@ DROP ;
: TB-OLD-SOURCE ( -- ) TIME-MAX 200 - TB-B OTB-STATUS@ DROP ;
: TEST-TB-RANGE ( -- )
 TB-FRESH TB-SAVE ['] TB-BUSY-OVER CATCH -9011 S" BUSY overflow before any progress" CHECK TB-SAME TB-CLEAN
 ['] TB-PHASE-OVER CATCH -8840 S" phase overflow before any real source progress" CHECK TB-SAME TB-CLEAN
 TB-FRESH 255 36 TIME-MAX 300 - TB-W 3 37 TIME-MAX 300 - TB-W 133 39 TIME-MAX 300 - TB-W
 ['] TB-TIMER-OVER CATCH -8840 S" timer reload overflow keeps completed events" CHECK TB-CLEAN
 TB-T OPT-NOW@ TIME-MAX 84 - S" timer last completed expiry" CHECK
 0 TB-T OPT-DEADLINE@ TIME-MAX 12 - S" failing expiry remains unconsumed" CHECK
 TB-P OPH-NOW@ TIME-MAX 300 - S" phase prediction not committed on timer failure" CHECK
 TB-O OPN>NOW + @ TIME-MAX 300 - S" failed read bus time uncommitted" CHECK
 TB-O OPN>STATUS + @ 1 S" completed expiry status synchronized even on failure" CHECK
 TB-SAVE ['] TB-OLD-SOURCE CATCH -9103 S" retry cannot go behind advanced timer source" CHECK TB-SAME ;
: TEST-TB-TIME-UNITS ( -- )
 72 MAIN-HZ T>NS 18028 S" chipclock event ns floor" CHECK
 18028 MAIN-HZ NS>T-CEIL 72 S" event stamp recovery uses ceil" CHECK
 18028 MAIN-HZ NS-PER-SECOND TIME-SCALE-FLOOR 71 S" safe ns horizon floor differs" CHECK ;

: TB-PHASE-PAST80 ( -- ) 80 TB-B OTB-STATUS@ DROP ;
: TB-BIND-MISMATCH ( -- ) TB-O TB-T2 TB-P TB-B OTB-INIT ;
: TB-BIND-NULL ( -- ) TB-O TB-T 0 TB-B OTB-INIT ;
: TB-BIND-ALIAS ( -- ) TB-O TB-T TB-P TB-O OTB-INIT ;
: TB-NO-IRQ ( line now timer -- ) DROP 2DROP ;
: TB-BIND-OBSERVER ( -- ) 0 TB-B OTB-STATUS@ DROP ;
: TEST-TB-BIND-ORDER ( -- )
 TB-FRESH TB-SAVE ['] TB-BIND-MISMATCH CATCH -9150 S" timer must share bus FM context" CHECK TB-SAME
 ['] TB-BIND-NULL CATCH -9141 S" real phase provider mandatory" CHECK TB-SAME
 ['] TB-BIND-ALIAS CATCH -9150 S" binding cannot overlap source context" CHECK TB-SAME
 ['] TB-NO-IRQ TB-T OPT-IRQ-OBSERVER! TB-SAVE
 ['] TB-BIND-OBSERVER CATCH -9150 S" front CPU IRQ observer forbidden" CHECK TB-SAME
 0 TB-T OPT-IRQ-OBSERVER! TB-FRESH
 100 TB-P OPH-BEFORE TB-SAVE
 ['] TB-PHASE-PAST80 CATCH -9142 S" advanced phase source rejects past marker even if bus and timer lag" CHECK TB-SAME
 TIME-MAX TB-B OTB>GENERATION + ! TB-SAVE
 ['] TB-BAD-INIT CATCH -8840 S" generation does not wrap" CHECK TB-SAME
 0 TB-B OTB>GENERATION + ! ;

TEST-TB-COLD TEST-TB-BIND-ORDER TEST-TB-STATUS TEST-TB-PRESCALE TEST-TB-GPIO-THROW TEST-TB-WARM TEST-TB-REENTRY TEST-TB-RANGE TEST-TB-TIME-UNITS
TEST-END BYE
