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
\ Non-SSG/non-LFO OPN compute_volume semantics translated from fixed ymfm.
\ Independent Forth API and connection: project MIT; see FM_OPERATOR.md.
[UNDEFINED] PC88-FM-ENVELOPE [IF] INCLUDE ./fm-envelope.fs [THEN]
[UNDEFINED] PC88-FM-TABLES [IF] INCLUDE ./fm-tables.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FM-OPERATOR
ALSO PC88-FM ALSO PC88-FM-PHASE ALSO PC88-FM-ENVELOPE ALSO PC88-FM-TABLES ALSO PC88-FM-OPERATOR DEFINITIONS
: FM-OPERATOR-QUIET? { ch slot fm -- flag }
 ch slot fm FM-EG-VALIDATE-OP ch slot fm FM-EG-ATTEN@ 896 > ;
: FM-OPERATOR-ATTEN@ { ch slot fm -- attenuation }
 ch slot fm FM-EG-VALIDATE-OP
 ch slot fm FM-SSG-ATTEN@ ch slot fm FM-TL@ 3 LSHIFT + 1023 MIN ;
: FM-OPERATOR-SAMPLE { phase ch slot fm | wave value -- signed14 }
 ch slot fm FM-OPERATOR-QUIET? IF 0 EXIT THEN
 phase FM-WAVE@ TO wave
 wave 32767 AND ch slot fm FM-OPERATOR-ATTEN@ 2 LSHIFT + FM-ATTEN>VOLUME TO value
 wave 32768 AND IF value NEGATE ELSE value THEN ;
: FM-OPERATOR-OUTPUT { ch slot fm -- signed14 }
 ch slot fm FM-PHASE-INDEX@ ch slot fm FM-OPERATOR-SAMPLE ;
: FM-OPERATOR-CLOCK ( fm -- ) DUP FM-EG-PREPARE DUP FM-EG-CLOCK FM-PHASE-CLOCK-ALL ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
