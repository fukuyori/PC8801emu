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
-4643 CONSTANT D88-SECTOR-ERROR
-4644 CONSTANT D88-SECTOR-INDEX-ERROR
-4645 CONSTANT D88-IMAGE-INDEX-ERROR
16 CONSTANT D88-SECTOR-HEADER-BYTES

0 CONSTANT D88>IMAGE
1 CELLS CONSTANT D88>SIZE
2 CELLS CONSTANT D88>PROTECT
3 CELLS CONSTANT D88>TYPE
4 CELLS CONSTANT D88>VALID
5 CELLS CONSTANT D88>TRACKS
D88>TRACKS D88-TRACK-COUNT CELLS + CONSTANT D88>LABEL
D88>LABEL D88-LABEL-BYTES + ALIGNED CONSTANT D88>SECTOR-VALID
D88>SECTOR-VALID CELL+ CONSTANT D88>SECTOR-COUNTS
D88>SECTOR-COUNTS D88-TRACK-COUNT CELLS + CONSTANT D88-CONTEXT-BYTES

: D88-LE16@ ( addr -- u ) DUP C@ SWAP 1+ C@ 8 LSHIFT OR ;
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

\ Sector field layout: fixed QUASI88 drive.h and MAME d88_dsk.cpp above.
\ Count consistency is also described by the public format notes:
\ https://gist.github.com/barbeque/33ee77a440fb9796d309bdc980bb067a
\ The actual LE16 length is used, not 128<<N (N and actual length may differ).
\ A count of zero is allowed for an unformatted track, as emitted by fixed
\ QUASI88 image.c:d88_append_blank. Padding after the declared sectors is allowed.
\ This is structural parsing, not mount/media/density compatibility validation.
\ Image header/sector structure must not change while sector validity is used.
\ Reparse the image header after track-table edits, then revalidate sectors.
: D88-SECTORS-RESET ( context -- )
 DUP D88>SECTOR-VALID + FALSE SWAP !
 D88>SECTOR-COUNTS + D88-TRACK-COUNT CELLS ERASE ;
: D88-SECTORS-VALID? ( context -- flag ) D88>SECTOR-VALID + @ 0<> ;
: D88-REQUIRE-SECTORS ( context -- context )
 D88-REQUIRE-HEADER DUP D88-SECTORS-VALID? 0= IF D88-STATE-ERROR THROW THEN ;
: D88-TRACK-LIMIT { track context | start limit candidate -- offset|0 }
 track context D88-TRACK-OFFSET TO start
 start 0= IF 0 EXIT THEN
 context D88-IMAGE-SIZE TO limit
 D88-TRACK-COUNT 0 DO
  I context D88-TRACK-OFFSET TO candidate
  candidate start > candidate limit < AND IF candidate TO limit THEN
 LOOP limit ;
: D88-SCAN-TRACK { start limit context | base position count bytes header -- count }
 limit start - D88-SECTOR-HEADER-BYTES < IF D88-SECTOR-ERROR THROW THEN
 context D88-IMAGE-ADDR TO base
 base start + 4 + D88-LE16@ TO count
 count 0= IF 0 EXIT THEN
 count limit start - D88-SECTOR-HEADER-BYTES / > IF D88-SECTOR-ERROR THROW THEN
 start TO position
 count 0 DO
  limit position - D88-SECTOR-HEADER-BYTES < IF D88-SECTOR-ERROR THROW THEN
  base position + TO header
  header 4 + D88-LE16@ count <> IF D88-SECTOR-ERROR THROW THEN
  header 14 + D88-LE16@ TO bytes
  bytes limit position - D88-SECTOR-HEADER-BYTES - > IF D88-SECTOR-ERROR THROW THEN
  position D88-SECTOR-HEADER-BYTES + bytes + TO position
 LOOP count ;
: D88-EARLIER-TRACK { before offset context -- track|-1 }
 before 0 ?DO I context D88-TRACK-OFFSET offset = IF I UNLOOP EXIT THEN LOOP -1 ;
: D88-SCAN-SECTORS { context | offset limit count earlier -- }
 context D88-REQUIRE-HEADER DROP
 D88-TRACK-COUNT 0 DO
  I context D88-TRACK-OFFSET TO offset
  offset IF
   I offset context D88-EARLIER-TRACK TO earlier
   earlier 0< IF
    I context D88-TRACK-LIMIT TO limit
    offset limit context D88-SCAN-TRACK TO count
   ELSE context D88>SECTOR-COUNTS + earlier CELLS + @ TO count THEN
   count context D88>SECTOR-COUNTS + I CELLS + !
  THEN
 LOOP TRUE context D88>SECTOR-VALID + ! ;
: D88-VALIDATE-SECTORS { context | failure -- }
 context D88-SECTORS-RESET
 context ['] D88-SCAN-SECTORS CATCH TO failure
 failure IF DROP context D88-SECTORS-RESET failure THROW THEN ;
: D88-TRACK-SECTORS { track context -- count }
 context D88-REQUIRE-SECTORS DROP
 track context D88-TRACK-OFFSET DROP
 context D88>SECTOR-COUNTS + track CELLS + @ ;
\ Sector addresses returned by SECTOR-AT/FIND-CHRN are borrowed handles into
\ that validated, structurally unchanged image. Field accessors do not copy it.
: D88-SECTOR-DATA ( sector -- addr bytes ) DUP D88-SECTOR-HEADER-BYTES + SWAP 14 + D88-LE16@ ;
: D88-SECTOR-COUNT@ ( sector -- count ) 4 + D88-LE16@ ;
: D88-SECTOR-CHRN { sector -- c h r n }
 sector C@ sector 1+ C@ sector 2 + C@ sector 3 + C@ ;
: D88-SECTOR-DENSITY@ ( sector -- byte ) 6 + C@ ;
: D88-SECTOR-DELETED@ ( sector -- byte ) 7 + C@ ;
: D88-SECTOR-STATUS@ ( sector -- byte ) 8 + C@ ;
: D88-NEXT-SECTOR ( sector -- next ) DUP 14 + D88-LE16@ D88-SECTOR-HEADER-BYTES + + ;
: D88-SECTOR-AT { index track context | count sector -- addr }
 track context D88-TRACK-SECTORS TO count
 index 0 count WITHIN 0= IF D88-SECTOR-INDEX-ERROR THROW THEN
 track context D88-TRACK-ADDRESS TO sector
 index 0 ?DO sector D88-NEXT-SECTOR TO sector LOOP sector ;
: D88-CHRN=? { c h r n sector -- flag }
 sector C@ c = sector 1+ C@ h = AND
 sector 2 + C@ r = AND sector 3 + C@ n = AND ;
: D88-FIND-CHRN { c h r n occurrence track context | sector count -- addr|0 }
 occurrence 0< IF D88-SECTOR-INDEX-ERROR THROW THEN
 track context D88-TRACK-SECTORS TO count
 track context D88-TRACK-ADDRESS TO sector
 count 0 ?DO
  c h r n sector D88-CHRN=? IF
   occurrence 0= IF sector UNLOOP EXIT THEN
   occurrence 1- TO occurrence
  THEN
  sector D88-NEXT-SECTOR TO sector
 LOOP 0 ;

\ Concatenation is described by fixed MAME d88_dsk.cpp and by fixed QUASI88
\ image.c:d88_search_image, which advances by each declared image size.
\ The bundle view validates ALL image headers before publishing its index.
\ Every input byte must belong to one declared image; a dangling tail fails.
\ It does not validate sectors in unselected images, nor choose a media type.
\ Bundle/image contexts and input must be separate caller-owned memory. Keep
\ image structure unchanged while these views are valid; reparse after edits.
0 CONSTANT D88>BUNDLE-IMAGE
1 CELLS CONSTANT D88>BUNDLE-LENGTH
2 CELLS CONSTANT D88>BUNDLE-COUNT
3 CELLS CONSTANT D88>BUNDLE-VALID
4 CELLS CONSTANT D88>BUNDLE-SCRATCH
D88>BUNDLE-SCRATCH D88-CONTEXT-BYTES + CONSTANT D88-BUNDLE-BYTES
: D88-BUNDLE-RESET ( bundle -- ) D88-BUNDLE-BYTES ERASE ;
: D88-BUNDLE-VALID? ( bundle -- flag ) D88>BUNDLE-VALID + @ 0<> ;
: D88-REQUIRE-BUNDLE ( bundle -- bundle )
 DUP D88-BUNDLE-VALID? 0= IF D88-STATE-ERROR THROW THEN ;
: D88-SCAN-BUNDLE { image available bundle | offset count scratch size -- }
 available D88-HEADER-BYTES < IF D88-HEADER-ERROR THROW THEN
 bundle D88>BUNDLE-SCRATCH + TO scratch
 0 TO offset 0 TO count
 BEGIN offset available < WHILE
  image offset + available offset - scratch D88-PARSE-HEADER
  scratch D88-IMAGE-SIZE TO size
  offset size + TO offset count 1+ TO count
 REPEAT
 image bundle D88>BUNDLE-IMAGE + !
 available bundle D88>BUNDLE-LENGTH + !
 count bundle D88>BUNDLE-COUNT + !
 TRUE bundle D88>BUNDLE-VALID + ! ;
: D88-PARSE-BUNDLE { image available bundle | failure -- }
 bundle D88-BUNDLE-RESET
 image available bundle ['] D88-SCAN-BUNDLE CATCH TO failure
 failure IF DROP 2DROP bundle D88-BUNDLE-RESET failure THROW THEN ;
: D88-BUNDLE-COUNT ( bundle -- count ) D88-REQUIRE-BUNDLE D88>BUNDLE-COUNT + @ ;
: D88-BUNDLE-OFFSET { index bundle | offset image -- offset }
 bundle D88-REQUIRE-BUNDLE DROP
 index 0 bundle D88-BUNDLE-COUNT WITHIN 0= IF D88-IMAGE-INDEX-ERROR THROW THEN
 bundle D88>BUNDLE-IMAGE + @ TO image 0 TO offset
 index 0 ?DO offset image offset + 28 + D88-LE32@ + TO offset LOOP offset ;
: D88-BUNDLE-IMAGE { index bundle | image -- addr bytes }
 index bundle D88-BUNDLE-OFFSET bundle D88>BUNDLE-IMAGE + @ + TO image
 image image 28 + D88-LE32@ ;
: D88-BUNDLE-SIZE ( index bundle -- bytes ) D88-BUNDLE-IMAGE NIP ;
: D88-BUNDLE-LABEL { index bundle | image length -- c-addr u }
 index bundle D88-BUNDLE-IMAGE DROP TO image 0 TO length
 BEGIN length D88-LABEL-BYTES < WHILE
  image length + C@ 0= IF image length EXIT THEN length 1+ TO length
 REPEAT image D88-LABEL-BYTES ;
\ Selection publishes a HEADER-only image context. Call VALIDATE-SECTORS
\ explicitly when sector access is required; its scope is this selected image.
: D88-SELECT-IMAGE { index bundle context -- }
 context D88-RESET
 index bundle D88-BUNDLE-IMAGE context D88-PARSE-HEADER ;

PREVIOUS DEFINITIONS
BASE !
