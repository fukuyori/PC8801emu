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
\ Tone clock, register decoding and amplitude lookup translated from
\ ymfm 7c14828549bcfc0fde5347aa32518eb25386d68b, ymfm_ssg.cpp/.h.
\ BSD-3-Clause, Copyright (c) 2021, Aaron Giles. All rights reserved.
\ Full conditions and disclaimer: vendor/ymfm/LICENSE.
\ Caller-owned layout and borrowed-register API: project MIT.
BASE @ DECIMAL
VOCABULARY PC88-SSG
ALSO PC88-SSG DEFINITIONS
-9070 CONSTANT SSG-STATE-ERROR
-9071 CONSTANT SSG-ARGUMENT-ERROR
-9072 CONSTANT SSG-UNSUPPORTED-ERROR
0 CONSTANT SSG>MARK
1 CELLS CONSTANT SSG>REGS
2 CELLS CONSTANT SSG>COUNTS
5 CELLS CONSTANT SSG>STATES
8 CELLS CONSTANT /SSG-TONE
CREATE SSG-AMPLITUDES
 0 , 32 , 78 , 141 , 178 , 222 , 262 , 306 ,
 369 , 441 , 509 , 585 , 701 , 836 , 965 , 1112 ,
 1334 , 1595 , 1853 , 2146 , 2576 , 3081 , 3576 , 4135 ,
 5000 , 6006 , 7023 , 8155 , 9963 , 11976 , 14132 , 16382 ,
: SSG-CHECK ( ssg -- ssg )
 DUP 0= IF SSG-STATE-ERROR THROW THEN
 DUP SSG>MARK + @ OVER <> IF SSG-STATE-ERROR THROW THEN ;
: SSG-CHANNEL-CHECK ( channel -- )
 0 3 WITHIN 0= IF SSG-ARGUMENT-ERROR THROW THEN ;
: SSG-REG@ { reg ssg -- byte }
 ssg SSG-CHECK DROP reg 0 16 WITHIN 0= IF SSG-ARGUMENT-ERROR THROW THEN
 ssg SSG>REGS + @ reg + C@ ;
: SSG-TONE-INIT { regs ssg -- }
 regs 0= ssg 0= OR IF SSG-STATE-ERROR THROW THEN
 ssg /SSG-TONE ERASE ssg ssg SSG>MARK + ! regs ssg SSG>REGS + ! ;
: SSG-TONE-RESET ( ssg -- )
 SSG-CHECK SSG>COUNTS + 6 CELLS ERASE ;
: SSG-TONE-PERIOD@ { channel ssg -- period }
 channel SSG-CHANNEL-CHECK
 channel 2 * ssg SSG-REG@ channel 2 * 1+ ssg SSG-REG@ 15 AND 8 LSHIFT OR ;
: SSG-TONE-COUNT@ { channel ssg -- count }
 channel SSG-CHANNEL-CHECK ssg SSG-CHECK SSG>COUNTS + channel CELLS + @ ;
: SSG-TONE-STATE@ { channel ssg -- bit }
 channel SSG-CHANNEL-CHECK ssg SSG-CHECK SSG>STATES + channel CELLS + @ ;
: SSG-TONE-CLOCK { ssg | count -- }
 ssg SSG-CHECK DROP
 3 0 DO
  I ssg SSG-TONE-COUNT@ 1+ TO count
  count I ssg SSG-TONE-PERIOD@ >= IF
   0 TO count I ssg SSG-TONE-STATE@ 1 XOR ssg SSG>STATES + I CELLS + !
  THEN count ssg SSG>COUNTS + I CELLS + !
 LOOP ;
: SSG-OUTPUT { noise envelope channel ssg | mixer volume -- amplitude }
 channel SSG-CHANNEL-CHECK ssg SSG-CHECK DROP
 noise 0 2 WITHIN envelope 0 32 WITHIN AND 0= IF SSG-ARGUMENT-ERROR THROW THEN
 channel 8 + ssg SSG-REG@ TO volume
 7 ssg SSG-REG@ TO mixer
 mixer channel RSHIFT 1 AND channel ssg SSG-TONE-STATE@ OR
 mixer channel 3 + RSHIFT 1 AND noise OR AND 0= IF 0 EXIT THEN
 volume 16 AND IF envelope ELSE volume 15 AND 2 * DUP IF 1 OR THEN THEN
 CELLS SSG-AMPLITUDES + @ ;
: SSG-FIXED-OUTPUT { noise channel ssg -- amplitude }
 channel SSG-CHANNEL-CHECK channel 8 + ssg SSG-REG@ 16 AND
 IF SSG-UNSUPPORTED-ERROR THROW THEN noise 0 channel ssg SSG-OUTPUT ;
PREVIOUS DEFINITIONS
BASE !
