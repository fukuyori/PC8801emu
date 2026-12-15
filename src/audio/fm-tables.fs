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
\ Tables and lookup/DAC semantics translated from fixed ymfm; see FM_TABLES.md.
\ Independent Forth API and validation: project MIT.
BASE @ DECIMAL
VOCABULARY PC88-FM-TABLES
ALSO PC88-FM-TABLES DEFINITIONS
-8901 CONSTANT FM-TABLE-ARGUMENT-ERROR
CREATE FM-SIN-TABLE
 2137 , 1731 , 1543 , 1419 , 1326 , 1252 , 1190 , 1137 ,
 1091 , 1050 , 1013 , 979 , 949 , 920 , 894 , 869 ,
 846 , 825 , 804 , 785 , 767 , 749 , 732 , 717 ,
 701 , 687 , 672 , 659 , 646 , 633 , 621 , 609 ,
 598 , 587 , 576 , 566 , 556 , 546 , 536 , 527 ,
 518 , 509 , 501 , 492 , 484 , 476 , 468 , 461 ,
 453 , 446 , 439 , 432 , 425 , 418 , 411 , 405 ,
 399 , 392 , 386 , 380 , 375 , 369 , 363 , 358 ,
 352 , 347 , 341 , 336 , 331 , 326 , 321 , 316 ,
 311 , 307 , 302 , 297 , 293 , 289 , 284 , 280 ,
 276 , 271 , 267 , 263 , 259 , 255 , 251 , 248 ,
 244 , 240 , 236 , 233 , 229 , 226 , 222 , 219 ,
 215 , 212 , 209 , 205 , 202 , 199 , 196 , 193 ,
 190 , 187 , 184 , 181 , 178 , 175 , 172 , 169 ,
 167 , 164 , 161 , 159 , 156 , 153 , 151 , 148 ,
 146 , 143 , 141 , 138 , 136 , 134 , 131 , 129 ,
 127 , 125 , 122 , 120 , 118 , 116 , 114 , 112 ,
 110 , 108 , 106 , 104 , 102 , 100 , 98 , 96 ,
 94 , 92 , 91 , 89 , 87 , 85 , 83 , 82 ,
 80 , 78 , 77 , 75 , 74 , 72 , 70 , 69 ,
 67 , 66 , 64 , 63 , 62 , 60 , 59 , 57 ,
 56 , 55 , 53 , 52 , 51 , 49 , 48 , 47 ,
 46 , 45 , 43 , 42 , 41 , 40 , 39 , 38 ,
 37 , 36 , 35 , 34 , 33 , 32 , 31 , 30 ,
 29 , 28 , 27 , 26 , 25 , 24 , 23 , 23 ,
 22 , 21 , 20 , 20 , 19 , 18 , 17 , 17 ,
 16 , 15 , 15 , 14 , 13 , 13 , 12 , 12 ,
 11 , 10 , 10 , 9 , 9 , 8 , 8 , 7 ,
 7 , 7 , 6 , 6 , 5 , 5 , 5 , 4 ,
 4 , 4 , 3 , 3 , 3 , 2 , 2 , 2 ,
 2 , 1 , 1 , 1 , 1 , 1 , 1 , 1 ,
 0 , 0 , 0 , 0 , 0 , 0 , 0 , 0 ,
CREATE FM-POWER-TABLE
 8168 , 8148 , 8124 , 8104 , 8080 , 8060 , 8040 , 8016 ,
 7996 , 7972 , 7952 , 7932 , 7908 , 7888 , 7864 , 7844 ,
 7824 , 7804 , 7780 , 7760 , 7740 , 7720 , 7696 , 7676 ,
 7656 , 7636 , 7616 , 7592 , 7572 , 7552 , 7532 , 7512 ,
 7492 , 7472 , 7452 , 7432 , 7412 , 7392 , 7372 , 7352 ,
 7332 , 7312 , 7292 , 7272 , 7252 , 7232 , 7212 , 7192 ,
 7176 , 7156 , 7136 , 7116 , 7096 , 7076 , 7060 , 7040 ,
 7020 , 7000 , 6984 , 6964 , 6944 , 6928 , 6908 , 6888 ,
 6868 , 6852 , 6832 , 6816 , 6796 , 6776 , 6760 , 6740 ,
 6724 , 6704 , 6688 , 6668 , 6652 , 6632 , 6616 , 6596 ,
 6580 , 6560 , 6544 , 6524 , 6508 , 6492 , 6472 , 6456 ,
 6436 , 6420 , 6404 , 6384 , 6368 , 6352 , 6336 , 6316 ,
 6300 , 6284 , 6264 , 6248 , 6232 , 6216 , 6200 , 6180 ,
 6164 , 6148 , 6132 , 6116 , 6100 , 6080 , 6064 , 6048 ,
 6032 , 6016 , 6000 , 5984 , 5968 , 5952 , 5936 , 5920 ,
 5904 , 5888 , 5872 , 5856 , 5840 , 5824 , 5808 , 5792 ,
 5776 , 5760 , 5744 , 5732 , 5716 , 5700 , 5684 , 5668 ,
 5652 , 5636 , 5624 , 5608 , 5592 , 5576 , 5564 , 5548 ,
 5532 , 5516 , 5504 , 5488 , 5472 , 5456 , 5444 , 5428 ,
 5412 , 5400 , 5384 , 5368 , 5356 , 5340 , 5328 , 5312 ,
 5296 , 5284 , 5268 , 5256 , 5240 , 5228 , 5212 , 5200 ,
 5184 , 5168 , 5156 , 5144 , 5128 , 5116 , 5100 , 5088 ,
 5072 , 5060 , 5044 , 5032 , 5020 , 5004 , 4992 , 4976 ,
 4964 , 4952 , 4936 , 4924 , 4912 , 4896 , 4884 , 4872 ,
 4856 , 4844 , 4832 , 4820 , 4804 , 4792 , 4780 , 4768 ,
 4752 , 4740 , 4728 , 4716 , 4704 , 4688 , 4676 , 4664 ,
 4652 , 4640 , 4628 , 4616 , 4600 , 4588 , 4576 , 4564 ,
 4552 , 4540 , 4528 , 4516 , 4504 , 4492 , 4480 , 4468 ,
 4456 , 4444 , 4432 , 4420 , 4408 , 4396 , 4384 , 4372 ,
 4360 , 4348 , 4336 , 4324 , 4312 , 4300 , 4288 , 4276 ,
 4264 , 4256 , 4244 , 4232 , 4220 , 4208 , 4196 , 4184 ,
 4176 , 4164 , 4152 , 4140 , 4128 , 4120 , 4108 , 4096 ,
: FM-SIN-ATTEN ( phase -- attenuation )
 DUP 256 AND IF INVERT THEN 255 AND CELLS FM-SIN-TABLE + @ ;
: FM-WAVE@ ( phase -- attenuation-sign ) DUP FM-SIN-ATTEN SWAP 512 AND 6 LSHIFT OR ;
: FM-ATTEN>VOLUME ( attenuation -- volume )
 DUP 0 8192 WITHIN 0= IF FM-TABLE-ARGUMENT-ERROR THROW THEN
 DUP 255 AND CELLS FM-POWER-TABLE + @ SWAP 8 RSHIFT RSHIFT ;
\ The shift is nonnegative. Clear low bits first for signed floor division.
: FM-FLOOR-SHIFT { value shift | divisor -- result }
 1 shift LSHIFT TO divisor value divisor 1- INVERT AND divisor / ;
: FM-DAC-SHIFT ( signed16 -- shift )
 DUP 0< IF INVERT THEN 0 SWAP
 BEGIN DUP 511 > WHILE 2/ SWAP 1+ SWAP REPEAT DROP ;
: FM-DAC-ROUNDTRIP ( value -- value )
 DUP -32768 < IF DROP -32768 EXIT THEN
 DUP 32767 > IF DROP 32767 EXIT THEN
 DUP FM-DAC-SHIFT 1 SWAP LSHIFT 1- INVERT AND ;
: FM-DAC-ENCODE { value | shift -- encoded }
 value -32768 < IF 7168 EXIT THEN
 value 32767 > IF 8191 EXIT THEN
 value FM-DAC-SHIFT TO shift
 value shift FM-FLOOR-SHIFT 1023 AND shift 1+ 10 LSHIFT OR 512 XOR ;
: FM-DAC-DECODE { encoded | value shift -- signed16 }
 encoded 0 8192 WITHIN 0= IF FM-TABLE-ARGUMENT-ERROR THROW THEN
 encoded 7680 XOR TO value value 10 RSHIFT 7 AND TO shift
 value 6 LSHIFT 65535 AND TO value
 value 32768 >= IF value 65536 - TO value THEN
 value shift FM-FLOOR-SHIFT ;
PREVIOUS DEFINITIONS
BASE !
