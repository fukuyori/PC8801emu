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
\ 2. Redistributions in binary form must reproduce the above copyright notice,
\    this list of conditions and the following disclaimer in the documentation
\    and/or other materials provided with the distribution.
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
\ Bus semantics translated from fixed ymfm 7c14828549bcfc0fde5347aa32518eb25386d68b
\ ymfm_opn.cpp / ymfm_ssg.cpp / ymfm_ssg.h. Local layout/API: project MIT.
[UNDEFINED] PC88-FM [IF] INCLUDE ./fm-state.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-OPN
ALSO PC88-FM ALSO PC88-OPN DEFINITIONS
-9010 CONSTANT OPN-STATE-ERROR
-9011 CONSTANT OPN-TIME-ERROR
-9012 CONSTANT OPN-ARGUMENT-ERROR
9223372036854775807 CONSTANT OPN-TIME-MAX
0 CONSTANT OPN>MARK
1 CELLS CONSTANT OPN>FM
2 CELLS CONSTANT OPN>ADDRESS
3 CELLS CONSTANT OPN>PRESCALE
4 CELLS CONSTANT OPN>NOW
5 CELLS CONSTANT OPN>BUSY-END
6 CELLS CONSTANT OPN>STATUS
7 CELLS CONSTANT OPN>INPUT-A
8 CELLS CONSTANT OPN>INPUT-B
9 CELLS CONSTANT OPN>OUTPUT-A
10 CELLS CONSTANT OPN>OUTPUT-B
11 CELLS CONSTANT OPN>SSG
OPN>SSG 16 + CONSTANT /OPN
: OPN-CHECK ( opn -- opn )
 DUP 0= IF OPN-STATE-ERROR THROW THEN
 DUP OPN>MARK + @ OVER <> IF OPN-STATE-ERROR THROW THEN ;
: OPN-TIME-CHECK { now opn -- }
 opn OPN-CHECK DROP
 now 0< now opn OPN>NOW + @ < OR IF OPN-TIME-ERROR THROW THEN ;
: OPN-INIT { fm opn -- }
 fm 0= opn 0= OR IF OPN-STATE-ERROR THROW THEN
 opn /OPN ERASE opn opn OPN>MARK + ! fm opn OPN>FM + !
 6 opn OPN>PRESCALE + ! ;
: OPN-BUS-WARM-RESET ( opn -- )
 OPN-CHECK DUP OPN>SSG + 16 ERASE 0 SWAP OPN>STATUS + ! ;
: OPN-WARM-RESET { opn | fm -- }
 opn OPN-CHECK DROP opn OPN>FM + @ TO fm
 fm FM-WARM-RESET
 opn OPN-BUS-WARM-RESET ;
: OPN-ADDRESS@ ( opn -- byte ) OPN-CHECK OPN>ADDRESS + @ ;
: OPN-PRESCALE@ ( opn -- scale ) OPN-CHECK OPN>PRESCALE + @ ;
: OPN-FM-DIVIDER ( opn -- clocks ) OPN-PRESCALE@ 12 * ;
: OPN-SSG-CLOCK-RATIO ( opn -- numerator denominator )
 OPN-PRESCALE@ CASE 6 OF 1 2 ENDOF 3 OF 1 1 ENDOF 2 OF 2 1 ENDOF ENDCASE ;
: OPN-SSG-REG@ { reg opn -- byte }
 opn OPN-CHECK DROP
 reg 0 16 WITHIN 0= IF OPN-ARGUMENT-ERROR THROW THEN opn OPN>SSG + reg + C@ ;
: OPN-INPUTS! { port-a port-b opn -- }
 opn OPN-CHECK DROP port-a opn OPN>INPUT-A + ! port-b opn OPN>INPUT-B + ! ;
: OPN-OUTPUTS! { port-a port-b opn -- }
 opn OPN-CHECK DROP port-a opn OPN>OUTPUT-A + ! port-b opn OPN>OUTPUT-B + ! ;
\ Injection point only: timer progression and IRQ are implemented separately.
: OPN-STATUS-FLAGS! ( flags opn -- ) OPN-CHECK OPN>STATUS + SWAP 3 AND SWAP ! ;
: OPN-ADDRESS! { value now opn -- }
 now opn OPN-TIME-CHECK value 255 AND TO value
 value opn OPN>ADDRESS + !
 value CASE
  $2D OF 6 opn OPN>PRESCALE + ! ENDOF
  $2E OF opn OPN-PRESCALE@ 6 = IF 3 opn OPN>PRESCALE + ! THEN ENDOF
  $2F OF 2 opn OPN>PRESCALE + ! ENDOF
 ENDCASE now opn OPN>NOW + ! ;
: OPN-PORT-OUTPUT? { port opn -- flag }
 7 opn OPN-SSG-REG@ 1 port 6 + LSHIFT AND 0<> ;
: OPN-DATA@ { now opn | reg value callback -- byte }
 now opn OPN-TIME-CHECK opn OPN-ADDRESS@ TO reg 0 TO value
 reg 16 < IF
  reg 14 >= IF
   reg 14 - opn OPN-PORT-OUTPUT? 0= IF
    opn OPN>INPUT-A + reg 14 - CELLS + @ TO callback
    callback IF now opn callback EXECUTE 255 AND ELSE 255 THEN TO value
   ELSE reg opn OPN-SSG-REG@ TO value THEN
  ELSE reg opn OPN-SSG-REG@ TO value THEN
 THEN
 now opn OPN>NOW + ! value ;
: OPN-STATUS@ { now opn -- byte }
 now opn OPN-TIME-CHECK now opn OPN>NOW + !
 opn OPN>STATUS + @ now opn OPN>BUSY-END + @ < IF 128 OR THEN ;
: OPN-DATA-DEADLINE { now opn | busy -- deadline }
 now opn OPN-TIME-CHECK opn OPN-PRESCALE@ 32 * TO busy
 now OPN-TIME-MAX busy - > IF OPN-TIME-ERROR THROW THEN now busy + ;
\ Internal commit pieces: no callback is invoked before the whole bus state exists.
: OPN-DATA-APPLY { value reg opn | callback -- output-xt }
 0 TO callback
 reg 16 < IF
  value opn OPN>SSG + reg + C!
  reg 14 >= IF reg 14 - opn OPN-PORT-OUTPUT? IF
   opn OPN>OUTPUT-A + reg 14 - CELLS + @ TO callback
  THEN THEN
 ELSE value reg opn OPN>FM + @ FM-WRITE THEN callback ;
: OPN-DATA-FINISH { now deadline opn -- }
 deadline opn OPN>BUSY-END + ! now opn OPN>NOW + ! ;
: OPN-DATA! { value now opn | deadline callback -- }
 now opn OPN-DATA-DEADLINE TO deadline value 255 AND TO value
 value opn OPN-ADDRESS@ opn OPN-DATA-APPLY TO callback
 now deadline opn OPN-DATA-FINISH
 \ External observer failure preserves latch/FM, BUSY and time.
 callback IF value now opn callback EXECUTE THEN ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
