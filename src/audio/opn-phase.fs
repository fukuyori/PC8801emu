\ MAX-fidelity YM2203 sample/native-FM phase law, independent MIT code.
\ Specification reference: fixed ymfm_opn.cpp generate/update_prescale/ssg_resampler.
\ No FM operators, SSG synthesis, timer or scheduler side effects here.
[UNDEFINED] PC88-TIME [IF] INCLUDE ./../time.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN-PHASE
ALSO PC88-TIME ALSO PC88-OPN-PHASE DEFINITIONS
-9140 CONSTANT OPH-ARGUMENT-ERROR
-9141 CONSTANT OPH-STATE-ERROR
-9142 CONSTANT OPH-ORDER-ERROR
4294967296 CONSTANT OPH-INDEX-MODULUS
4294967295 CONSTANT OPH-INDEX-MASK
0 CONSTANT OPH>MARK
1 CELLS CONSTANT OPH>NOW
2 CELLS CONSTANT OPH>NEXT-GRID
3 CELLS CONSTANT OPH>INDEX
4 CELLS CONSTANT OPH>TICKS
5 CELLS CONSTANT OPH>SCALE
6 CELLS CONSTANT /OPH
: OPH-SCALE-VALID? ( scale -- flag ) DUP 2 = OVER 3 = OR SWAP 6 = OR ;
: OPH-SCALE-CHECK ( scale -- ) OPH-SCALE-VALID? 0= IF OPH-ARGUMENT-ERROR THROW THEN ;
: OPH-CHECK { phase | now next -- phase }
 phase 0= IF OPH-STATE-ERROR THROW THEN
 phase OPH>MARK + @ phase <> IF OPH-STATE-ERROR THROW THEN
 phase OPH>SCALE + @ OPH-SCALE-VALID? 0= IF OPH-STATE-ERROR THROW THEN
 phase OPH>INDEX + @ 0 OPH-INDEX-MODULUS WITHIN 0= IF OPH-STATE-ERROR THROW THEN
 phase OPH>TICKS + @ 0< IF OPH-STATE-ERROR THROW THEN
 phase OPH>NOW + @ TO now phase OPH>NEXT-GRID + @ TO next
 now 0< next 0< OR next 3 AND 0<> OR now next > OR now next 4 - < OR
 IF OPH-STATE-ERROR THROW THEN phase ;
: OPH-INIT { phase -- }
 phase 0= IF OPH-STATE-ERROR THROW THEN
 phase /OPH ERASE phase phase OPH>MARK + ! 6 phase OPH>SCALE + ! ;
: OPH-NOW@ ( phase -- clock ) OPH-CHECK OPH>NOW + @ ;
: OPH-NEXT-SAMPLE@ ( phase -- clock ) OPH-CHECK OPH>NEXT-GRID + @ ;
: OPH-INDEX@ ( phase -- index32 ) OPH-CHECK OPH>INDEX + @ ;
: OPH-TICKS@ ( phase -- count64 ) OPH-CHECK OPH>TICKS + @ ;
: OPH-SCALE@ ( phase -- scale ) OPH-CHECK OPH>SCALE + @ ;
: OPH-CEIL/ ( nonnegative divisor -- quotient ) /MOD SWAP IF 1+ THEN ;
: OPH-MULTIPLES { start length repeat -- count }
 start length + repeat OPH-CEIL/ start repeat OPH-CEIL/ - ;
: OPH-COUNT { index samples scale | repeat head rest full tail count -- ticks }
 scale OPH-SCALE-CHECK
 index 0 OPH-INDEX-MODULUS WITHIN 0= IF OPH-ARGUMENT-ERROR THROW THEN
 samples TIME-NONNEGATIVE DROP scale 3 * TO repeat
 samples OPH-INDEX-MODULUS index - MIN TO head
 index head repeat OPH-MULTIPLES TO count
 samples head - TO rest rest OPH-INDEX-MODULUS /MOD TO full TO tail
 full OPH-INDEX-MODULUS repeat OPH-CEIL/ * count +
 tail repeat OPH-CEIL/ + ;
: OPH-TIME-CHECK { at phase -- }
 at TIME-NONNEGATIVE DROP
 at phase OPH>NOW + @ < IF OPH-ORDER-ERROR THROW THEN ;
: OPH-BEFORE { at phase | next samples added count index -- }
 phase OPH-CHECK DROP at phase OPH-TIME-CHECK
 phase OPH>NEXT-GRID + @ TO next
 at next 4 - <= IF OPH-ORDER-ERROR THROW THEN
 at next <= IF at phase OPH>NOW + ! EXIT THEN
 at next - 4 OPH-CEIL/ TO samples
 samples TIME-MAX next - 4 / > IF TIME-RANGE-ERROR THROW THEN
 phase OPH>INDEX + @ TO index phase OPH>TICKS + @ TO count
 index samples phase OPH>SCALE + @ OPH-COUNT TO added
 count TIME-MAX added - > IF TIME-RANGE-ERROR THROW THEN
 next samples 4 * + TO next count added + TO count
 index samples OPH-INDEX-MODULUS MOD + OPH-INDEX-MASK AND TO index
 at phase OPH>NOW + ! next phase OPH>NEXT-GRID + !
 index phase OPH>INDEX + ! count phase OPH>TICKS + ! ;
: OPH-SCALE! { scale at phase -- }
 phase OPH-CHECK DROP scale OPH-SCALE-CHECK
 at phase OPH-BEFORE scale phase OPH>SCALE + ! ;
: OPH-SAMPLE { at phase | next index count due -- native-due }
 phase OPH-CHECK DROP at phase OPH-TIME-CHECK
 phase OPH>NEXT-GRID + @ TO next at next <> IF OPH-ORDER-ERROR THROW THEN
 TIME-MAX next - 4 < IF TIME-RANGE-ERROR THROW THEN
 phase OPH>INDEX + @ TO index phase OPH>TICKS + @ TO count
 index phase OPH>SCALE + @ 3 * MOD 0= TO due
 due IF count TIME-MAX = IF TIME-RANGE-ERROR THROW THEN count 1+ TO count THEN
 at phase OPH>NOW + ! next 4 + phase OPH>NEXT-GRID + !
 index 1+ OPH-INDEX-MASK AND phase OPH>INDEX + ! count phase OPH>TICKS + ! due ;
: OPH-NEXT-NATIVE@ { phase | index repeat distance -- at }
 phase OPH-CHECK DROP phase OPH>INDEX + @ TO index phase OPH>SCALE + @ 3 * TO repeat
 repeat index repeat MOD - repeat MOD OPH-INDEX-MODULUS index - MIN TO distance
 distance TIME-MAX phase OPH>NEXT-GRID + @ - 4 / > IF TIME-RANGE-ERROR THROW THEN
 phase OPH>NEXT-GRID + @ distance 4 * + ;
: OPH-WARM-RESET ( at phase -- ) OPH-BEFORE ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
