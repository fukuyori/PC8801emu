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
\ Envelope clock/shape volume translated from fixed ymfm
\ 7c14828549bcfc0fde5347aa32518eb25386d68b ymfm_ssg.cpp/.h.
\ BSD-3-Clause, Copyright (c) 2021, Aaron Giles. All rights reserved.
\ Caller-owned layout and borrowed-register API: project MIT.
[UNDEFINED] PC88-SSG [IF] INCLUDE ./ssg-tone.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-SSG-ENVELOPE
ALSO PC88-SSG ALSO PC88-SSG-ENVELOPE DEFINITIONS
0 CONSTANT SE>MARK
1 CELLS CONSTANT SE>REGS
2 CELLS CONSTANT SE>COUNT
3 CELLS CONSTANT SE>STATE
4 CELLS CONSTANT /SSG-ENVELOPE
: SSG-ENVELOPE-CHECK ( envelope -- envelope )
 DUP 0= IF SSG-STATE-ERROR THROW THEN
 DUP SE>MARK + @ OVER <> IF SSG-STATE-ERROR THROW THEN ;
: SSG-ENVELOPE-INIT { regs envelope -- }
 regs 0= envelope 0= OR IF SSG-STATE-ERROR THROW THEN
 envelope /SSG-ENVELOPE ERASE envelope envelope SE>MARK + ! regs envelope SE>REGS + ! ;
: SSG-ENVELOPE-RESET ( envelope -- )
 SSG-ENVELOPE-CHECK SE>COUNT + 2 CELLS ERASE ;
: SSG-ENVELOPE-RETRIGGER ( envelope -- ) SSG-ENVELOPE-CHECK SE>STATE + 0 SWAP ! ;
: SSG-ENVELOPE-COUNT@ ( envelope -- count ) SSG-ENVELOPE-CHECK SE>COUNT + @ ;
: SSG-ENVELOPE-STATE@ ( envelope -- state ) SSG-ENVELOPE-CHECK SE>STATE + @ ;
: SSG-ENVELOPE-PERIOD@ ( envelope -- period )
 SSG-ENVELOPE-CHECK SE>REGS + @ 11 + DUP C@ SWAP 1+ C@ 8 LSHIFT OR ;
: SSG-ENVELOPE-CLOCK { envelope | count -- }
 envelope SSG-ENVELOPE-COUNT@ 1+ TO count
 count envelope SSG-ENVELOPE-PERIOD@ >= IF
  envelope SE>STATE + DUP @ 1+ $FFFFFFFF AND SWAP ! 0 TO count
 THEN count envelope SE>COUNT + ! ;
\ Like native output(), this call may clamp a holding state to 32.
: SSG-ENVELOPE-VOLUME { envelope | state shape cont attack alternate hold -- level }
 envelope SSG-ENVELOPE-STATE@ TO state
 envelope SE>REGS + @ 13 + C@ TO shape
 shape 3 RSHIFT 1 AND TO cont shape 2 RSHIFT 1 AND TO attack
 shape 1 RSHIFT 1 AND TO alternate shape 1 AND TO hold
 hold cont 1 XOR OR state 32 >= AND IF
  32 envelope SE>STATE + ! attack alternate XOR cont AND IF 31 ELSE 0 THEN
 ELSE
  alternate IF attack state 5 RSHIFT 1 AND XOR TO attack THEN
  state 31 AND attack IF 0 ELSE 31 THEN XOR
 THEN ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
