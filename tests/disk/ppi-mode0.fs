INCLUDE ./../../src/ppi.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PPI ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /PPI ALLOT $5678 , GUARDED CELL+ CONSTANT PPI-A
CREATE PPI-B /PPI ALLOT CREATE SAVED /PPI ALLOT
CREATE CONFIGURATIONS
$80 , 255 , 255 , 255 , $81 , 255 , 255 , 240 ,
$82 , 255 , 0 , 255 , $83 , 255 , 0 , 240 ,
$88 , 255 , 255 , 15 , $89 , 255 , 255 , 0 ,
$8A , 255 , 0 , 15 , $8B , 255 , 0 , 0 ,
$90 , 0 , 255 , 255 , $91 , 0 , 255 , 240 ,
$92 , 0 , 0 , 255 , $93 , 0 , 0 , 240 ,
$98 , 0 , 255 , 15 , $99 , 0 , 255 , 0 ,
$9A , 0 , 0 , 15 , $9B , 0 , 0 , 0 ,
CREATE INPUTS $5A , $A5 , $96 ,
VARIABLE OBSERVATIONS VARIABLE OBSERVED-BYTE VARIABLE OBSERVED-MASK
VARIABLE OBSERVED-PORT VARIABLE OBSERVED-CONTEXT VARIABLE BAD-VALUE
: OBSERVE { value mask port context -- }
 value OBSERVED-BYTE ! mask OBSERVED-MASK ! port OBSERVED-PORT ! context OBSERVED-CONTEXT !
 1 OBSERVATIONS +! ;
: FRESH ( -- )
 PPI-A PPI-INIT PPI-B PPI-INIT ['] OBSERVE PPI-A PPI-OBSERVE! 0 OBSERVATIONS !
 3 0 DO INPUTS I CELLS + @ I PPI-A PPI-INPUT! LOOP ;
: SNAPSHOT! ( -- ) PPI-A SAVED /PPI MOVE ;
: UNCHANGED ( -- ) PPI-A /PPI SAVED /PPI COMPARE 0 S" rejected operation keeps full PPI context" CHECK ;
: CONFIG-CONTROL { n -- control } CONFIGURATIONS n 4 * CELLS + @ ;
: DRIVE-MASK { config port -- mask } CONFIGURATIONS config 4 * port 1+ + CELLS + @ ;
: EXPECT-READ { value config port -- byte }
 value config port DRIVE-MASK AND INPUTS port CELLS + @ config port DRIVE-MASK 255 XOR AND OR ;
\ Use locals for all three nested dimensions, not an implicit data-stack index.
: CHECK-CONFIG { config | mask expected latched -- }
 FRESH config CONFIG-CONTROL 3 PPI-A PPI-WRITE
 OBSERVATIONS @ 3 S" mode set publishes three outputs" CHECK
 3 0 DO
  config I DRIVE-MASK TO mask
  I PPI-A PPI-DRIVE-MASK mask S" sixteen direction combinations match table" CHECK
  256 0 DO
   I J PPI-A PPI-WRITE
   I config J EXPECT-READ TO expected
   J PPI-A PPI-READ expected S" mode0 read combines current input pins and output latch" CHECK
   J 2 = mask 0<> OR IF I ELSE 0 THEN TO latched
   J PPI-A PPI-OUTPUT@ latched S" input A B writes ignored but all C latch bits retained" CHECK
   J PPI-A PPI-DRIVE@ mask S" observer drive mask" CHECK
   latched mask AND mask 255 XOR OR S" undriven pins use explicit floating-high output policy" CHECK
  LOOP
 LOOP ;
: TEST-DIRECTIONS ( -- ) 16 0 DO I CHECK-CONFIG LOOP ;
: TEST-BSR ( -- )
 16 0 DO
  I { config -- } FRESH config CONFIG-CONTROL 3 PPI-A PPI-WRITE
  128 0 DO
   $55 2 PPI-A PPI-WRITE OBSERVATIONS @ { before -- }
   I 1 RSHIFT 7 AND 1 SWAP LSHIFT { bit -- }
   $55 bit INVERT AND I 1 AND IF bit OR THEN { expected -- }
   I 3 PPI-A PPI-WRITE
   2 PPI-A PPI-OUTPUT@ expected S" BSR changes just selected C latch bit, high bits ignored" CHECK
   PPI-A PPI-CONTROL@ config CONFIG-CONTROL S" BSR preserves mode and directions" CHECK
   2 PPI-A PPI-READ expected config 2 EXPECT-READ S" BSR read honors C input mask" CHECK
   OBSERVATIONS @ before 1+ S" BSR emits exactly one observer update" CHECK
  LOOP
 LOOP ;
: TEST-PINS-RESET ( -- )
 FRESH 0 PPI-A PPI-READ $5A S" initial mode reads A pins without latching" CHECK
 $33 0 PPI-A PPI-INPUT! 0 PPI-A PPI-READ $33 S" input changes visible immediately" CHECK
 $80 3 PPI-A PPI-WRITE $AA 0 PPI-A PPI-WRITE
 OBSERVED-CONTEXT @ PPI-A S" observer gets owning context" CHECK
 OBSERVED-BYTE @ $AA S" observer sees committed driven value" CHECK
 OBSERVED-MASK @ 255 S" observer receives explicit driven mask" CHECK
 OBSERVED-PORT @ 0 S" observer identifies port" CHECK
 $55 1 PPI-A PPI-WRITE $66 2 PPI-A PPI-WRITE PPI-A PPI-RESET
 PPI-A PPI-CONTROL@ $9B S" reset sets all ports input" CHECK
 3 PPI-A PPI-READ $9B S" control readback follows reference policy" CHECK
 3 0 DO I PPI-A PPI-OUTPUT@ 0 S" reset clears output latches" CHECK LOOP
 0 PPI-A PPI-INPUT@ $33 S" reset preserves externally driven input pins" CHECK
 OBSERVED-BYTE @ 255 S" reset observer sees high impedance policy" CHECK
 OBSERVED-MASK @ 0 S" reset output drive mask is empty" CHECK
 PPI-A PPI>OBSERVER + @ ['] OBSERVE S" reset preserves callback binding" CHECK ;
: UNSUPPORTED ( -- ) BAD-VALUE @ 3 PPI-A PPI-WRITE ;
: BAD-MODE ( -- ) 0 PPI-A PPI-MODE! ;
: BAD-READ ( -- ) 4 PPI-A PPI-READ DROP ;
: BAD-WRITE ( -- ) 0 -1 PPI-A PPI-WRITE ;
: BAD-PIN ( -- ) 0 3 PPI-A PPI-INPUT! ;
: NULL-INIT ( -- ) 0 PPI-INIT ;
: TEST-ERRORS ( -- )
 FRESH SNAPSHOT!
 256 128 DO I $64 AND IF
  I BAD-VALUE ! ['] UNSUPPORTED CATCH PPI-UNSUPPORTED-ERROR S" mode1/2 explicitly unsupported at this stage" CHECK UNCHANGED
 THEN LOOP
 ['] BAD-MODE CATCH PPI-ARGUMENT-ERROR S" low-level mode setter requires mode-set bit" CHECK UNCHANGED
 ['] BAD-READ CATCH PPI-ARGUMENT-ERROR S" register index four rejected" CHECK UNCHANGED
 ['] BAD-WRITE CATCH PPI-ARGUMENT-ERROR S" negative register rejected" CHECK UNCHANGED
 ['] BAD-PIN CATCH PPI-ARGUMENT-ERROR S" control register is not an external port" CHECK UNCHANGED
 ['] NULL-INIT CATCH PPI-STATE-ERROR S" null initialization rejected" CHECK UNCHANGED
 0 0 PPI-B PPI-INPUT! $80 3 PPI-B PPI-WRITE
 $AA 0 PPI-B PPI-WRITE UNCHANGED
 GUARDED @ $1234 S" context leading guard" CHECK
 GUARDED CELL+ /PPI + @ $5678 S" context trailing guard" CHECK ;
-7777 CONSTANT OBSERVER-ERROR
: THROWING-OBSERVER ( value mask port context -- ) 2DROP 2DROP OBSERVER-ERROR THROW ;
: REENTERING-OBSERVER ( value mask port context -- ) >R 2DROP DROP 0 0 R> PPI-WRITE ;
: REINITIALIZING-OBSERVER ( value mask port context -- ) >R 2DROP DROP R> PPI-INIT ;
: RENOTIFYING-OBSERVER ( value mask port context -- ) >R 2DROP DROP 0 R> PPI-NOTIFY ;
: WRITE-A ( -- ) $AA 0 PPI-A PPI-WRITE ;
: TEST-OBSERVER-ERRORS ( -- )
 FRESH $80 3 PPI-A PPI-WRITE ['] THROWING-OBSERVER PPI-A PPI-OBSERVE!
 ['] WRITE-A CATCH OBSERVER-ERROR S" observer error propagates" CHECK
 0 PPI-A PPI-OUTPUT@ $AA S" observer error does not roll back committed latch" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" observer guard clears on error" CHECK
 ['] REENTERING-OBSERVER PPI-A PPI-OBSERVE!
 ['] WRITE-A CATCH PPI-REENTRY-ERROR S" same-context observer mutation rejected" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" recursive error also clears guard" CHECK
 ['] REINITIALIZING-OBSERVER PPI-A PPI-OBSERVE!
 ['] WRITE-A CATCH PPI-REENTRY-ERROR S" observer cannot bypass guard through INIT" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" failed INIT attempt clears outer notification guard" CHECK
 PPI-A PPI>OBSERVER + @ ['] REINITIALIZING-OBSERVER S" rejected INIT preserves callback binding" CHECK
 0 PPI-A PPI-INPUT@ $5A S" rejected INIT preserves external pins" CHECK
 ['] RENOTIFYING-OBSERVER PPI-A PPI-OBSERVE!
 ['] WRITE-A CATCH PPI-REENTRY-ERROR S" observer cannot recursively invoke notification" CHECK
 PPI-A PPI>NOTIFYING + @ 0 S" recursive notification error clears outer guard" CHECK
 0 PPI-A PPI-OBSERVE! $55 0 PPI-A PPI-WRITE
 0 PPI-A PPI-READ $55 S" valid transaction works after observer errors" CHECK ;
TEST-DIRECTIONS TEST-BSR TEST-PINS-RESET TEST-ERRORS TEST-OBSERVER-ERRORS
TEST-END BYE
