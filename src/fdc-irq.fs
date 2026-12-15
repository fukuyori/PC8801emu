\ Independently written MIT state model; source facts: docs/FDC_RESET_IRQ.md.
\ Fixed MAME 922fe7634458e210f17941c021cf597fa391323e (Olivier Galibert,
\ BSD-3-Clause) is a behavioral reference, not imported code.
[UNDEFINED] PC88-FDC [IF] INCLUDE ./fdc.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FDC-IRQ
ALSO PC88-FDC ALSO PC88-FDC-IRQ DEFINITIONS
-9205 CONSTANT FDC-IRQ-STATE-ERROR
-9206 CONSTANT FDC-IRQ-ARGUMENT-ERROR
-9207 CONSTANT FDC-IRQ-TIME-ERROR
-9208 CONSTANT FDC-IRQ-REENTRY-ERROR
-9209 CONSTANT FDC-IRQ-RESET-ERROR
$765A12 CONSTANT FDC-IRQ-MAGIC
$7FFFFFFFFFFFFFFF CONSTANT FDC-IRQ-TIME-MAX
0 CONSTANT FDC-REASON-READY
1 CONSTANT FDC-REASON-SEEK
0 CONSTANT FIRQ>MARK
1 CELLS CONSTANT FIRQ>CORE
2 CELLS CONSTANT FIRQ>NOW
3 CELLS CONSTANT FIRQ>NEXT
4 CELLS CONSTANT FIRQ>HELD
5 CELLS CONSTANT FIRQ>READY
6 CELLS CONSTANT FIRQ>LAST
7 CELLS CONSTANT FIRQ>SERVICE
8 CELLS CONSTANT FIRQ>LINE
9 CELLS CONSTANT FIRQ>OBSERVER
10 CELLS CONSTANT FIRQ>GUARD
11 CELLS CONSTANT FIRQ>PENDING
12 CELLS CONSTANT FIRQ>ST0
16 CELLS CONSTANT FIRQ>PCN
20 CELLS CONSTANT FIRQ>KIND
24 CELLS CONSTANT /FDC-IRQ
: FDC-IRQ-CHECK ( irq -- irq )
 DUP 0= IF FDC-IRQ-STATE-ERROR THROW THEN
 DUP FIRQ>MARK + @ FDC-IRQ-MAGIC <> IF FDC-IRQ-STATE-ERROR THROW THEN
 DUP FIRQ>CORE + @ FDC-CHECK DROP ;
: (FIRQ-MUTATE) ( irq -- )
 FDC-IRQ-CHECK FIRQ>GUARD + @ IF FDC-IRQ-REENTRY-ERROR THROW THEN ;
: (FIRQ-TIME) { now irq -- }
 irq (FIRQ-MUTATE) now 0< now irq FIRQ>NOW + @ < OR IF FDC-IRQ-TIME-ERROR THROW THEN ;
: (FIRQ-UNIT) ( unit -- ) 0 4 WITHIN 0= IF FDC-IRQ-ARGUMENT-ERROR THROW THEN ;
: FDC-IRQ-LEVEL@ ( irq -- flag ) FDC-IRQ-CHECK FIRQ>LINE + @ ;
: FDC-IRQ-PENDING@ ( irq -- mask ) FDC-IRQ-CHECK FIRQ>PENDING + @ ;
: FDC-IRQ-NOW@ ( irq -- ns ) FDC-IRQ-CHECK FIRQ>NOW + @ ;
: FDC-IRQ-NEXT@ ( irq -- ns-or-minus1 ) FDC-IRQ-CHECK FIRQ>NEXT + @ ;
: FDC-IRQ-PCN@ { unit irq -- byte }
 irq FDC-IRQ-CHECK DROP unit (FIRQ-UNIT) irq FIRQ>PCN + unit CELLS + @ ;
: FDC-IRQ-FIRST { irq -- unit-or-minus1 }
 irq FDC-IRQ-CHECK DROP
 4 0 DO irq FIRQ>PENDING + @ 1 I LSHIFT AND IF I UNLOOP EXIT THEN LOOP -1 ;
: FDC-IRQ-CONSUME { unit irq -- }
 irq (FIRQ-MUTATE) unit (FIRQ-UNIT)
 irq FIRQ>PENDING + @ 1 unit LSHIFT AND 0= IF FDC-IRQ-STATE-ERROR THROW THEN
 irq FIRQ>PENDING + @ 1 unit LSHIFT INVERT AND irq FIRQ>PENDING + ! ;
: FDC-IRQ-REASON@ { unit irq -- st0 pcn kind filled }
 irq FDC-IRQ-CHECK DROP unit (FIRQ-UNIT)
 irq FIRQ>ST0 + unit CELLS + @ unit irq FDC-IRQ-PCN@
 irq FIRQ>KIND + unit CELLS + @ irq FIRQ>PENDING + @ 1 unit LSHIFT AND 0<> ;
: (FIRQ-LINE) { at irq | core level xt error -- }
 irq FIRQ>CORE + @ TO core
 irq FIRQ>SERVICE + @ core FDC-SPECIFY-RAW@ 1 AND core FDC>TRANSFER-REQUEST + @ AND OR
 0<> irq FIRQ>HELD + @ 0= AND 1 AND TO level
 level irq FIRQ>LINE + @ = IF EXIT THEN
 level irq FIRQ>LINE + ! irq FIRQ>OBSERVER + @ TO xt xt 0= IF EXIT THEN
 TRUE irq FIRQ>GUARD + ! level at irq xt CATCH DUP IF >R DROP 2DROP R> THEN TO error
 FALSE irq FIRQ>GUARD + ! error THROW ;
: FDC-IRQ-SYNC { irq -- }
 irq (FIRQ-MUTATE) irq FIRQ>NOW + @ irq (FIRQ-LINE) ;
: FDC-IRQ-OBSERVE! { xt irq -- }
 irq (FIRQ-MUTATE) xt irq FIRQ>OBSERVER + ! ;
: FDC-IRQ-INIT { core irq -- }
 irq 0= IF FDC-IRQ-STATE-ERROR THROW THEN core FDC-CHECK DROP
 \ Compare unsigned distances instead of computing potentially wrapping ends.
 irq core U< IF core irq - /FDC-IRQ U< ELSE irq core - /FDC U< THEN
 IF FDC-IRQ-ARGUMENT-ERROR THROW THEN
 irq FIRQ>MARK + @ FDC-IRQ-MAGIC = IF irq (FIRQ-MUTATE) THEN
 core FDC-PHASE@ FDC-PHASE-RESET = IF FDC-IRQ-RESET-ERROR THROW THEN
 irq /FDC-IRQ ERASE FDC-IRQ-MAGIC irq FIRQ>MARK + ! core irq FIRQ>CORE + !
 -1 irq FIRQ>NEXT + ! ;
: (FIRQ-RECORD) { st0 pcn kind unit irq -- }
 st0 irq FIRQ>ST0 + unit CELLS + ! pcn irq FIRQ>PCN + unit CELLS + !
 kind irq FIRQ>KIND + unit CELLS + !
 irq FIRQ>PENDING + @ 1 unit LSHIFT OR irq FIRQ>PENDING + !
 1 irq FIRQ>SERVICE + ! ;
: (FIRQ-POLL) { at irq | mask changed -- }
 irq FIRQ>READY + @ TO mask mask irq FIRQ>LAST + @ XOR TO changed
 mask irq FIRQ>LAST + !
 4 0 DO
  changed 1 I LSHIFT AND irq FIRQ>PENDING + @ 1 I LSHIFT AND 0= AND IF
   $C0 I OR mask 1 I LSHIFT AND 0= IF 8 OR THEN
   I irq FDC-IRQ-PCN@ FDC-REASON-READY I irq (FIRQ-RECORD)
  THEN
 LOOP at irq (FIRQ-LINE) ;
: FDC-IRQ-ADVANCE { now irq | next core steps remaining -- }
 now irq (FIRQ-TIME) irq FIRQ>NEXT + @ TO next
 next 0>= next now <= AND IF
  \ Commit the next cursor before notifying: a throwing observer cannot replay it.
  next irq FIRQ>NOW + !
  next FDC-IRQ-TIME-MAX 1024000 - > IF -1 ELSE next 1024000 + THEN irq FIRQ>NEXT + !
  irq FIRQ>CORE + @ TO core
  core FDC-PHASE@ FDC-PHASE-COMMAND = core FDC>COMMAND-POS + @ 0= AND IF next irq (FIRQ-POLL) THEN
  irq FIRQ>NEXT + @ TO next
  next 0>= next now <= AND IF
   now next - 1024000 / 1+ TO steps
   FDC-IRQ-TIME-MAX next - 1024000 / TO remaining
   steps remaining > IF -1 ELSE next steps 1024000 * + THEN irq FIRQ>NEXT + !
  THEN
 THEN now irq FIRQ>NOW + ! ;
: FDC-IRQ-READY! { mask now irq -- }
 now irq (FIRQ-TIME) mask 0 16 WITHIN 0= IF FDC-IRQ-ARGUMENT-ERROR THROW THEN
 now irq FDC-IRQ-ADVANCE mask irq FIRQ>READY + ! ;
: FDC-IRQ-SERVICE! { flag now irq -- }
 now irq (FIRQ-TIME) now irq FDC-IRQ-ADVANCE
 flag 0<> 1 AND irq FIRQ>SERVICE + ! now irq (FIRQ-LINE) ;
: FDC-IRQ-POST! { st0 pcn kind unit now irq -- }
 now irq (FIRQ-TIME) unit (FIRQ-UNIT)
 st0 0 256 WITHIN pcn 0 256 WITHIN AND kind 0 2 WITHIN AND
 st0 3 AND unit = AND 0= IF FDC-IRQ-ARGUMENT-ERROR THROW THEN
 irq FIRQ>HELD + @ IF FDC-IRQ-RESET-ERROR THROW THEN
 now irq FDC-IRQ-ADVANCE
 kind FDC-REASON-SEEK = irq FIRQ>PENDING + @ 1 unit LSHIFT AND 0= OR IF
  st0 pcn kind unit irq (FIRQ-RECORD)
 THEN now irq (FIRQ-LINE) ;
: FDC-IRQ-RESET! { asserted now irq | core held -- }
 now irq (FIRQ-TIME) irq FIRQ>CORE + @ TO core core FDC-MUTATE-CHECK
 asserted 0<> 1 AND TO held now irq FDC-IRQ-ADVANCE
 held irq FIRQ>HELD + @ = IF EXIT THEN held irq FIRQ>HELD + !
 held IF
  core FDC-FRONTEND-RESET FDC-PHASE-RESET core FDC>PHASE + !
  0 core FDC>DRIVE-BUSY + ! 0 irq FIRQ>PENDING + !
  0 irq FIRQ>LAST + ! 0 irq FIRQ>SERVICE + ! -1 irq FIRQ>NEXT + !
  irq FIRQ>ST0 + 4 CELLS ERASE irq FIRQ>KIND + 4 CELLS ERASE
 ELSE
  core FDC-FRONTEND-RESET
  now FDC-IRQ-TIME-MAX 100000 - > IF -1 ELSE now 100000 + THEN irq FIRQ>NEXT + !
 THEN now irq (FIRQ-LINE) ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
