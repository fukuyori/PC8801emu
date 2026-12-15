INCLUDE ./../../src/crtc.fs
INCLUDE ./../support/assert.fs
ALSO PC88-CRTC ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE GUARDED $1234 , /CRTC ALLOT $5678 ,
GUARDED CELL+ CONSTANT CRTC-A
CREATE CRTC-B /CRTC ALLOT
CREATE SNAPSHOT /CRTC ALLOT
: PREPARE ( -- ) CRTC-A CRTC-INIT CRTC-B CRTC-INIT ;
: FORMAT ( context -- )
 { context -- }
 0 context CRTC-COMMAND!
 $CE context CRTC-DATA! $98 context CRTC-DATA! $6F context CRTC-DATA!
 $58 context CRTC-DATA! $53 context CRTC-DATA! ;
: TEST-INIT-FORMAT ( -- )
 PREPARE GUARDED @ $1234 S" initializer preserves leading guard" CHECK
 GUARDED CELL+ /CRTC + @ $5678 S" initializer preserves trailing guard" CHECK
 CRTC-A CRTC-STATUS-PEEK 0 S" deterministic software init status" CHECK
 $11 CRTC-A CRTC-DATA!
 CRTC-A CRTC>IGNORED-DATA + @ 1 S" data without command ignored" CHECK
 CRTC-A FORMAT
 CRTC-A CRTC>COUNT + @ 5 S" reset consumes five bytes" CHECK
 CRTC-A CRTC>EXPECTED + @ 5 S" reset expected total" CHECK
 0 CRTC-A CRTC-PARAM@ $CE S" first raw format byte" CHECK
 4 CRTC-A CRTC-PARAM@ $53 S" fifth raw format byte" CHECK
 CRTC-A CRTC-COLUMNS 80 S" encoded columns" CHECK
 CRTC-A CRTC-ROWS 25 S" encoded rows" CHECK
 CRTC-A CRTC-SCANLINES 16 S" encoded scanlines independent of row presets" CHECK
 CRTC-A CRTC-VBLANK-ROWS 3 S" encoded vertical blank rows" CHECK
 CRTC-A CRTC-HBLANK-COLUMNS 26 S" encoded horizontal blank columns" CHECK
 CRTC-A CRTC-DMA-CHAR? TRUE S" DMA character mode bit" CHECK
 CRTC-A CRTC-SKIP? FALSE S" skip-line bit" CHECK
 CRTC-A CRTC-CURSOR-MODE 3 S" cursor style and blink bits" CHECK
 CRTC-A CRTC-BLINK-COUNT 48 S" MAME-compatible blink count decode" CHECK
 CRTC-A CRTC-ATTRIBUTE-MODE 2 S" attribute mode bits" CHECK
 CRTC-A CRTC-ATTRIBUTE-SLOTS 20 S" encoded attribute slots" CHECK
 CRTC-A SNAPSHOT /CRTC MOVE $FF CRTC-A CRTC-DATA!
 CRTC-A CRTC>COUNT + @ 5 S" extra data does not advance count" CHECK
 4 CRTC-A CRTC-PARAM@ $53 S" extra byte cannot overwrite format" CHECK
 CRTC-A CRTC>IGNORED-DATA + @ 2 S" ignored extra byte recorded" CHECK
 GUARDED CELL+ /CRTC + @ $5678 S" data parser preserves trailing guard" CHECK ;
: TEST-RAW-LIMITS ( -- )
 0 CRTC-A CRTC-COMMAND! 5 0 DO $1FF CRTC-A CRTC-DATA! LOOP
 CRTC-A CRTC-COLUMNS 129 S" encoded width not renderer-clamped" CHECK
 CRTC-A CRTC-ROWS 64 S" encoded rows not QUASI-preset-clamped" CHECK
 CRTC-A CRTC-SCANLINES 32 S" maximum encoded scanlines" CHECK
 CRTC-A CRTC-VBLANK-ROWS 8 S" maximum encoded vertical blank" CHECK
 CRTC-A CRTC-HBLANK-COLUMNS 33 S" maximum encoded horizontal blank" CHECK
 CRTC-A CRTC-SKIP? TRUE S" skip bit retained" CHECK
 CRTC-A CRTC-ATTRIBUTE-MODE 7 S" unsupported attribute code retained raw" CHECK
 CRTC-A CRTC-ATTRIBUTE-SLOTS 32 S" encoded attribute slots not renderer-clamped" CHECK
 4 CRTC-A CRTC-PARAM@ 255 S" parameter is masked to eight bits" CHECK ;
: TEST-CURSOR-AND-ABORT ( -- )
 PREPARE 0 CRTC-A CRTC-COMMAND!
 $CE CRTC-A CRTC-DATA! $98 CRTC-A CRTC-DATA!
 $81 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC>COUNT + @ 0 S" command interrupts partial parameters" CHECK
 CRTC-A CRTC>EXPECTED + @ 2 S" cursor expects two parameters" CHECK
 CRTC-A CRTC>CURSOR-ON + @ TRUE S" cursor enable from command" CHECK
 $1FF CRTC-A CRTC-DATA! CRTC-A CRTC>CURSOR-X + @ 127 S" cursor X masks seven bits" CHECK
 CRTC-A CRTC>COUNT + @ 1 S" cursor first parameter count" CHECK
 $1FF CRTC-A CRTC-DATA! CRTC-A CRTC>CURSOR-Y + @ 63 S" cursor Y masks six bits" CHECK
 $11 CRTC-A CRTC-DATA! CRTC-A CRTC>CURSOR-Y + @ 63 S" extra cursor parameter ignored" CHECK
 0 CRTC-A CRTC-PARAM@ $CE S" cursor command preserves raw format" CHECK
 1 CRTC-A CRTC-PARAM@ $98 S" partial format second byte retained" CHECK
 2 CRTC-A CRTC-PARAM@ 0 S" missing format byte remains previous value" CHECK
 $80 CRTC-A CRTC-COMMAND! 12 CRTC-A CRTC-DATA! 34 CRTC-A CRTC-DATA!
 CRTC-A CRTC>CURSOR-ON + @ FALSE S" hidden cursor retains separate visibility" CHECK
 CRTC-A CRTC>CURSOR-X + @ 12 S" hidden cursor X still accepted" CHECK
 CRTC-A CRTC>CURSOR-Y + @ 34 S" hidden cursor Y still accepted" CHECK
 0 CRTC-A CRTC-COMMAND! $22 CRTC-A CRTC-DATA!
 $121 CRTC-A CRTC-COMMAND! $99 CRTC-A CRTC-DATA!
 CRTC-A CRTC>EXPECTED + @ 0 S" start command aborts parameter reception" CHECK
 CRTC-A CRTC>COUNT + @ 0 S" ignored data after start leaves count zero" CHECK
 0 CRTC-A CRTC-PARAM@ $22 S" aborted format retains accepted bytes" CHECK
 CRTC-A CRTC>COMMAND + @ $21 S" command is eight bits" CHECK ;
: TEST-STATUS ( -- )
 PREPARE $FF CRTC-A CRTC-STATUS-SET
 CRTC-A CRTC-STATUS-PEEK $0F S" only event status low bits injected" CHECK
 0 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $89 S" reset clears VE NE and sets undocumented bit7" CHECK
 CRTC-A CRTC-STATUS@ $89 S" status read returns pre-clear value" CHECK
 CRTC-A CRTC-STATUS-PEEK $80 S" status read clears low four flags" CHECK
 $0F CRTC-A CRTC-STATUS-SET $21 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $91 S" start VE and bit7 while clearing NEU" CHECK
 CRTC-A CRTC>REVERSE + @ TRUE S" reverse display flag" CHECK
 CRTC-A CRTC-STATUS@ $91 S" status read keeps enabled bit" CHECK
 CRTC-A CRTC-STATUS-PEEK $90 S" display and bit7 survive status read" CHECK
 $0F CRTC-A CRTC-STATUS-SET $43 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC>MASK + @ 3 S" interrupt mask low two bits" CHECK
 CRTC-A CRTC-STATUS-PEEK $9F S" ME one mask command preserves status" CHECK
 $42 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $80 S" adopted ME zero side effect clears VE and flags" CHECK
 CRTC-A CRTC>MASK + @ 2 S" special-character mask retained" CHECK
 $0F CRTC-A CRTC-STATUS-SET $A0 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $89 S" reset interrupt clears N and E" CHECK
 6 CRTC-A CRTC-STATUS-SET $C0 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $89 S" reset counters parser clears N and E" CHECK
 $60 CRTC-A CRTC-COMMAND!
 CRTC-A CRTC-STATUS-PEEK $88 S" read light pen command clears LP" CHECK
 CRTC-A CRTC-DATA@ 0 S" unimplemented light pen data read zero" CHECK
 CRTC-A CRTC>COUNT + @ 0 S" unsupported read does not consume write parameters" CHECK
 CRTC-A CRTC-STATUS@ $88 S" underrun observed before clear" CHECK
 CRTC-A CRTC-STATUS@ $80 S" repeated status read sees cleared flags" CHECK
 $1F CRTC-A CRTC-COMMAND!
 CRTC-A CRTC>EXPECTED + @ 5 S" reset ignores low command bits" CHECK
 CRTC-A CRTC>REVERSE + @ TRUE S" reset command does not reset reverse register" CHECK ;
: TEST-INDEPENDENCE ( -- )
 CRTC-A SNAPSHOT /CRTC MOVE
 256 0 DO I CRTC-B CRTC-COMMAND! 7 0 DO I CRTC-B CRTC-DATA! LOOP LOOP
 CRTC-A /CRTC SNAPSHOT /CRTC COMPARE 0 S" caller contexts remain independent across all command bytes" CHECK
 CRTC-B CRTC>UNKNOWN-COMMANDS + @ 32 S" E0-FF group recognized as unsupported" CHECK
 GUARDED @ $1234 S" command corpus preserves leading guard" CHECK
 GUARDED CELL+ /CRTC + @ $5678 S" command corpus preserves trailing guard" CHECK ;
: BAD-INDEX ( -- ) 5 CRTC-A CRTC-PARAM@ DROP ;
: NEGATIVE-INDEX ( -- ) -1 CRTC-A CRTC-PARAM@ DROP ;
: NULL-CONTEXT ( -- ) 0 CRTC-STATUS-PEEK DROP ;
: UNINITIALIZED ( -- ) CRTC-B /CRTC ERASE CRTC-B CRTC-STATUS-PEEK DROP ;
TEST-INIT-FORMAT TEST-RAW-LIMITS TEST-CURSOR-AND-ABORT TEST-STATUS TEST-INDEPENDENCE
' BAD-INDEX CATCH CRTC-INDEX-ERROR S" reject bad format index" CHECK
' NEGATIVE-INDEX CATCH CRTC-INDEX-ERROR S" reject negative format index" CHECK
' NULL-CONTEXT CATCH CRTC-STATE-ERROR S" reject null context" CHECK
' UNINITIALIZED CATCH CRTC-STATE-ERROR S" reject uninitialized context" CHECK
TEST-END BYE
