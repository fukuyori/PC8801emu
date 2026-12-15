\ OPN front-side timed bus. Independent MIT glue; see OPN_TIMED_BUS.md.
[UNDEFINED] PC88-OPN [IF] INCLUDE ./opn-io.fs [THEN]
[UNDEFINED] PC88-OPN-TIMER [IF] INCLUDE ./opn-timer.fs [THEN]
[UNDEFINED] PC88-OPN-PHASE [IF] INCLUDE ./opn-phase.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN-TIMED-BUS
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE ALSO PC88-OPN-TIMED-BUS DEFINITIONS
-9150 CONSTANT OTB-STATE-ERROR
-9151 CONSTANT OTB-REENTRY-ERROR
-9152 CONSTANT OTB-POISON-ERROR
-9153 CONSTANT OTB-HOOK-ARGUMENT-ERROR
-9154 CONSTANT OTB-HOOK-CONTRACT-ERROR
0 CONSTANT OTB>MARK
1 CELLS CONSTANT OTB>OPN
2 CELLS CONSTANT OTB>TIMER
3 CELLS CONSTANT OTB>PHASE
4 CELLS CONSTANT OTB>GUARD
5 CELLS CONSTANT OTB>GENERATION
6 CELLS CONSTANT OTB>JOWNER
7 CELLS CONSTANT OTB>JRESERVE
8 CELLS CONSTANT OTB>JPUBLISH
9 CELLS CONSTANT OTB>JABORT
10 CELLS CONSTANT OTB>JPHASE
11 CELLS CONSTANT OTB>JTOKEN
12 CELLS CONSTANT OTB>JOPERATION
13 CELLS CONSTANT OTB>JVALUE
14 CELLS CONSTANT OTB>JADDRESS
15 CELLS CONSTANT OTB>JCLOCK
16 CELLS CONSTANT OTB>POISON
17 CELLS CONSTANT OTB>ERROR
18 CELLS CONSTANT OTB>WORK
0 CONSTANT OTB-J-IDLE
1 CONSTANT OTB-J-RESERVING
2 CONSTANT OTB-J-RESERVED
3 CONSTANT OTB-J-RAW-STARTED
4 CONSTANT OTB-J-PUBLISHED
1 CONSTANT OTB-J-ADDRESS
2 CONSTANT OTB-J-DATA
3 CONSTANT OTB-J-WARM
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
: OTB-IDENTITY { bus -- bus }
 bus 0= IF OTB-STATE-ERROR THROW THEN
 bus OTB>MARK + @ bus <> IF OTB-STATE-ERROR THROW THEN
 bus ;
: OTB-CHECK { bus -- bus }
 bus OTB-IDENTITY DROP
 bus OTB>OPN + @ bus OTB>TIMER + @ bus OTB>PHASE + @ OTB-COMPONENTS bus ;
: OTB-MUTABLE ( bus -- bus )
 OTB-IDENTITY DUP OTB>GUARD + @ IF OTB-REENTRY-ERROR THROW THEN
 DUP OTB>POISON + @ IF OTB-POISON-ERROR THROW THEN OTB-CHECK ;
: OTB-OPN@ ( bus -- opn ) OTB-CHECK OTB>OPN + @ ;
: OTB-TIMER@ ( bus -- timer ) OTB-CHECK OTB>TIMER + @ ;
: OTB-PHASE@ ( bus -- phase ) OTB-CHECK OTB>PHASE + @ ;
: OTB-GENERATION@ ( bus -- epoch ) OTB-CHECK OTB>GENERATION + @ ;
: OTB-JOURNAL-OWNER@ ( bus -- owner ) OTB-IDENTITY OTB>JOWNER + @ ;
: OTB-JOURNAL-PHASE@ ( bus -- phase ) OTB-IDENTITY OTB>JPHASE + @ ;
: OTB-JOURNAL-TOKEN@ ( bus -- token ) OTB-IDENTITY OTB>JTOKEN + @ ;
: OTB-JOURNAL-OPERATION@ ( bus -- op ) OTB-IDENTITY OTB>JOPERATION + @ ;
: OTB-JOURNAL-VALUE@ ( bus -- value ) OTB-IDENTITY OTB>JVALUE + @ ;
: OTB-JOURNAL-ADDRESS@ ( bus -- address ) OTB-IDENTITY OTB>JADDRESS + @ ;
: OTB-JOURNAL-CLOCK@ ( bus -- clock ) OTB-IDENTITY OTB>JCLOCK + @ ;
: OTB-POISONED? ( bus -- flag ) OTB-IDENTITY OTB>POISON + @ 0<> ;
: OTB-ERROR@ ( bus -- error ) OTB-IDENTITY OTB>ERROR + @ ;
: OTB-JOURNAL! { owner reserve publish abort bus -- }
 bus OTB-MUTABLE DROP
 owner reserve OR publish OR abort OR IF
  owner 0= reserve 0= OR publish 0= OR abort 0= OR IF OTB-HOOK-ARGUMENT-ERROR THROW THEN
 THEN
 bus OTB>JOWNER + @ IF
  owner bus OTB>JOWNER + @ <> reserve bus OTB>JRESERVE + @ <> OR
  publish bus OTB>JPUBLISH + @ <> OR abort bus OTB>JABORT + @ <> OR
  IF OTB-HOOK-ARGUMENT-ERROR THROW THEN
 THEN
 owner bus OTB>JOWNER + ! reserve bus OTB>JRESERVE + !
 publish bus OTB>JPUBLISH + ! abort bus OTB>JABORT + ! ;
: OTB-J-CLEAR ( bus -- ) OTB>JPHASE + 6 CELLS ERASE ;
: OTB-J-POISON { error bus -- }
 TRUE bus OTB>POISON + ! error bus OTB>ERROR + ! ;
: OTB-J-RESERVE { operation value now bus | token error -- }
 bus OTB>JOWNER + @ 0= IF EXIT THEN
 operation bus OTB>JOPERATION + ! value 255 AND bus OTB>JVALUE + !
 operation OTB-J-DATA = IF bus OTB>OPN + @ OPN-ADDRESS@ ELSE 0 THEN bus OTB>JADDRESS + !
 now bus OTB>JCLOCK + ! OTB-J-RESERVING bus OTB>JPHASE + !
 bus bus OTB>JRESERVE + @ EXECUTE TO error TO token
 token bus OTB>JTOKEN + !
 error IF
  token IF OTB-HOOK-CONTRACT-ERROR THROW THEN
  bus OTB-J-CLEAR error THROW
 THEN
 token 0= IF OTB-HOOK-CONTRACT-ERROR THROW THEN
 OTB-J-RESERVED bus OTB>JPHASE + ! ;
: OTB-J-START { bus -- }
 bus OTB>JOWNER + @ IF OTB-J-RAW-STARTED bus OTB>JPHASE + ! THEN ;
: OTB-J-PUBLISH { bus -- }
 bus OTB>JOWNER + @ IF
  bus bus OTB>JPUBLISH + @ EXECUTE OTB-J-PUBLISHED bus OTB>JPHASE + !
 THEN ;
: OTB-J-FAIL { error bus | phase abort-error -- }
 bus OTB>JOWNER + @ 0= IF EXIT THEN
 bus OTB>JPHASE + @ TO phase
 phase OTB-J-RESERVED = IF
  bus bus OTB>JABORT + @ CATCH DUP IF >R DROP R> THEN TO abort-error
  abort-error IF error bus OTB-J-POISON ELSE bus OTB-J-CLEAR THEN EXIT
 THEN
 phase OTB-J-IDLE <> IF error bus OTB-J-POISON THEN ;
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
 error IF error bus OTB-J-FAIL ELSE bus OTB-J-CLEAR THEN
 0 bus OTB>GUARD + ! bus OTB>WORK + /OPH ERASE
 error IF arguments 0 DO DROP LOOP error THROW THEN ;
: OTB-PLAN { now bus | opn timer phase work -- }
 bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 now opn OPN-TIME-CHECK now timer OPT-TIME-CHECK
 bus OTB>WORK + TO work phase work /OPH MOVE work work OPH>MARK + !
 now work OPH-BEFORE ;
: OTB-PREPARE { now bus | opn timer phase work error -- }
 now bus OTB-PLAN
 bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 bus OTB>WORK + TO work
 now timer ['] OPT-ADVANCE CATCH TO error
 error IF 2DROP THEN
 timer OPT-STATUS@ opn OPN-STATUS-FLAGS!
 error IF error THROW THEN
 work CELL+ phase CELL+ /OPH CELL- MOVE ;
: OTB-ADVANCE-BODY { now bus | opn -- }
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn now opn OPN>NOW + ! ;
: OTB-ADDRESS-BODY { value now bus | opn timer phase scale -- }
 now bus OTB-PLAN OTB-J-ADDRESS value now bus OTB-J-RESERVE
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 bus OTB-J-START value now opn OPN-ADDRESS! opn OPN-PRESCALE@ TO scale
 scale now timer OPT-SCALE! scale now phase OPH-SCALE! bus OTB-J-PUBLISH ;
: OTB-STATUS-BODY { now bus -- byte }
 now bus OTB-PREPARE now bus OTB>OPN + @ OPN-STATUS@ ;
: OTB-DATA-READ-BODY { now bus -- byte }
 now bus OTB-PREPARE now bus OTB>OPN + @ OPN-DATA@ ;
: OTB-DATA-WRITE-BODY { value now bus | opn timer phase reg deadline callback -- }
 bus OTB>OPN + @ TO opn now opn OPN-DATA-DEADLINE TO deadline value 255 AND TO value
 now bus OTB-PLAN OTB-J-DATA value now bus OTB-J-RESERVE
 now bus OTB-PREPARE bus OTB>TIMER + @ TO timer bus OTB>PHASE + @ TO phase
 opn OPN-ADDRESS@ TO reg 0 TO callback bus OTB-J-START
 reg 36 40 WITHIN IF value reg now phase OPH-TICKS@ timer OPT-WRITE
 ELSE value reg opn OPN-DATA-APPLY TO callback THEN
 now deadline opn OPN-DATA-FINISH timer OPT-STATUS@ opn OPN-STATUS-FLAGS! bus OTB-J-PUBLISH
 callback IF value now opn callback EXECUTE THEN ;
: OTB-WARM-BODY { now bus | opn timer -- }
 now bus OTB-PLAN OTB-J-WARM 0 now bus OTB-J-RESERVE
 now bus OTB-PREPARE bus OTB>OPN + @ TO opn bus OTB>TIMER + @ TO timer
 bus OTB-J-START now timer OPT-WARM-RESET opn OPN-BUS-WARM-RESET now opn OPN>NOW + ! bus OTB-J-PUBLISH ;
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
