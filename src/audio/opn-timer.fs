\ BSD 3-Clause License
\
\ Copyright (c) 2021, Aaron Giles
\ All rights reserved.
\
\ Redistribution and use in source and binary forms, with or without
\ modification, are permitted provided that the following conditions are met:
\
\ 1. Redistributions of source code must retain the above copyright notice, this
\    list of conditions and the following disclaimer.
\
\ 2. Redistributions in binary form must reproduce the above copyright notice,
\    this list of conditions and the following disclaimer in the documentation
\    and/or other materials provided with the distribution.
\
\ 3. Neither the name of the copyright holder nor the names of its
\    contributors may be used to endorse or promote products derived from
\    this software without specific prior written permission.
\
\ THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
\ AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
\ IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
\ DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
\ FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
\ DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
\ SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
\ CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
\ OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
\ OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
\ Timer lifecycle translated from fixed ymfm_fm.ipp; independent context/API MIT.
[UNDEFINED] PC88-FM [IF] INCLUDE ./fm-state.fs [THEN]
[UNDEFINED] PC88-OPN-TIMER-TIME [IF] INCLUDE ./timer-time.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN-TIMER
ALSO PC88-FM ALSO PC88-TIME ALSO PC88-OPN-TIMER-TIME ALSO PC88-OPN-TIMER DEFINITIONS
-9101 CONSTANT OPT-STATE-ERROR
-9102 CONSTANT OPT-REENTRY-ERROR
-9103 CONSTANT OPT-TIME-ERROR
0 CONSTANT OPT>MARK
1 CELLS CONSTANT OPT>FM
2 CELLS CONSTANT OPT>NOW
3 CELLS CONSTANT OPT>SCALE
4 CELLS CONSTANT OPT>STATUS
5 CELLS CONSTANT OPT>IRQ
6 CELLS CONSTANT OPT>IRQ-XT
7 CELLS CONSTANT OPT>GUARD
8 CELLS CONSTANT OPT>DEADLINE-A
9 CELLS CONSTANT OPT>DEADLINE-B
10 CELLS CONSTANT OPT>LAST-FM-TICKS
11 CELLS CONSTANT /OPT
: OPT-CHECK ( opt -- opt )
 DUP 0= IF OPT-STATE-ERROR THROW THEN
 DUP OPT>MARK + @ OVER <> IF OPT-STATE-ERROR THROW THEN
 DUP OPT>FM + @ 0= IF OPT-STATE-ERROR THROW THEN ;
: OPT-MUTABLE ( opt -- opt )
 OPT-CHECK DUP OPT>GUARD + @ IF OPT-REENTRY-ERROR THROW THEN ;
: OPT-TIMER-CHECK ( timer -- timer ) DUP 0 2 WITHIN 0= IF OT-ARGUMENT-ERROR THROW THEN ;
: OPT-NOW@ ( opt -- now ) OPT-CHECK OPT>NOW + @ ;
: OPT-SCALE@ ( opt -- scale ) OPT-CHECK OPT>SCALE + @ ;
: OPT-STATUS@ ( opt -- flags ) OPT-CHECK OPT>STATUS + @ ;
: OPT-IRQ@ ( opt -- line ) OPT-CHECK OPT>IRQ + @ ;
: OPT-LAST-FM-TICKS@ ( opt -- count ) OPT-CHECK OPT>LAST-FM-TICKS + @ ;
: OPT-DEADLINE-ADDR { timer opt -- addr }
 timer OPT-TIMER-CHECK CELLS opt OPT>DEADLINE-A + + ;
: OPT-DEADLINE@ { timer opt -- due }
 opt OPT-CHECK DROP timer opt OPT-DEADLINE-ADDR @ ;
: OPT-NEXT-DUE { opt | a b -- due }
 0 opt OPT-DEADLINE@ TO a 1 opt OPT-DEADLINE@ TO b
 a 0< IF b EXIT THEN b 0< IF a EXIT THEN a b MIN ;
: OPT-TIME-CHECK { now opt -- }
 now TIME-NONNEGATIVE DROP now opt OPT-NOW@ < IF OPT-TIME-ERROR THROW THEN ;
: OPT-PERIOD { timer ticks first opt | fm scale -- duration }
 opt OPT>FM + @ TO fm opt OPT>SCALE + @ TO scale
 timer IF 38 fm FM-REG@ scale ticks first OT-B-CLOCKS
 ELSE 36 fm FM-REG@ 37 fm FM-REG@ OT-A-VALUE scale OT-A-CLOCKS THEN ;
\ An observer sees a committed event, not ymfm's intermediate IRQ callback point.
: OPT-IRQ-STATE { opt | old next xt -- }
 opt OPT>IRQ + @ TO old opt OPT>STATUS + @ 0<> 1 AND TO next
 next opt OPT>IRQ + !
 old next <> IF opt OPT>IRQ-XT + @ TO xt
  xt IF next opt OPT>NOW + @ opt xt EXECUTE THEN
 THEN ;
: OPT-IRQ-OBSERVER! { xt opt -- }
 opt OPT-MUTABLE DROP xt opt OPT>IRQ-XT + ! ;
: OPT-PROTECT { arguments xt opt | error -- }
 1 opt OPT>GUARD + ! xt CATCH TO error
 0 opt OPT>GUARD + !
 error IF arguments 0 DO DROP LOOP error THROW THEN ;
: OPT-FIRE { timer opt | due next status fm -- }
 timer opt OPT-DEADLINE-ADDR @ TO due
 due timer opt OPT>LAST-FM-TICKS + @ FALSE opt OPT-PERIOD OT-DEADLINE TO next
 opt OPT>FM + @ TO fm opt OPT>STATUS + @ TO status
 39 fm FM-REG@ 1 timer 2 + LSHIFT AND IF status 1 timer LSHIFT OR TO status THEN
 due opt OPT>NOW + ! next timer opt OPT-DEADLINE-ADDR ! status opt OPT>STATUS + !
 timer fm FM-CSM-TIMER-EXPIRED opt OPT-IRQ-STATE ;
: OPT-ADVANCE-INNER { now opt | a b timer due -- }
 BEGIN
  0 opt OPT-DEADLINE@ TO a 1 opt OPT-DEADLINE@ TO b
  a 0< IF 1 TO timer b TO due
  ELSE b 0< IF 0 TO timer a TO due
  ELSE a b <= IF 0 TO timer a TO due ELSE 1 TO timer b TO due THEN THEN THEN
  due 0< due now > OR IF now opt OPT>NOW + ! EXIT THEN
  timer opt OPT-FIRE
 AGAIN ;
: OPT-ADVANCE-BODY { now opt -- }
 opt OPT-CHECK DROP now opt OPT-TIME-CHECK now opt OPT-ADVANCE-INNER ;
: OPT-INIT { fm opt -- }
 opt 0= IF OPT-STATE-ERROR THROW THEN
 opt OPT>MARK + @ opt = IF opt OPT-MUTABLE DROP THEN
 fm 0= IF OPT-STATE-ERROR THROW THEN
 opt /OPT ERASE opt opt OPT>MARK + ! fm opt OPT>FM + ! 6 opt OPT>SCALE + !
 -1 opt OPT>DEADLINE-A + ! -1 opt OPT>DEADLINE-B + ! fm FM-RESET ;
: OPT-SCALE-BODY { scale now opt -- }
 opt OPT-CHECK DROP scale OT-SCALE-CHECK now opt OPT-TIME-CHECK
 now opt OPT-ADVANCE-INNER scale opt OPT>SCALE + ! ;
: OPT-WRITE-BODY { value reg now ticks opt | a b fm -- }
 opt OPT-CHECK DROP value OT-BYTE-CHECK
 reg 36 40 WITHIN 0= IF OT-ARGUMENT-ERROR THROW THEN
 ticks TIME-NONNEGATIVE DROP ticks opt OPT>LAST-FM-TICKS + @ < IF OPT-TIME-ERROR THROW THEN
 now opt OPT-TIME-CHECK now opt OPT-ADVANCE-INNER
 0 opt OPT-DEADLINE@ TO a 1 opt OPT-DEADLINE@ TO b
 reg 39 = IF
  value 2 AND IF b 0< IF now 1 ticks TRUE opt OPT-PERIOD OT-DEADLINE TO b THEN ELSE -1 TO b THEN
  value 1 AND IF a 0< IF now 0 ticks TRUE opt OPT-PERIOD OT-DEADLINE TO a THEN ELSE -1 TO a THEN
 THEN
 opt OPT>FM + @ TO fm value reg fm FM-WRITE ticks opt OPT>LAST-FM-TICKS + !
 reg 39 = IF
  b opt OPT>DEADLINE-B + ! a opt OPT>DEADLINE-A + !
  opt OPT>STATUS + DUP @ value 4 RSHIFT 3 AND INVERT AND 3 AND SWAP ! opt OPT-IRQ-STATE
 THEN ;
: OPT-WARM-BODY { now opt -- }
 opt OPT-CHECK DROP now opt OPT-TIME-CHECK now opt OPT-ADVANCE-INNER
 opt OPT>FM + @ FM-WARM-RESET
 -1 opt OPT>DEADLINE-A + ! -1 opt OPT>DEADLINE-B + !
 0 opt OPT>STATUS + ! opt OPT-IRQ-STATE ;

: OPT-ADVANCE { now opt -- }
 opt OPT-MUTABLE DROP now opt 2 ['] OPT-ADVANCE-BODY opt OPT-PROTECT ;
: OPT-SCALE! { scale now opt -- }
 opt OPT-MUTABLE DROP scale now opt 3 ['] OPT-SCALE-BODY opt OPT-PROTECT ;
: OPT-WRITE { value reg now ticks opt -- }
 opt OPT-MUTABLE DROP value reg now ticks opt 5 ['] OPT-WRITE-BODY opt OPT-PROTECT ;
: OPT-WARM-RESET { now opt -- }
 opt OPT-MUTABLE DROP now opt 2 ['] OPT-WARM-BODY opt OPT-PROTECT ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
