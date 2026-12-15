INCLUDE ./../../src/ppi.fs
INCLUDE ./../support/assert.fs
ALSO PC88-PPI ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /PPI ALLOT $5678 , GUARDED CELL+ CONSTANT A
CREATE PPI-B /PPI ALLOT CREATE SAVED /PPI ALLOT
VARIABLE EVENTS VARIABLE LAST-VALUE VARIABLE LAST-MASK VARIABLE LAST-PORT
: OBSERVE { value mask port ppi -- }
 value LAST-VALUE ! mask LAST-MASK ! port LAST-PORT ! 1 EVENTS +! ;
: FRESH { control -- } A PPI-INIT PPI-B PPI-INIT control A PPI-MODE! ;
: FLAG? { port field expected -- }
 port field A PPI-FLAG@ expected S" handshake state" CHECK ;
: IRQ? { port expected -- } port A PPI-INTR@ expected S" gated interrupt output" CHECK ;
: PC? { mask expected -- } 2 A PPI-READ mask AND expected S" CPU C read exposes handshake status and INTE" CHECK ;
: PIN! { mask high -- }
 2 A PPI-INPUT@ mask INVERT AND high IF mask OR THEN 2 A PPI-INPUT! ;
: ENABLE { bit high -- } bit 2 * high 0<> 1 AND OR A PPI-BSR! ;
: INPUT-CASE { control port data | strobe ibf intr -- }
 control FRESH
 port 0= IF 16 TO strobe 32 TO ibf 8 TO intr ELSE 4 TO strobe 2 TO ibf 1 TO intr THEN
 port 0 IRQ? port PPI>IBF 0 FLAG?
 port 0= IF 4 ELSE 2 THEN TRUE ENABLE
 strobe strobe PC? port 0 IRQ?
 data port A PPI-INPUT! strobe FALSE PIN!
 port PPI>IBF 1 FLAG? port 0 IRQ?
 ibf strobe OR ibf strobe OR PC?
 \ The low-level strobe is transparent; rising STB freezes the last byte.
 data 255 XOR port A PPI-INPUT!
 strobe TRUE PIN! port 1 IRQ?
 intr intr PC?
 data port A PPI-INPUT!
 $77 port A PPI-WRITE
 port A PPI-OUTPUT@ 0 S" CPU write to strobed input is ignored" CHECK
 port 0= IF 4 ELSE 2 THEN FALSE ENABLE port 0 IRQ?
 port 0= IF 4 ELSE 2 THEN TRUE ENABLE port 1 IRQ?
 port A PPI-READ data 255 XOR S" rising STB freezes input independently of current data pins" CHECK
 port PPI>IBF 0 FLAG? port 0 IRQ?
 port A PPI-READ 0 S" read clears input latch under documented compatibility policy" CHECK
 ibf intr OR 0 PC?
 strobe TRUE PIN! port PPI>IBF 0 FLAG? ;
: OUTPUT-CASE { control port data | ack obf intr -- }
 control FRESH
 port 0= IF 64 TO ack 128 TO obf 8 TO intr ELSE 4 TO ack 2 TO obf 1 TO intr THEN
 port PPI>OBF 1 FLAG? port 0 IRQ?
 port 0= IF 6 ELSE 2 THEN TRUE ENABLE
 port 1 IRQ?
 data port A PPI-WRITE port PPI>OBF 0 FLAG? port 0 IRQ?
 port A PPI-READ data S" strobed output read returns CPU latch" CHECK
 obf intr OR 0 PC?
 ack FALSE PIN! port PPI>OBF 1 FLAG? port 0 IRQ?
 obf obf PC?
 ack TRUE PIN! port 1 IRQ? intr intr PC?
 port 0= IF 6 ELSE 2 THEN FALSE ENABLE port 0 IRQ?
 port 0= IF 6 ELSE 2 THEN TRUE ENABLE port 1 IRQ?
 ack FALSE PIN! port 0 IRQ? ack TRUE PIN! port 1 IRQ?
 data 255 XOR port A PPI-WRITE port 0 IRQ? port PPI>OBF 0 FLAG?
 port A PPI-OUTPUT@ data 255 XOR S" subsequent write commits new output and clears request" CHECK ;
: TEST-BYTES ( -- )
 256 0 DO
  $B0 0 I INPUT-CASE $86 1 I INPUT-CASE
  $A0 0 I OUTPUT-CASE $84 1 I OUTPUT-CASE
 LOOP ;
: TEST-COMBINATION ( -- )
 $B6 FRESH 4 TRUE ENABLE 2 TRUE ENABLE
 $12 0 A PPI-INPUT! $34 1 A PPI-INPUT!
 16 FALSE PIN! 4 FALSE PIN! 0 0 IRQ? 1 0 IRQ?
 16 TRUE PIN! 0 1 IRQ? 1 0 IRQ?
 4 TRUE PIN! 0 1 IRQ? 1 1 IRQ?
 0 A PPI-READ $12 S" combined A input" CHECK 0 0 IRQ? 1 1 IRQ?
 1 A PPI-READ $34 S" combined B input" CHECK 1 0 IRQ?
 $A4 FRESH 6 TRUE ENABLE 2 TRUE ENABLE
 $56 0 A PPI-WRITE $78 1 A PPI-WRITE
 64 FALSE PIN! 4 FALSE PIN! 64 TRUE PIN! 0 1 IRQ? 1 0 IRQ?
 4 TRUE PIN! 1 1 IRQ?
 $AA 0 A PPI-WRITE 0 0 IRQ? 1 1 IRQ?
 $B4 0 22 INPUT-CASE $B4 1 33 OUTPUT-CASE
 $A6 0 44 OUTPUT-CASE $A6 1 55 INPUT-CASE ;
: TEST-LOW-READ ( -- )
 $B0 FRESH 4 TRUE ENABLE $61 0 A PPI-INPUT! 16 FALSE PIN!
 0 A PPI-READ $61 S" CPU read while STB low consumes current captured byte" CHECK
 0 PPI>IBF 0 FLAG? 0 0 IRQ?
 $62 0 A PPI-INPUT! 0 PPI>IBF 1 FLAG? 0 0 IRQ?
 16 TRUE PIN! 0 1 IRQ?
 0 A PPI-READ $62 S" still-low STB recaptures on the next external pin update" CHECK ;
\ Independent control-bit calculation: C3 is never free in A mode1.
: FREE-MASK { control | upper lower -- mask }
 control 32 AND IF control 16 AND IF 192 ELSE 48 THEN ELSE 240 THEN TO upper
 control 4 AND IF control 32 AND IF 0 ELSE 8 THEN
 ELSE control 32 AND IF 7 ELSE 15 THEN THEN TO lower upper lower OR ;
: EXPECT-MASK { control | free directions handshake -- mask }
 control FREE-MASK TO free
 control 8 AND IF 0 ELSE 240 THEN control 1 AND IF 0 ELSE 15 THEN OR TO directions
 control 32 AND IF control 16 AND IF 40 ELSE 136 THEN ELSE 0 THEN
 control 4 AND IF 3 OR THEN TO handshake free directions AND handshake OR ;
: TEST-FREE-C ( -- )
 192 128 DO
  I FRESH 0 2 A PPI-INPUT! $FF 2 A PPI-WRITE
  I FREE-MASK A PPI-PC-FREE-MASK S" free C bits follow both independent group modes" CHECK
  2 A PPI-DRIVE-MASK I EXPECT-MASK S" C handshake pins override nibble directions" CHECK
  2 A PPI-DRIVE@ I EXPECT-MASK S" C drive returns mask" CHECK DROP
  8 0 DO
   I 2 * A PPI-BSR! I 2 * 1+ A PPI-BSR!
   2 A PPI-OUTPUT@ 1 I LSHIFT AND 1 I LSHIFT S" BSR retains C latch including handshake bits" CHECK
  LOOP
 LOOP
 $B0 FRESH $FF 2 A PPI-WRITE
 2 A PPI-DRIVE-MASK 239 S" A input handshake reserves C3 while B mode0 outputs C0..2" CHECK
 2 A PPI-READ 8 AND 0 S" C3 read is INTRA, never free B mode0 latch" CHECK ;
: TEST-C-VALUES { | free driven flags pins out expected -- }
 192 128 DO
  I FRESH I FREE-MASK TO free I EXPECT-MASK free AND TO driven
  0 TO flags
  I 32 AND I 16 AND 0= AND IF 128 TO flags THEN
  I 4 AND I 2 AND 0= AND IF flags 2 OR TO flags THEN
  256 0 DO
   I free AND free INVERT $54 AND OR TO pins I 255 XOR TO out
   pins 2 A PPI-INPUT! out 2 A PPI-WRITE
   out driven AND pins free driven INVERT AND AND OR flags OR TO expected
   2 A PPI-READ expected S" all C values combine free input output and handshake status" CHECK
  LOOP
 LOOP ;
: TEST-DIRECT-BSR ( -- )
 $B6 FRESH
 3 TRUE ENABLE 0 1 IRQ? 0 PPI>IBF 0 FLAG?
 0 TRUE ENABLE 1 1 IRQ? 1 PPI>IBF 0 FLAG?
 $FF 2 A PPI-INPUT! 0 0 IRQ? 1 0 IRQ?
 4 TRUE ENABLE 2 TRUE ENABLE
 5 TRUE ENABLE 0 PPI>IBF 1 FLAG? 0 1 IRQ?
 1 TRUE ENABLE 1 PPI>IBF 1 FLAG? 1 1 IRQ?
 5 FALSE ENABLE 0 0 IRQ? 1 FALSE ENABLE 1 0 IRQ?
 $A4 FRESH 6 TRUE ENABLE 2 TRUE ENABLE
 7 FALSE ENABLE 0 PPI>OBF 0 FLAG? 0 0 IRQ?
 1 FALSE ENABLE 1 PPI>OBF 0 FLAG? 1 0 IRQ?
 7 TRUE ENABLE 0 1 IRQ? 1 TRUE ENABLE 1 1 IRQ? ;
VARIABLE BAD-PORT
: BAD-INTR ( -- ) BAD-PORT @ A PPI-INTR@ DROP ;
: NULL-INTR ( -- ) 0 0 PPI-INTR@ DROP ;
: SNAPSHOT ( -- ) A SAVED /PPI MOVE ;
: UNCHANGED ( -- ) A /PPI SAVED /PPI COMPARE 0 S" rejected API keeps full context" CHECK ;
: REENTER ( value mask port ppi -- ) >R 2DROP DROP $FF 2 R> PPI-INPUT! ;
: REENTER-READ ( value mask port ppi -- ) >R 2DROP DROP 0 R> PPI-READ DROP ;
: DROP-STB ( -- ) 16 FALSE PIN! ;
: READ-A ( -- ) 0 A PPI-READ DROP ;
\ Reset and observers retain externally supplied pins, but clear handshake state.
: TEST-RESET-OBSERVER ( -- )
 $B0 FRESH ['] OBSERVE A PPI-OBSERVE! 0 EVENTS !
 $42 0 A PPI-INPUT! 4 TRUE ENABLE 16 FALSE PIN!
 LAST-PORT @ 2 S" changed input handshake publishes C" CHECK
 LAST-MASK @ 239 S" callback gets C handshake output mask" CHECK
 16 TRUE PIN! 0 1 IRQ? 0 A PPI-READ DROP 0 0 IRQ?
 A PPI-B /PPI MOVE SNAPSHOT
 $5A 0 PPI-B PPI-INPUT! UNCHANGED
 ['] REENTER A PPI-OBSERVE!
 ['] DROP-STB CATCH PPI-REENTRY-ERROR S" input handshake observer cannot mutate same context" CHECK
 A PPI>NOTIFYING + @ 0 S" input observer error clears guard" CHECK
 0 PPI>IBF 1 FLAG? 0 0 IRQ? 2 A PPI-INPUT@ 16 AND 0 S" callback failure retains committed low STB" CHECK
 ['] REENTER-READ A PPI-OBSERVE!
 ['] READ-A CATCH PPI-REENTRY-ERROR S" handshake read is mutating and cannot reenter" CHECK
 A PPI>NOTIFYING + @ 0 S" read observer error clears guard" CHECK
 0 PPI>IBF 0 FLAG? A PPI>INPUT-LATCH + @ 0 S" read observer failure retains consumed input state" CHECK
 0 A PPI-OBSERVE! 16 TRUE PIN! $43 0 A PPI-INPUT! 16 FALSE PIN! 16 TRUE PIN!
 0 A PPI-READ $43 S" valid handshake works after callback errors" CHECK
 ['] OBSERVE A PPI-OBSERVE! 0 EVENTS ! A PPI-RESET
 EVENTS @ 3 S" reset republishes all three ports" CHECK
 A PPI-CONTROL@ $9B S" reset exits handshake modes" CHECK
 2 0 DO I PPI>IBF 0 FLAG? I PPI>OBF 1 FLAG? I 0 IRQ?
  I PPI>INTE 0 FLAG? LOOP
 0 A PPI-INPUT@ $43 S" reset preserves external data pins" CHECK
 A PPI>OBSERVER + @ ['] OBSERVE S" reset preserves observer" CHECK
 GUARDED @ $1234 S" leading guard" CHECK GUARDED CELL+ /PPI + @ $5678 S" trailing guard" CHECK ;
TEST-BYTES TEST-COMBINATION TEST-LOW-READ TEST-FREE-C TEST-C-VALUES TEST-DIRECT-BSR
\ Explicit invalid getter tests; use CATCH wrappers with no input stack residue.
$B0 FRESH SNAPSHOT
-1 BAD-PORT ! ' BAD-INTR CATCH PPI-ARGUMENT-ERROR S" negative INTR index" CHECK UNCHANGED
2 BAD-PORT ! ' BAD-INTR CATCH PPI-ARGUMENT-ERROR S" INTR index2 rejected" CHECK UNCHANGED
' NULL-INTR CATCH PPI-STATE-ERROR S" null INTR context" CHECK UNCHANGED
TEST-RESET-OBSERVER TEST-END BYE
