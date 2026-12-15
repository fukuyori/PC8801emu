\ OPN front-side timed bus. Independent MIT glue; see OPN_TIMED_BUS.md.
[UNDEFINED] PC88-OPN [IF] INCLUDE ./opn-io.fs [THEN]
[UNDEFINED] PC88-OPN-TIMER [IF] INCLUDE ./opn-timer.fs [THEN]
[UNDEFINED] PC88-OPN-PHASE [IF] INCLUDE ./opn-phase.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN-TIMED-BUS
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE ALSO PC88-OPN-TIMED-BUS DEFINITIONS
-9150 CONSTANT OTB-STATE-ERROR
-9151 CONSTANT OTB-REENTRY-ERROR
0 CONSTANT OTB>MARK
1 CELLS CONSTANT OTB>OPN
2 CELLS CONSTANT OTB>TIMER
3 CELLS CONSTANT OTB>PHASE
4 CELLS CONSTANT OTB>GUARD
5 CELLS CONSTANT OTB>GENERATION
6 CELLS CONSTANT OTB>WORK
OTB>WORK /OPH + CONSTANT /OTB
: OTB-OVERLAP? { a na b nb -- flag } a b nb + U< b a na + U< AND ;
: OTB-COMPONENTS { opn timer phase | fm scale -- }
 opn OPN-CHECK DROP timer OPT-CHECK DROP phase OPH-CHECK DROP
 timer OPT>FM + @ TO fm opn OPN>FM + @ fm <> IF OTB-STATE-ERROR THROW THEN
 timer OPT>IRQ-XT + @ timer OPT>GUARD + @ OR IF OTB-STATE-ERROR THROW THEN
 opn OPN-PRESCALE@ TO scale
 scale timer OPT-SCALE@ <> scale phase OPH-SCALE@ <> OR IF OTB-STATE-ERROR THROW THEN
 phase OPH-TICKS@ timer OPT-LAST-FM-TICKS@ < IF OTB-STATE-ERROR THROW THEN
 opn /OPN timer /OPT OTB-OVERLAP? opn /OPN phase /OPH OTB-OVERLAP? OR
 timer /OPT phase /OPH OTB-OVERLAP? OR opn /OPN fm /FM OTB-OVERLAP? OR
 timer /OPT fm /FM OTB-OVERLAP? OR phase /OPH fm /FM OTB-OVERLAP? OR
 IF OTB-STATE-ERROR THROW THEN ;
: OTB-CHECK { bus -- bus }
 bus 0= IF OTB-STATE-ERROR THROW THEN
 bus OTB>MARK + @ bus <> IF OTB-STATE-ERROR THROW THEN
 bus OTB>OPN + @ bus OTB>TIMER + @ bus OTB>PHASE + @ OTB-COMPONENTS bus ;
: OTB-MUTABLE ( bus -- bus )
 OTB-CHECK DUP OTB>GUARD + @ IF OTB-REENTRY-ERROR THROW THEN ;
: OTB-OPN@ ( bus -- opn ) OTB-CHECK OTB>OPN + @ ;
: OTB-TIMER@ ( bus -- timer ) OTB-CHECK OTB>TIMER + @ ;
: OTB-PHASE@ ( bus -- phase ) OTB-CHECK OTB>PHASE + @ ;
: OTB-GENERATION@ ( bus -- epoch ) OTB-CHECK OTB>GENERATION + @ ;
: OTB-INIT { opn timer phase bus | generation fm -- }
 bus 0= IF OTB-STATE-ERROR THROW THEN 0 TO generation
 bus OTB>MARK + @ bus = IF
  bus OTB>GUARD + @ IF OTB-REENTRY-ERROR THROW THEN
  bus OTB>GENERATION + @ DUP 0< OVER TIME-MAX = OR IF DROP TIME-RANGE-ERROR THROW THEN 1+ TO generation
 THEN
 opn timer phase OTB-COMPONENTS opn OPN>FM + @ TO fm
 opn OPN>NOW + @ timer OPT-NOW@ <> timer OPT-NOW@ phase OPH-NOW@ <> OR
 phase OPH-NOW@ phase OPH-NEXT-SAMPLE@ 4 - <= OR IF OTB-STATE-ERROR THROW THEN
 bus /OTB opn /OPN OTB-OVERLAP? bus /OTB timer /OPT OTB-OVERLAP? OR
 bus /OTB phase /OPH OTB-OVERLAP? OR bus /OTB fm /FM OTB-OVERLAP? OR
 IF OTB-STATE-ERROR THROW THEN
 bus /OTB ERASE bus bus OTB>MARK + ! opn bus OTB>OPN + !
 timer bus OTB>TIMER + ! phase bus OTB>PHASE + ! generation bus OTB>GENERATION + ! ;
: OTB-INPUTS! { port-a port-b bus -- }
 bus OTB-MUTABLE DROP port-a port-b bus OTB>OPN + @ OPN-INPUTS! ;
: OTB-OUTPUTS! { port-a port-b bus -- }
 bus OTB-MUTABLE DROP port-a port-b bus OTB>OPN + @ OPN-OUTPUTS! ;
: OTB-PROTECT { arguments xt bus | error -- }
 1 bus OTB>GUARD + ! xt CATCH TO error
 0 bus OTB>GUARD + ! bus OTB>WORK + /OPH ERASE
 error IF arguments 0 DO DROP LOOP error THROW THEN ;
: OTB-PREPARE { now bus | opn timer phase work error -- }
 bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 now opn OPN-TIME-CHECK now timer OPT-TIME-CHECK
 bus OTB>WORK + TO work phase work /OPH MOVE work work OPH>MARK + !
 now work OPH-BEFORE
 now timer ['] OPT-ADVANCE CATCH TO error
 error IF 2DROP THEN
 timer OPT-STATUS@ opn OPN-STATUS-FLAGS!
 error IF error THROW THEN
 work CELL+ phase CELL+ /OPH CELL- MOVE ;
: OTB-ADVANCE-BODY { now bus | opn -- }
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn now opn OPN>NOW + ! ;
: OTB-ADDRESS-BODY { value now bus | opn timer phase scale -- }
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 value now opn OPN-ADDRESS! opn OPN-PRESCALE@ TO scale
 scale now timer OPT-SCALE! scale now phase OPH-SCALE! ;
: OTB-STATUS-BODY { now bus -- byte }
 now bus OTB-PREPARE now bus OTB>OPN + @ OPN-STATUS@ ;
: OTB-DATA-READ-BODY { now bus -- byte }
 now bus OTB-PREPARE now bus OTB>OPN + @ OPN-DATA@ ;
: OTB-DATA-WRITE-BODY { value now bus | opn timer phase reg deadline callback -- }
 bus OTB>OPN + @ TO opn now opn OPN-DATA-DEADLINE TO deadline value 255 AND TO value
 now bus OTB-PREPARE bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 opn OPN-ADDRESS@ TO reg 0 TO callback
 reg 36 40 WITHIN IF value reg now phase OPH-TICKS@ timer OPT-WRITE
 ELSE value reg opn OPN-DATA-APPLY TO callback THEN
 now deadline opn OPN-DATA-FINISH timer OPT-STATUS@ opn OPN-STATUS-FLAGS!
 callback IF value now opn callback EXECUTE THEN ;
: OTB-WARM-BODY { now bus | opn timer -- }
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer
 now timer OPT-WARM-RESET opn OPN-BUS-WARM-RESET now opn OPN>NOW + ! ;
: OTB-ADVANCE { now bus -- }
 bus OTB-MUTABLE DROP now bus 2 ['] OTB-ADVANCE-BODY bus OTB-PROTECT ;
: OTB-ADDRESS! { value now bus -- }
 bus OTB-MUTABLE DROP value now bus 3 ['] OTB-ADDRESS-BODY bus OTB-PROTECT ;
: OTB-DATA! { value now bus -- }
 bus OTB-MUTABLE DROP value now bus 3 ['] OTB-DATA-WRITE-BODY bus OTB-PROTECT ;
: OTB-DATA@ { now bus -- byte }
 bus OTB-MUTABLE DROP now bus 2 ['] OTB-DATA-READ-BODY bus OTB-PROTECT ;
: OTB-STATUS@ { now bus -- byte }
 bus OTB-MUTABLE DROP now bus 2 ['] OTB-STATUS-BODY bus OTB-PROTECT ;
: OTB-WARM-RESET { now bus -- }
 bus OTB-MUTABLE DROP now bus 2 ['] OTB-WARM-BODY bus OTB-PROTECT ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
