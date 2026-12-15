\ D88 header parser. New Forth code under MIT; see LICENSE.
\ Format references only (no C/C++ source code imported):
\ MAME 922fe7634458e210f17941c021cf597fa391323e, BSD-3-Clause,
\ Miodrag Milanovic / Olivier Galibert:
\ https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/lib/formats/d88_dsk.cpp
\ QUASI88 b74475c0ad245b2f45cbd1737f9223f175dc3152 (root BSD-3-Clause):
\ https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/drive.h
\ https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/image.c
BASE @ DECIMAL
VOCABULARY PC88-D88
ALSO PC88-D88 DEFINITIONS

688 CONSTANT D88-HEADER-BYTES
17 CONSTANT D88-LABEL-BYTES
164 CONSTANT D88-TRACK-COUNT
-4640 CONSTANT D88-HEADER-ERROR
-4641 CONSTANT D88-TRACK-ERROR
-4642 CONSTANT D88-STATE-ERROR

0 CONSTANT D88>IMAGE
1 CELLS CONSTANT D88>SIZE
2 CELLS CONSTANT D88>PROTECT
3 CELLS CONSTANT D88>TYPE
4 CELLS CONSTANT D88>VALID
5 CELLS CONSTANT D88>TRACKS
D88>TRACKS D88-TRACK-COUNT CELLS + CONSTANT D88>LABEL
D88>LABEL D88-LABEL-BYTES + ALIGNED CONSTANT D88-CONTEXT-BYTES

: D88-LE32@ ( addr -- u )
 DUP C@ OVER 1+ C@ 8 LSHIFT OR OVER 2 + C@ 16 LSHIFT OR
 SWAP 3 + C@ 24 LSHIFT OR ;
: D88-RESET ( context -- ) D88-CONTEXT-BYTES ERASE ;
: D88-HEADER-VALID? ( context -- flag ) D88>VALID + @ 0<> ;
: D88-REQUIRE-HEADER ( context -- context )
 DUP D88-HEADER-VALID? 0= IF D88-STATE-ERROR THROW THEN ;
: D88-IMAGE-ADDR ( context -- addr ) D88-REQUIRE-HEADER D88>IMAGE + @ ;
: D88-IMAGE-SIZE ( context -- bytes ) D88-REQUIRE-HEADER D88>SIZE + @ ;
: D88-PROTECT@ ( context -- byte ) D88-REQUIRE-HEADER D88>PROTECT + @ ;
: D88-TYPE@ ( context -- byte ) D88-REQUIRE-HEADER D88>TYPE + @ ;
: D88-LABEL { context | length -- c-addr u }
 context D88-REQUIRE-HEADER DROP 0 TO length
 BEGIN length D88-LABEL-BYTES < WHILE
  context D88>LABEL + length + C@ 0= IF context D88>LABEL + length EXIT THEN
  length 1+ TO length
 REPEAT context D88>LABEL + D88-LABEL-BYTES ;
: D88-TRACK-OFFSET { track context -- offset }
 context D88-REQUIRE-HEADER DROP
 track 0 D88-TRACK-COUNT WITHIN 0= IF D88-TRACK-ERROR THROW THEN
 context D88>TRACKS + track CELLS + @ ;
: D88-TRACK-ADDRESS { track context -- addr|0 }
 track context D88-TRACK-OFFSET DUP IF context D88-IMAGE-ADDR + THEN ;

\ The caller owns two non-overlapping memory regions: image/available and
\ context/D88-CONTEXT-BYTES. Keep image memory alive while using track addresses.
\ This validates only the header. Sectors and media compatibility are later
\ checks. Zero offsets are unused; nonzero offsets must point inside the image
\ beyond its header. Duplicate or unordered offsets are not rejected.
\ A declaration smaller than available is allowed for concatenated images.
\ Protect/type bytes are preserved without normalizing bit interpretations.
: D88-PARSE-HEADER { image available context | size offset -- }
 context D88-RESET
 available D88-HEADER-BYTES < IF D88-HEADER-ERROR THROW THEN
 image 28 + D88-LE32@ TO size
 size D88-HEADER-BYTES < size available > OR IF D88-HEADER-ERROR THROW THEN
 D88-TRACK-COUNT 0 DO
  image 32 + I 4 * + D88-LE32@ TO offset
  offset IF
   offset D88-HEADER-BYTES < offset size >= OR IF D88-HEADER-ERROR THROW THEN
  THEN
 LOOP
 \ Publish only after every header field and offset has been checked.
 image context D88>IMAGE + ! size context D88>SIZE + !
 image 26 + C@ context D88>PROTECT + !
 image 27 + C@ context D88>TYPE + !
 image context D88>LABEL + D88-LABEL-BYTES MOVE
 D88-TRACK-COUNT 0 DO
  image 32 + I 4 * + D88-LE32@ context D88>TRACKS + I CELLS + !
 LOOP
 TRUE context D88>VALID + ! ;

PREVIOUS DEFINITIONS
BASE !
