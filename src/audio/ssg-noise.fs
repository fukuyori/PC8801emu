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
\ BSD-3-Clause, Copyright (c) 2021, Aaron Giles. All rights reserved.
\ Noise clock translated from fixed ymfm 7c14828549bcfc0fde5347aa32518eb25386d68b
\ ymfm_ssg.cpp. Full conditions and disclaimer follow below.
[UNDEFINED] PC88-SSG [IF] INCLUDE ./ssg-tone.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-SSG-NOISE
ALSO PC88-SSG ALSO PC88-SSG-NOISE DEFINITIONS
0 CONSTANT SN>MARK
1 CELLS CONSTANT SN>REGS
2 CELLS CONSTANT SN>COUNT
3 CELLS CONSTANT SN>STATE
4 CELLS CONSTANT /SSG-NOISE
: SSG-NOISE-CHECK ( noise -- noise )
 DUP 0= IF SSG-STATE-ERROR THROW THEN
 DUP SN>MARK + @ OVER <> IF SSG-STATE-ERROR THROW THEN ;
: SSG-NOISE-INIT { regs noise -- }
 regs 0= noise 0= OR IF SSG-STATE-ERROR THROW THEN
 noise /SSG-NOISE ERASE noise noise SN>MARK + ! regs noise SN>REGS + !
 1 noise SN>STATE + ! ;
: SSG-NOISE-RESET ( noise -- )
 SSG-NOISE-CHECK DUP SN>COUNT + 0 SWAP ! SN>STATE + 1 SWAP ! ;
: SSG-NOISE-COUNT@ ( noise -- count ) SSG-NOISE-CHECK SN>COUNT + @ ;
: SSG-NOISE-STATE@ ( noise -- state ) SSG-NOISE-CHECK SN>STATE + @ ;
: SSG-NOISE-BIT@ ( noise -- bit ) SSG-NOISE-STATE@ 1 AND ;
: SSG-NOISE-PERIOD@ ( noise -- value ) SSG-NOISE-CHECK SN>REGS + @ 6 + C@ 31 AND ;
: SSG-NOISE-CLOCK { noise | count state -- }
 noise SSG-NOISE-COUNT@ 1+ TO count
 count 1 RSHIFT noise SSG-NOISE-PERIOD@ >= count 1 <> AND IF
  noise SSG-NOISE-STATE@ TO state
  state 1 RSHIFT state state 3 RSHIFT XOR 1 AND 16 LSHIFT OR noise SN>STATE + !
  0 TO count
 THEN count noise SN>COUNT + ! ;
PREVIOUS PREVIOUS DEFINITIONS
BASE !
