\ OPN reservation owner. Independent MIT glue; see docs/audio/OPN_DRIVER.md.
BASE @ GET-CURRENT GET-ORDER
[UNDEFINED] PC88-OPN-CONTROL [IF] INCLUDE ./opn-control.fs [THEN]
ONLY FORTH DEFINITIONS DECIMAL
VOCABULARY PC88-OPN-DRIVER
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED
ALSO PC88-FM ALSO PC88-OPN ALSO PC88-OPN-TIMER ALSO PC88-OPN-PHASE
ALSO PC88-OPN-TIMED-BUS ALSO PC88-OPN-BACKEND ALSO PC88-OPN-CONTROL ALSO PC88-OPN-DRIVER DEFINITIONS
-9320 CONSTANT OD-STATE-ERROR
-9321 CONSTANT OD-ARGUMENT-ERROR
-9322 CONSTANT OD-IDENTITY-ERROR
-9323 CONSTANT OD-REENTRY-ERROR
-9324 CONSTANT OD-PROOF-ERROR
-9329 CONSTANT OD-NOT-CONNECTED-ERROR
0 CONSTANT OD>MARK
1 CELLS CONSTANT OD>CONTROL
2 CELLS CONSTANT OD>BACKEND
3 CELLS CONSTANT OD>GENERATION
4 CELLS CONSTANT OD>OCGEN
5 CELLS CONSTANT OD>EPOCH
6 CELLS CONSTANT OD>BKGEN
7 CELLS CONSTANT OD>READY
8 CELLS CONSTANT OD>GUARD
9 CELLS CONSTANT OD>POISON
10 CELLS CONSTANT OD>ERROR
11 CELLS CONSTANT OD>ERROR-CLOCK
12 CELLS CONSTANT OD>ERROR-ID
13 CELLS CONSTANT OD>TIMER
14 CELLS CONSTANT OD>NATIVE
15 CELLS CONSTANT OD>TGEN
16 CELLS CONSTANT OD>NGEN
17 CELLS CONSTANT OD>PLAN-TIMER
18 CELLS CONSTANT OD>PLAN-NATIVE
19 CELLS CONSTANT OD>PLAN-FLAGS
20 CELLS CONSTANT OD>PLAN-ADDS
21 CELLS CONSTANT OD>POP-BANK
23 CELLS CONSTANT OD>LINK
VARIABLE OD-REGISTRY 0 OD-REGISTRY !
24 CELLS CONSTANT OD>IRQ-STATE
25 CELLS CONSTANT OD>IRQ-XT
26 CELLS CONSTANT OD>IRQ-AT
27 CELLS CONSTANT OD>SCRATCH
OD>SCRATCH /OPH + CONSTANT OD>BANKS
12 CELLS CONSTANT /OD-PAYLOAD
OD>BANKS 4 /OD-PAYLOAD * + CONSTANT /OD
0 CONSTANT ODP>OWNER
1 CELLS CONSTANT ODP>GENERATION
2 CELLS CONSTANT ODP>OCGEN
3 CELLS CONSTANT ODP>EPOCH
4 CELLS CONSTANT ODP>BKGEN
5 CELLS CONSTANT ODP>KIND
6 CELLS CONSTANT ODP>PENDING-GEN
7 CELLS CONSTANT ODP>CLOCK
8 CELLS CONSTANT ODP>STAMP
9 CELLS CONSTANT ODP>ID
10 CELLS CONSTANT ODP>STATE
11 CELLS CONSTANT ODP>INDEX
: OD-CHECK ( od -- od ) DUP 0= IF OD-STATE-ERROR THROW THEN
 DUP OD>MARK + @ OVER <> IF OD-STATE-ERROR THROW THEN ;
: OD-BACKEND@ ( od -- ob ) OD-CHECK OD>BACKEND + @ ;
: OD-DAC@ ( od -- dac ) OD-BACKEND@ OB-DAC@ ;
: OD-POISONED? ( od -- flag ) OD-CHECK OD>POISON + @ 0<> ;
: OD-ERROR@ ( od -- error ) OD-CHECK OD>ERROR + @ ;
: OD-ERROR-CLOCK@ ( od -- clock ) OD-CHECK OD>ERROR-CLOCK + @ ;
: OD-ERROR-ID@ ( od -- id ) OD-CHECK OD>ERROR-ID + @ ;
: OD-SOURCE { od | control backend -- }
 od OD-CHECK DROP od OD>CONTROL + @ TO control od OD-BACKEND@ TO backend
 control OC-CHECK DROP control OC-SOURCE-CHECK backend OB-MUTABLE
 control OC-ATTACHED? 0= control OC-BACKEND@ backend <> OR
 control OC-GENERATION@ od OD>OCGEN + @ <> OR
 backend OB-EPOCH@ od OD>EPOCH + @ <> OR backend OB-GENERATION@ od OD>BKGEN + @ <> OR
 IF OD-IDENTITY-ERROR THROW THEN ;
: OD-IDLE { od -- } SCHED-IDLE od OD-CHECK DROP
 od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN ;
: OD-OVERLAP { address length od -- }
 od /OD address length OB-OVERLAP? IF OD-ARGUMENT-ERROR THROW THEN ;
: OD-COLD { control | backend -- }
 control OC-SOURCE-CHECK control OC-ATTACHED? 0= control OC-USED OR control OC-SEQUENCE@ OR
 SCHED-READY @ 0= OR SCHED-NOW @ OR IF OD-STATE-ERROR THROW THEN
 SCHED-TIMES OR IF OD-STATE-ERROR THROW THEN
 control OC-BACKEND@ DUP OB-SEQUENCE@ SWAP OB-NOW@ OR IF OD-STATE-ERROR THROW THEN
 control OC-BACKEND@ TO backend backend OB-OPN@ backend OB-TIMER@ backend OB-PHASE@ backend OB-FM@ OC-COLD-COMPONENTS ;
: OD-REGISTERED? { od | cursor -- flag }
 OD-REGISTRY @ TO cursor BEGIN cursor WHILE cursor od = IF TRUE EXIT THEN cursor OD>LINK + @ TO cursor REPEAT FALSE ;
: OD-UNREGISTER { od | link cursor -- }
 OD-REGISTRY TO link BEGIN link @ TO cursor cursor WHILE
 cursor od = IF cursor OD>LINK + @ link ! 0 od OD>LINK + ! EXIT THEN cursor OD>LINK + TO link REPEAT ;
: OD-FIND-OWNER { payload | cursor -- od-or0 }
 OD-REGISTRY @ TO cursor BEGIN cursor WHILE
 4 0 DO cursor OD>BANKS + I /OD-PAYLOAD * + payload = IF cursor UNLOOP EXIT THEN LOOP
 cursor OD>LINK + @ TO cursor REPEAT 0 ;
: OD-BANK-CHECK { payload od -- }
 payload od OD>BANKS + U< payload od /OD + /OD-PAYLOAD - U> OR IF OD-PROOF-ERROR THROW THEN
 payload od OD>BANKS + - /OD-PAYLOAD MOD IF OD-PROOF-ERROR THROW THEN ;
: OD-BORROW-CHECK { control backend od | cursor -- }
 OD-REGISTRY @ TO cursor BEGIN cursor WHILE
 cursor /OD od /OD OB-OVERLAP? IF OD-ARGUMENT-ERROR THROW THEN
 cursor OD>CONTROL + @ control = cursor OD>BACKEND + @ backend = OR IF OD-IDENTITY-ERROR THROW THEN
 cursor OD>LINK + @ TO cursor REPEAT ;
: OD-NO-BIND ( od -- ) DROP ;
DEFER OD-BIND
' OD-NO-BIND IS OD-BIND
: OD-INIT { control od | backend front opn generation -- }
 SCHED-IDLE od 0= IF OD-ARGUMENT-ERROR THROW THEN od OD-REGISTERED? IF OD-STATE-ERROR THROW THEN control OD-COLD
 control OC-BACKEND@ TO backend control OC-FRONT@ TO front front OTB-OPN@ TO opn
 control /OC od OD-OVERLAP backend /OB od OD-OVERLAP front /OTB od OD-OVERLAP
 opn /OPN od OD-OVERLAP front OTB-TIMER@ /OPT od OD-OVERLAP front OTB-PHASE@ /OPH od OD-OVERLAP
 opn OPN>FM + @ /FM od OD-OVERLAP control backend od OD-BORROW-CHECK
 0 TO generation
 od OD>MARK + @ od = IF
  od OD-IDLE od OD>TIMER + @ od OD>NATIVE + @ OR od OD>READY + @ OR IF OD-STATE-ERROR THROW THEN
  control OC-GENERATION@ od OD>OCGEN + @ <= IF OD-IDENTITY-ERROR THROW THEN
  od OD>GENERATION + @ DUP 0< OVER TIME-MAX = OR IF DROP TIME-RANGE-ERROR THROW THEN 1+ TO generation
 ELSE /OD 0 DO od I + C@ IF OD-STATE-ERROR THROW THEN LOOP THEN
 od /OD ERASE od od OD>MARK + ! control od OD>CONTROL + ! backend od OD>BACKEND + !
 generation od OD>GENERATION + ! control OC-GENERATION@ od OD>OCGEN + !
 backend OB-EPOCH@ od OD>EPOCH + ! backend OB-GENERATION@ od OD>BKGEN + !
 backend OB-TIMER@ OPT-IRQ@ od OD>IRQ-STATE + ! 1 od OD>READY + ! OD-REGISTRY @ od OD>LINK + ! od OD-REGISTRY ! od OD-BIND ;
: OD-IRQ-OBSERVER! { xt od -- }
 od OD-IDLE od OD-CHECK DROP od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN
 od OD>READY + @ 1 3 WITHIN 0= IF OD-STATE-ERROR THROW THEN
 xt od OD>IRQ-XT + ! ;
: OD-IRQ-SYNC { at od | line xt -- }
 od OD-BACKEND@ OB-TIMER@ OPT-IRQ@ TO line
 line od OD>IRQ-STATE + @ <> IF
  line od OD>IRQ-STATE + ! od OD>IRQ-XT + @ TO xt
  xt IF line at od xt EXECUTE THEN
 THEN ;
DEFER OD-FIRE
: OD-NO-STOP ( error clock id od -- ) 2DROP 2DROP ;
DEFER OD-STOP
' OD-NO-STOP IS OD-STOP
: OD-PAYLOAD-CHECK { payload od | kind -- }
 payload od OD>BANKS + U< payload od /OD + /OD-PAYLOAD - U> OR IF OD-PROOF-ERROR THROW THEN
 payload od OD>BANKS + - /OD-PAYLOAD MOD IF OD-PROOF-ERROR THROW THEN
 payload ODP>OWNER + @ od <> payload ODP>GENERATION + @ od OD>GENERATION + @ <> OR
 payload ODP>OCGEN + @ od OD>OCGEN + @ <> OR payload ODP>EPOCH + @ od OD>EPOCH + @ <> OR
 payload ODP>BKGEN + @ od OD>BKGEN + @ <> OR
 payload ODP>KIND + @ 0 2 WITHIN 0= OR IF OD-PROOF-ERROR THROW THEN
 payload ODP>KIND + @ TO kind
 payload od OD>BANKS + - /OD-PAYLOAD / 2 / kind <> IF OD-PROOF-ERROR THROW THEN
 payload ODP>PENDING-GEN + @ od OD>TGEN + kind CELLS + @ <>
 payload ODP>PENDING-GEN + @ 0< OR
 payload ODP>CLOCK + @ MAIN-HZ T>NS payload ODP>STAMP + @ <> OR
 payload ODP>INDEX + @ 0 OPH-INDEX-MODULUS WITHIN 0= OR
 kind 0= payload ODP>INDEX + @ 0<> AND OR IF OD-PROOF-ERROR THROW THEN ;
: OD-RECORD-CHECK { record payload -- }
 record E-TIME + @ payload ODP>STAMP + @ <>
 record E-SERIAL + @ payload ODP>ID + @ <> OR record E-XT + @ ['] OD-FIRE <> OR
 record E-PAYLOAD + @ payload <> OR
 record E-CLASS + @ payload ODP>KIND + @ IF E-SAMPLE ELSE E-DEVICE-DUE THEN <> OR
 record E-DEVICE + @ payload ODP>KIND + @ IF 0 ELSE 4 THEN <> OR
 IF OD-PROOF-ERROR THROW THEN ;
: OD-QUEUED-CHECK { payload od -- }
 payload od OD-PAYLOAD-CHECK payload ODP>STATE + @ 1 <> IF OD-PROOF-ERROR THROW THEN
 E-COUNT @ 0 ?DO I E-ENTRY DUP E-SERIAL + @ payload ODP>ID + @ = IF
  payload OD-RECORD-CHECK UNLOOP EXIT THEN DROP LOOP OD-PROOF-ERROR THROW ;
: OD-FAULT { error payload od -- }
 od OD>POISON + @ 0= IF error od OD>ERROR + ! payload ODP>CLOCK + @ od OD>ERROR-CLOCK + !
 payload ODP>ID + @ od OD>ERROR-ID + ! THEN TRUE od OD>POISON + ! 0 od OD>READY + !
 od OD>ERROR + @ od OD>ERROR-CLOCK + @ od OD>ERROR-ID + @ od OD-STOP SCHED-STOP ;
: OD-START { od | payload -- }
 od OD-IDLE od OD>POISON + @ od OD>READY + @ 1 <> OR IF OD-STATE-ERROR THROW THEN od OD-SOURCE
 od OD>CONTROL + @ OD-COLD
 E-COUNT @ E-CAPACITY >= IF E-FULL-ERROR THROW THEN E-LAST-SERIAL @ TIME-MAX = IF E-SERIAL-ERROR THROW THEN
 0 E-SAMPLE 0 SCHED-ORDER-CHECK od OD>NGEN + @ DUP 0< SWAP TIME-MAX = OR IF TIME-RANGE-ERROR THROW THEN
 od OD>BANKS + 2 /OD-PAYLOAD * + TO payload
 od payload ODP>OWNER + ! od OD>GENERATION + @ payload ODP>GENERATION + !
 od OD>OCGEN + @ payload ODP>OCGEN + ! od OD>EPOCH + @ payload ODP>EPOCH + ! od OD>BKGEN + @ payload ODP>BKGEN + !
 1 payload ODP>KIND + ! od OD>NGEN + @ 1+ DUP payload ODP>PENDING-GEN + ! od OD>NGEN + !
 0 E-SAMPLE 0 ['] OD-FIRE payload SCHED-EVENT payload ODP>ID + !
 1 payload ODP>STATE + ! payload od OD>NATIVE + ! 2 od OD>READY + ! ;
\ Trusted reservation core: candidates are caller-computed clocks, not FM predictions.
: OD-ACTIVE-ADDR ( kind od -- address ) OD>TIMER + SWAP CELLS + ;
: OD-PLAN-ADDR ( kind od -- address ) OD>PLAN-TIMER + SWAP CELLS + ;
: OD-GEN-ADDR ( kind od -- address ) OD>TGEN + SWAP CELLS + ;
: OD-POPPED-CHECK { bank od | kind -- }
 od OD>GUARD + @ 0= od OD>POP-BANK + @ bank <> OR SCHED-RUNNING @ 0= OR CPU-RUNNING @ OR
 IF OD-PROOF-ERROR THROW THEN bank od OD-PAYLOAD-CHECK bank ODP>KIND + @ TO kind
 bank ODP>STATE + @ 2 <> bank kind od OD-ACTIVE-ADDR @ <> OR
 bank ODP>ID + @ SCHED-LAST-ID @ <> OR bank ODP>STAMP + @ SCHED-LAST-AT @ <> OR
 SCHED-LAST-CLASS @ kind IF E-SAMPLE ELSE E-DEVICE-DUE THEN <> OR
 SCHED-LAST-DEVICE @ kind IF 0 ELSE 4 THEN <> OR IF OD-PROOF-ERROR THROW THEN
 E-POPPED bank OD-RECORD-CHECK
 E-COUNT @ 0 ?DO I E-ENTRY E-SERIAL + @ bank ODP>ID + @ = IF OD-PROOF-ERROR THROW THEN LOOP ;
: OD-CANCEL-NUM ( bank-or0 -- n ) DUP IF ODP>STATE + @ 1 = 1 AND THEN ;
: OD-KIND-OLD-CHECK { kind od | old -- }
 kind od OD-ACTIVE-ADDR @ TO old old IF
  old od OD-BANK-CHECK old ODP>STATE + @ 2 = IF old od OD-POPPED-CHECK ELSE old od OD-QUEUED-CHECK THEN old ODP>KIND + @ kind <> IF OD-PROOF-ERROR THROW THEN THEN ;
: OD-QUEUE-REFERENCES-CHECK { od | bank record -- }
 E-COUNT @ 0 ?DO I E-ENTRY TO record record E-XT + @ ['] OD-FIRE = IF
  record E-PAYLOAD + @ TO bank bank OD-FIND-OWNER od = IF
   bank od OD>TIMER + @ <> bank od OD>NATIVE + @ <> AND IF OD-PROOF-ERROR THROW THEN
   record bank OD-RECORD-CHECK THEN THEN LOOP ;
: OD-ALL-OLD-CHECK { od | bank record -- }
 2 0 DO I od OD-KIND-OLD-CHECK LOOP
 4 0 DO od OD>BANKS + I /OD-PAYLOAD * + TO bank bank ODP>STATE + @ IF
  bank od OD>TIMER + @ <> bank od OD>NATIVE + @ <> AND
  od OD>PLAN-FLAGS + @ 4 AND IF
   bank od OD>PLAN-TIMER + @ <> bank od OD>PLAN-NATIVE + @ <> AND AND
  THEN IF OD-PROOF-ERROR THROW THEN THEN LOOP
 od OD-QUEUE-REFERENCES-CHECK ;
: OD-PLAN-ENTRY { kind at index od | old bank -- candidate changed }
 kind od OD-GEN-ADDR @ 0< IF TIME-RANGE-ERROR THROW THEN
 kind od OD-ACTIVE-ADDR @ TO old
 old IF old ODP>CLOCK + @ at = old ODP>INDEX + @ index = AND IF old FALSE EXIT THEN
 ELSE at -1 = IF 0 FALSE EXIT THEN THEN
 at -1 = IF 0 TRUE EXIT THEN
 kind od OD-GEN-ADDR @ DUP 0< SWAP TIME-MAX = OR IF TIME-RANGE-ERROR THROW THEN
 od OD>BANKS + kind 2* /OD-PAYLOAD * + TO bank
 bank old = IF bank /OD-PAYLOAD + TO bank THEN
 bank ODP>STATE + @ IF OD-STATE-ERROR THROW THEN bank TRUE ;
: OD-PLAN-LIMITS { adds cancels od -- }
 E-COUNT @ cancels - adds + E-CAPACITY > IF E-FULL-ERROR THROW THEN
 E-LAST-SERIAL @ 0< E-LAST-SERIAL @ TIME-MAX adds - > OR IF E-SERIAL-ERROR THROW THEN ;
: OD-NEW-CHECK { kind at index -- stamp }
 at -1 < kind 0 2 WITHIN 0= OR kind 1 = at 0< AND OR IF OD-ARGUMENT-ERROR THROW THEN
 index 0 OPH-INDEX-MODULUS WITHIN 0= kind 0= index 0<> AND OR IF OD-ARGUMENT-ERROR THROW THEN
 at -1 = IF -1 EXIT THEN at MAIN-HZ T>NS
 DUP kind IF E-SAMPLE 0 ELSE E-DEVICE-DUE 4 THEN SCHED-ORDER-CHECK ;
: OD-CANDIDATE! { kind at stamp index bank od -- }
 bank /OD-PAYLOAD ERASE od bank ODP>OWNER + ! od OD>GENERATION + @ bank ODP>GENERATION + !
 od OD>OCGEN + @ bank ODP>OCGEN + ! od OD>EPOCH + @ bank ODP>EPOCH + ! od OD>BKGEN + @ bank ODP>BKGEN + !
 kind bank ODP>KIND + ! kind od OD-GEN-ADDR @ 1+ bank ODP>PENDING-GEN + !
 at bank ODP>CLOCK + ! stamp bank ODP>STAMP + ! index bank ODP>INDEX + ! 3 bank ODP>STATE + ! ;
: OD-DIAGNOSTIC-BANK { od | bank -- bank }
 2 0 DO 4 0 DO od OD>BANKS + I /OD-PAYLOAD * + TO bank
  bank ODP>STATE + @ J 1+ = IF bank UNLOOP UNLOOP EXIT THEN LOOP LOOP
 od OD>BANKS + 2 /OD-PAYLOAD * + ;
: OD-OLD-PREFLIGHT ( od -- ) SCHED-READY @ 0= IF SCHED-STATE-ERROR THROW THEN DUP OD-SOURCE OD-ALL-OLD-CHECK ;
: OD-CORE-ENTRY { od -- }
 CPU-RUNNING @ IF SCHED-STATE-ERROR THROW THEN od OD-CHECK DROP
 od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN ;
: (OD-PLAN) { timer-at native-at index od | timer-stamp native-stamp timer native change-t change-n adds cancels flags -- }
  0 timer-at 0 OD-NEW-CHECK TO timer-stamp 1 native-at index OD-NEW-CHECK TO native-stamp
 0 timer-at 0 od OD-PLAN-ENTRY TO change-t TO timer
 1 native-at index od OD-PLAN-ENTRY TO change-n TO native
 change-t timer 0<> AND 1 AND change-n native 0<> AND 1 AND + TO adds
 change-t IF od OD>TIMER + @ OD-CANCEL-NUM ELSE 0 THEN
 change-n IF od OD>NATIVE + @ OD-CANCEL-NUM ELSE 0 THEN + TO cancels
 adds cancels od OD-PLAN-LIMITS
 4 TO flags change-t IF flags 1 OR TO flags timer IF 0 timer-at timer-stamp 0 timer od OD-CANDIDATE! THEN THEN
 change-n IF flags 2 OR TO flags native IF 1 native-at native-stamp index native od OD-CANDIDATE! THEN THEN
 timer od OD>PLAN-TIMER + ! native od OD>PLAN-NATIVE + ! adds od OD>PLAN-ADDS + ! flags od OD>PLAN-FLAGS + ! ;
: (OD-PLAN-TRUSTED) { timer-at native-at index od | error -- }
 od OD-CHECK DROP od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN
 od OD>READY + @ 2 <> od OD>POISON + @ OR od OD>PLAN-FLAGS + @ OR IF OD-STATE-ERROR THROW THEN
 od ['] OD-OLD-PREFLIGHT CATCH DUP IF NIP THEN TO error
 error IF error od OD-DIAGNOSTIC-BANK od OD-FAULT error THROW THEN
 timer-at native-at index od (OD-PLAN) ;
: OD-PLAN { timer-at native-at index od -- }
 od OD-CORE-ENTRY timer-at native-at index od (OD-PLAN-TRUSTED) ;
: OD-PLAN-CLEAR { od -- }
 0 od OD>PLAN-TIMER + ! 0 od OD>PLAN-NATIVE + ! 0 od OD>PLAN-FLAGS + ! 0 od OD>PLAN-ADDS + ! ;
: OD-ABORT { od | bank -- }
 od OD-CORE-ENTRY od OD>PLAN-FLAGS + @ 4 AND 0= IF OD-STATE-ERROR THROW THEN
 2 0 DO od OD>PLAN-FLAGS + @ 1 I LSHIFT AND IF I od OD-PLAN-ADDR @ TO bank
  bank IF bank od OD-BANK-CHECK
   bank od OD>BANKS + - /OD-PAYLOAD / 2 / I <>
   bank ODP>STATE + @ 3 <> OR bank ODP>ID + @ OR
   bank od OD>TIMER + @ = OR bank od OD>NATIVE + @ = OR IF OD-PROOF-ERROR THROW THEN THEN THEN LOOP
 2 0 DO od OD>PLAN-FLAGS + @ 1 I LSHIFT AND IF I od OD-PLAN-ADDR @ ?DUP IF /OD-PAYLOAD ERASE THEN THEN LOOP
 od OD-PLAN-CLEAR ;
: OD-CANDIDATE-CHECK { kind od | bank stamp -- }
 kind od OD-PLAN-ADDR @ TO bank bank 0= IF kind IF OD-PROOF-ERROR THROW THEN EXIT THEN
 bank od OD-BANK-CHECK
 bank ODP>STATE + @ 3 <> bank ODP>OWNER + @ od <> OR bank ODP>KIND + @ kind <> OR
 bank od OD>BANKS + - /OD-PAYLOAD / 2 / kind <> OR
 bank ODP>GENERATION + @ od OD>GENERATION + @ <> OR bank ODP>OCGEN + @ od OD>OCGEN + @ <> OR
 bank ODP>EPOCH + @ od OD>EPOCH + @ <> OR bank ODP>BKGEN + @ od OD>BKGEN + @ <> OR
 bank ODP>ID + @ OR IF OD-PROOF-ERROR THROW THEN
 kind od OD-GEN-ADDR @ DUP 0< SWAP TIME-MAX = OR IF TIME-RANGE-ERROR THROW THEN
 bank ODP>PENDING-GEN + @ kind od OD-GEN-ADDR @ 1+ <> IF OD-PROOF-ERROR THROW THEN
 kind bank ODP>CLOCK + @ bank ODP>INDEX + @ OD-NEW-CHECK TO stamp
 stamp bank ODP>STAMP + @ <> IF OD-PROOF-ERROR THROW THEN ;
: OD-COMMIT-CHECK { od | flags adds cancels bank -- }
 SCHED-READY @ 0= IF SCHED-STATE-ERROR THROW THEN
 od OD-SOURCE od OD>READY + @ 2 <> od OD>POISON + @ OR IF OD-STATE-ERROR THROW THEN
 od OD>PLAN-FLAGS + @ TO flags flags 4 8 WITHIN 0= IF OD-STATE-ERROR THROW THEN
 od OD-ALL-OLD-CHECK 0 TO adds 0 TO cancels
 2 0 DO flags 1 I LSHIFT AND IF
  I od OD-CANDIDATE-CHECK I od OD-PLAN-ADDR @ TO bank bank IF adds 1+ TO adds THEN
  I od OD-ACTIVE-ADDR @ OD-CANCEL-NUM cancels + TO cancels
 ELSE I od OD-PLAN-ADDR @ I od OD-ACTIVE-ADDR @ <> IF OD-PROOF-ERROR THROW THEN
  I od OD-ACTIVE-ADDR @ TO bank bank IF bank ODP>STAMP + @
   I IF E-SAMPLE 0 ELSE E-DEVICE-DUE 4 THEN SCHED-ORDER-CHECK THEN THEN LOOP
 adds od OD>PLAN-ADDS + @ <> IF OD-PROOF-ERROR THROW THEN adds cancels od OD-PLAN-LIMITS ;
: (OD-COMMIT) { od | old bank kind -- }
 od OD-COMMIT-CHECK
 \ No bank reuse or active-pointer publication until every cancellation succeeds.
 2 0 DO od OD>PLAN-FLAGS + @ 1 I LSHIFT AND IF I od OD-ACTIVE-ADDR @ TO old
  old IF old ODP>STATE + @ 1 = IF old ODP>ID + @ E-CANCEL 0= IF OD-PROOF-ERROR THROW THEN 2 old ODP>STATE + !
   ELSE old od OD-POPPED-CHECK THEN THEN THEN LOOP
 2 0 DO od OD>PLAN-FLAGS + @ 1 I LSHIFT AND IF I od OD-PLAN-ADDR @ TO bank
  bank IF bank ODP>STAMP + @ I IF E-SAMPLE 0 ELSE E-DEVICE-DUE 4 THEN ['] OD-FIRE bank SCHED-EVENT bank ODP>ID + !
   1 bank ODP>STATE + ! THEN THEN LOOP
 2 0 DO od OD>PLAN-FLAGS + @ 1 I LSHIFT AND IF
  I od OD-ACTIVE-ADDR @ TO old I od OD-PLAN-ADDR @ TO bank
  old IF old /OD-PAYLOAD ERASE THEN bank I od OD-ACTIVE-ADDR !
  bank IF bank ODP>PENDING-GEN + @ I od OD-GEN-ADDR ! THEN THEN LOOP
 od OD-PLAN-CLEAR od OD>IRQ-AT + @ od OD-IRQ-SYNC ;
: OD-COMMIT { od | error bank -- }
 od OD-CORE-ENTRY od OD>PLAN-FLAGS + @ 4 AND 0= IF OD-STATE-ERROR THROW THEN
 TRUE od OD>GUARD + ! od ['] (OD-COMMIT) CATCH DUP IF NIP THEN TO error FALSE od OD>GUARD + !
 error IF od OD-DIAGNOSTIC-BANK TO bank
  error bank od OD-FAULT error THROW THEN ;
: (OD-CANCEL) { od | payload -- }
 od OD-SOURCE
 4 0 DO od OD>BANKS + I /OD-PAYLOAD * + TO payload payload ODP>STATE + @ IF
  payload od OD>NATIVE + @ <> payload od OD>TIMER + @ <> AND IF OD-PROOF-ERROR THROW THEN
 THEN LOOP
 2 0 DO od OD>TIMER + I CELLS + @ TO payload payload IF
  payload od OD-BANK-CHECK payload ODP>STATE + @ 1 = IF payload od OD-QUEUED-CHECK ELSE
   payload od OD-PAYLOAD-CHECK payload ODP>STATE + @ 2 <> IF OD-PROOF-ERROR THROW THEN
   E-COUNT @ 0 ?DO I E-ENTRY E-SERIAL + @ payload ODP>ID + @ = IF OD-PROOF-ERROR THROW THEN LOOP
  THEN THEN LOOP
 od OD-QUEUE-REFERENCES-CHECK
 2 0 DO od OD>TIMER + I CELLS + @ TO payload payload IF
  payload ODP>STATE + @ 1 = IF payload ODP>ID + @ E-CANCEL 0= IF OD-PROOF-ERROR THROW THEN THEN
  payload /OD-PAYLOAD ERASE 0 od OD>TIMER + I CELLS + ! THEN LOOP
 0 od OD>READY + ! OD-STATE-ERROR SCHED-NOW @ 0 od OD-STOP od OD-UNREGISTER SCHED-STOP ;
: OD-CANCEL { od | error payload -- }
 od OD-IDLE od OD>PLAN-FLAGS + @ IF OD-STATE-ERROR THROW THEN TRUE od OD>GUARD + ! od ['] (OD-CANCEL) CATCH DUP IF NIP THEN TO error
 FALSE od OD>GUARD + ! error IF
  od OD-DIAGNOSTIC-BANK TO payload
  error payload od OD-FAULT error THROW THEN ;
: OD-NEXT-TIMER@ { od | payload -- clock }
 od OD-SOURCE od OD>TIMER + @ TO payload payload IF payload od OD-QUEUED-CHECK payload ODP>CLOCK + @ ELSE -1 THEN ;
: OD-NEXT-NATIVE@ { od | payload -- clock }
 od OD-SOURCE od OD>NATIVE + @ TO payload payload 0= IF OD-STATE-ERROR THROW THEN
 payload od OD-QUEUED-CHECK payload ODP>CLOCK + @ ;
: (OD-DELIVER-CHECK) { at payload od | kind -- }
 payload od OD-PAYLOAD-CHECK payload ODP>KIND + @ TO kind
 od OD>READY + @ 2 <> od OD>GUARD + @ OR od OD>POISON + @ OR
 payload ODP>STATE + @ 1 <> OR payload kind od OD-ACTIVE-ADDR @ <> OR IF OD-PROOF-ERROR THROW THEN
 SCHED-LAST-ID @ payload ODP>ID + @ <> SCHED-LAST-AT @ at <> OR at payload ODP>STAMP + @ <> OR
 SCHED-LAST-CLASS @ kind IF E-SAMPLE ELSE E-DEVICE-DUE THEN <> OR
 SCHED-LAST-DEVICE @ kind IF 0 ELSE 4 THEN <> OR IF OD-PROOF-ERROR THROW THEN
 payload od OD-PAYLOAD-CHECK E-POPPED payload OD-RECORD-CHECK
 E-COUNT @ 0 ?DO I E-ENTRY E-SERIAL + @ payload ODP>ID + @ = IF OD-PROOF-ERROR THROW THEN LOOP
 od OD-SOURCE
  kind IF
  payload ODP>CLOCK + @ od OD-BACKEND@ OB-PHASE@ OPH-NEXT-NATIVE@ <> IF OD-PROOF-ERROR THROW THEN
  od OD-BACKEND@ OB-PHASE@ od OD>SCRATCH + /OPH MOVE od OD>SCRATCH + DUP OPH>MARK + !
  payload ODP>CLOCK + @ od OD>SCRATCH + OPH-BEFORE
  payload ODP>INDEX + @ od OD>SCRATCH + OPH-INDEX@ <> IF OD-PROOF-ERROR THROW THEN
 THEN ;
: (OD-NATIVE-DELIVER) { bank od | at next index timer scratch old-timer -- }
 od OD-OLD-PREFLIGHT
 bank ODP>CLOCK + @ TO at od OD>SCRATCH + TO scratch
 at scratch OPH-SAMPLE 0= IF OD-PROOF-ERROR THROW THEN
 scratch OPH-NEXT-NATIVE@ TO next
 scratch OPH-INDEX@ next scratch OPH-NEXT-SAMPLE@ - 4 / + OPH-INDEX-MASK AND TO index
 od OD-BACKEND@ OB-TIMER@ OPT-NEXT-DUE TO timer od OD>TIMER + @ TO old-timer
 timer 0< IF old-timer IF OD-PROOF-ERROR THROW THEN
 ELSE timer at <= old-timer 0= OR IF OD-PROOF-ERROR THROW THEN
  old-timer ODP>CLOCK + @ timer <> IF OD-PROOF-ERROR THROW THEN
 THEN
 timer next index od (OD-PLAN)
 at od OD-BACKEND@ OB-NATIVE-STEP DROP
 od OD-BACKEND@ OB-PHASE@ CELL+ /OPH CELL- scratch CELL+ /OPH CELL- COMPARE
 IF OD-PROOF-ERROR THROW THEN
 od (OD-COMMIT) ;
GET-CURRENT GET-ORDER
ONLY FORTH ALSO PC88-FM ALSO PC88-TIME ALSO PC88-OPN ALSO PC88-OPN-TIMER-TIME ALSO PC88-OPN-TIMER ALSO PC88-OPN-BACKEND ALSO PC88-OPN-PHASE ALSO PC88-OPN-DRIVER DEFINITIONS
\ Scalar prediction only: never copy/execute an OPT sharing the live FM pointer.
: OD-TIMER-PERIOD { which timer | fm scale -- period }
 timer OPT>FM + @ TO fm timer OPT-SCALE@ TO scale
 which IF 38 fm FM-REG@ scale timer OPT-LAST-FM-TICKS@ FALSE OT-B-CLOCKS
 ELSE 36 fm FM-REG@ 37 fm FM-REG@ OT-A-VALUE scale OT-A-CLOCKS THEN ;
: OD-RAW-SCALE { value scale -- next-scale }
 value 45 = IF 6 EXIT THEN
 value 46 = IF scale 6 = IF 3 ELSE scale THEN EXIT THEN
 value 47 = IF 2 EXIT THEN scale ;
: (OD-RAW-PREDICT) { operation value address at od | ob opn timer phase scratch scale a b ticks native index -- timer-at native-at index }
 ob od OD-BACKEND@ TO ob ob OB-OPN@ TO opn ob OB-TIMER@ TO timer ob OB-PHASE@ TO phase
 operation OB-ADDRESS OB-WARM 1+ WITHIN 0= value 0 256 WITHIN 0= OR
 address 0 256 WITHIN 0= OR IF OD-ARGUMENT-ERROR THROW THEN
 operation CASE
  OB-ADDRESS OF address 0<> IF OD-ARGUMENT-ERROR THROW ELSE DROP THEN ENDOF
  OB-DATA OF address opn OPN-ADDRESS@ <> IF OD-PROOF-ERROR THROW ELSE DROP THEN ENDOF
  OB-WARM OF value 0<> IF OD-ARGUMENT-ERROR THROW ELSE DROP THEN ENDOF
 ENDCASE
 at TIME-NONNEGATIVE DROP
 at ob OB-NOW@ < at timer OPT-NOW@ < OR at phase OPH-NOW@ < OR
 at phase OPH-NEXT-SAMPLE@ 4 - <= OR IF OD-PROOF-ERROR THROW THEN
 phase OPH-NEXT-NATIVE@ at < IF OD-PROOF-ERROR THROW THEN
 at MAIN-HZ T>NS DROP
 0 timer OPT-DEADLINE@ TO a
 a 0>= a at <= AND IF OD-PROOF-ERROR THROW THEN
 1 timer OPT-DEADLINE@ TO b b 0>= b at <= AND IF OD-PROOF-ERROR THROW THEN
 od OD>SCRATCH + TO scratch phase scratch /OPH MOVE scratch scratch OPH>MARK + ! at scratch OPH-BEFORE
 timer OPT-SCALE@ TO scale
 operation OB-ADDRESS = IF value scale OD-RAW-SCALE TO scale scale at scratch OPH-SCALE! THEN
 operation OB-WARM = IF -1 TO a -1 TO b THEN
 operation OB-DATA = address 39 = AND IF
  scratch OPH-TICKS@ TO ticks
  value 1 AND 0= IF -1 TO a ELSE a 0< IF
   at 36 ob OB-FM@ FM-REG@ 37 ob OB-FM@ FM-REG@ OT-A-VALUE scale OT-A-CLOCKS OT-DEADLINE TO a THEN THEN
  value 2 AND 0= IF -1 TO b ELSE b 0< IF
   at 38 ob OB-FM@ FM-REG@ scale ticks TRUE OT-B-CLOCKS OT-DEADLINE TO b THEN THEN
 THEN
 a 0< IF b ELSE b 0< IF a ELSE a b MIN THEN THEN TO a
 scratch OPH-NEXT-NATIVE@ TO native
 scratch OPH-INDEX@ native scratch OPH-NEXT-SAMPLE@ - 4 / + OPH-INDEX-MASK AND TO index
 scratch /OPH ERASE a native index ;
: OD-RAW-PREDICT { operation value address at od | error -- timer-at native-at index }
 od OD-CHECK DROP
 operation value address at od ['] (OD-RAW-PREDICT) CATCH TO error
 error IF od OD>SCRATCH + /OPH ERASE error THROW THEN ;
: (OD-FIND-BACKEND) { backend | cursor -- od }
 OD-REGISTRY @ TO cursor BEGIN cursor WHILE
 cursor OD>BACKEND + @ backend = IF cursor EXIT THEN cursor OD>LINK + @ TO cursor
 REPEAT OD-STATE-ERROR THROW ;
: OD-FIRE-PLAN { record | od ob operation value address at timer native index -- }
 record OBR>OWNER + @ TO ob ob (OD-FIND-BACKEND) TO od
 od OD-CHECK DROP od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN od OD-SOURCE
 od OD>READY + @ 2 <> od OD>POISON + @ OR od OD>PLAN-FLAGS + @ OR IF OD-STATE-ERROR THROW THEN
 od OD-BACKEND@ TO ob record ob OB-RECORD-CHECK
 record OBR>OPERATION + @ TO operation record OBR>VALUE + @ TO value
 record OBR>ADDRESS + @ TO address record OBR>CLOCK + @ TO at
 operation value address at od OD-RAW-PREDICT TO index TO native TO timer
 at od OD>IRQ-AT + ! timer native index od (OD-PLAN-TRUSTED) ;
: (OD-TIMER-DELIVER) { bank od | at ob timer scratch a b next-timer next-native index native -- }
 od OD-OLD-PREFLIGHT bank ODP>CLOCK + @ TO at od OD-BACKEND@ TO ob ob OB-TIMER@ TO timer
 timer OPT-NEXT-DUE at <> IF OD-PROOF-ERROR THROW THEN at ob OB-TIME-CHECK
 0 timer OPT-DEADLINE@ TO a 1 timer OPT-DEADLINE@ TO b
 a -1 < b -1 < OR IF OD-PROOF-ERROR THROW THEN
 a at = IF at 0 timer OD-TIMER-PERIOD OT-DEADLINE TO a THEN
 b at = IF at 1 timer OD-TIMER-PERIOD OT-DEADLINE TO b THEN
 a 0< IF b ELSE b 0< IF a ELSE a b MIN THEN THEN TO next-timer
 next-timer at <= IF OD-PROOF-ERROR THROW THEN
 od OD>SCRATCH + TO scratch ob OB-PHASE@ scratch /OPH MOVE scratch scratch OPH>MARK + ! at scratch OPH-BEFORE
 scratch OPH-NEXT-NATIVE@ TO next-native next-native at < IF OD-PROOF-ERROR THROW THEN
 scratch OPH-INDEX@ next-native scratch OPH-NEXT-SAMPLE@ - 4 / + OPH-INDEX-MASK AND TO index
 od OD>NATIVE + @ TO native native 0= IF OD-PROOF-ERROR THROW THEN
 native ODP>CLOCK + @ next-native <> native ODP>INDEX + @ index <> OR IF OD-PROOF-ERROR THROW THEN
 next-timer next-native index od (OD-PLAN)
 at ob OB-ADVANCE-TO
 0 timer OPT-DEADLINE@ a <> 1 timer OPT-DEADLINE@ b <> OR IF OD-PROOF-ERROR THROW THEN
 ob OB-PHASE@ CELL+ /OPH CELL- scratch CELL+ /OPH CELL- COMPARE IF OD-PROOF-ERROR THROW THEN
 at od OD>IRQ-AT + ! od (OD-COMMIT) ;
SET-ORDER SET-CURRENT
: (OD-DELIVER-BODY) { bank od -- }
 1 od OD>GUARD + ! bank od OD>POP-BANK + ! 2 bank ODP>STATE + !
 bank ODP>KIND + @ IF bank od (OD-NATIVE-DELIVER) ELSE bank od (OD-TIMER-DELIVER) THEN ;
: OD-FIND-ID { id | cursor bank -- od bank-or0 }
 OD-REGISTRY @ TO cursor BEGIN cursor WHILE
 4 0 DO cursor OD>BANKS + I /OD-PAYLOAD * + TO bank
 bank ODP>STATE + @ bank ODP>ID + @ id = AND IF cursor bank UNLOOP EXIT THEN LOOP
 cursor OD>LINK + @ TO cursor REPEAT 0 0 ;
: OD-BANK-STILL-QUEUED? { bank -- flag }
 E-COUNT @ 0 ?DO I E-ENTRY DUP E-XT + @ ['] OD-FIRE = SWAP E-PAYLOAD + @ bank = AND
 IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: (OD-FIRE) { at payload | od bank error own-pop first-error clock original-id -- }
 SCHED-RUNNING @ 0= CPU-RUNNING @ OR IF OD-PROOF-ERROR THROW THEN
 payload OD-FIND-OWNER TO od payload TO bank
 E-POPPED E-XT + @ ['] OD-FIRE = E-POPPED E-SERIAL + @ SCHED-LAST-ID @ = AND
 E-POPPED E-PAYLOAD + @ payload = AND TO own-pop
 own-pop IF
  SCHED-LAST-ID @ OD-FIND-ID DUP IF TO bank TO od ELSE 2DROP THEN
 THEN
 od 0= IF OD-PROOF-ERROR THROW THEN od OD-CHECK DROP
 bank OD-BANK-STILL-QUEUED? IF FALSE TO own-pop THEN
 own-pop 0= IF OD-PROOF-ERROR THROW THEN
 bank ODP>CLOCK + @ TO clock SCHED-LAST-ID @ TO original-id
 at bank od ['] (OD-DELIVER-CHECK) CATCH DUP IF >R DROP 2DROP R> THEN TO error
 error 0= IF bank od ['] (OD-DELIVER-BODY) CATCH DUP IF >R 2DROP R> THEN TO error THEN
 0 od OD>GUARD + ! 0 od OD>POP-BANK + ! od OD>SCRATCH + /OPH ERASE
 error IF od OD>ERROR + @ 0= TO first-error
  2 bank ODP>STATE + ! error bank od OD-FAULT
  first-error IF clock od OD>ERROR-CLOCK + ! original-id od OD>ERROR-ID + ! THEN error THROW THEN ;
' (OD-FIRE) IS OD-FIRE
\ Explicit owner-side abandonment only after the machine queue is known empty.
-9325 CONSTANT OD-ABANDONED
: OD-ABANDON { od -- }
 SCHED-IDLE od OD-CHECK DROP od OD>GUARD + @ IF OD-REENTRY-ERROR THROW THEN
 od OD-REGISTERED? 0= IF OD-STATE-ERROR THROW THEN
 SCHED-STOPPED @ SCHED-READY @ 0= OR 0= E-COUNT @ 0<> OR IF OD-PROOF-ERROR THROW THEN
 od OD>ERROR + @ 0= IF OD-ABANDONED od OD>ERROR + ! -1 od OD>ERROR-CLOCK + ! 0 od OD>ERROR-ID + ! THEN
 od OD>BANKS + 4 /OD-PAYLOAD * ERASE od OD>SCRATCH + /OPH ERASE
 0 od OD>TIMER + ! 0 od OD>NATIVE + ! 0 od OD>POP-BANK + ! od OD-PLAN-CLEAR
 0 od OD>READY + ! TRUE od OD>POISON + ! od OD-UNREGISTER SCHED-STOP ;
: (OD-BIND) { od | control -- }
 od OD>CONTROL + @ TO control
 od ['] OD-FIRE-PLAN ['] OD-COMMIT ['] OD-ABORT control OC-DRIVER! ;
: (OD-STOP) { error clock id od | control -- }
 od OD>CONTROL + @ TO control
 error clock id od control ['] OC-DRIVER-STOP! CATCH DUP IF
  >R 2DROP 2DROP DROP R> DROP
 ELSE DROP THEN ;
: (OD-DRIVER-HEALTH?) { control | owner cursor driver backend -- flag }
 control OC-DRIVER-OWNER@ TO owner owner 0= IF TRUE EXIT THEN
 OD-REGISTRY @ TO cursor 0 TO driver
 BEGIN cursor WHILE cursor owner = IF cursor TO driver THEN cursor OD>LINK + @ TO cursor REPEAT
 driver 0= IF FALSE EXIT THEN
 driver OD>MARK + @ driver <> driver OD>CONTROL + @ control <> OR
 driver OD>READY + @ 2 <> OR driver OD>POISON + @ OR
 control OC>MARK + @ control <> OR control OC>DRIVER-OWNER + @ owner <> OR
 control OC>DRIVER-PLAN + @ ['] OD-FIRE-PLAN <> OR control OC>DRIVER-COMMIT + @ ['] OD-COMMIT <> OR
 control OC>DRIVER-ABORT + @ ['] OD-ABORT <> OR control OC>READY + @ 2 <> OR control OC>POISON + @ OR
 driver OD>BACKEND + @ TO backend control OC>BACKEND + @ backend <> OR
 backend OB>MARK + @ backend <> OR backend OB-EPOCH@ driver OD>EPOCH + @ <> OR
 backend OB-GENERATION@ driver OD>BKGEN + @ <> OR
 control OC-GENERATION@ driver OD>OCGEN + @ <> OR IF FALSE ELSE TRUE THEN ;
' (OD-BIND) IS OD-BIND
' (OD-STOP) IS OD-STOP
' (OD-DRIVER-HEALTH?) IS (OC-DRIVER-HEALTH?)
SET-ORDER SET-CURRENT BASE !
