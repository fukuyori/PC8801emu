INCLUDE ./../../src/video-time.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-CRTC ALSO PC88-TIME ALSO PC88-VIDEO-TIME ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE CRT /CRTC ALLOT CREATE TIMING /VIDEO-TIME ALLOT CREATE OTHER /VIDEO-TIME ALLOT
CREATE SAVED /VIDEO-TIME ALLOT CREATE OLD-CRTC /CRTC ALLOT
VARIABLE T-HEIGHT VARIABLE T-ROWS VARIABLE T-KHZ VARIABLE T-FRAME
: SETUP { rows height khz -- }
 rows T-ROWS ! height T-HEIGHT ! khz T-KHZ !
 CRT CRTC-INIT 0 CRT CRTC-COMMAND! $CE CRT CRTC-DATA!
 rows 1- CRT CRTC-DATA! height rows / 1- CRT CRTC-DATA!
 khz 15 = IF rows 25 = IF $DE ELSE $BE THEN ELSE rows 25 = IF $58 ELSE $38 THEN THEN
 CRT CRTC-DATA! $53 CRT CRTC-DATA!
 TIMING VT-INIT CRT khz 0 TIMING VT-CONFIG TIMING VT>FRAME-PIXELS + @ T-FRAME ! ;
: EXPECT-H ( -- n ) T-KHZ @ 15 = IF 896 ELSE 848 THEN ;
: EXPECT-V ( -- n )
 T-KHZ @ 15 = IF T-ROWS @ 25 = IF 256 ELSE 260 THEN
 ELSE T-ROWS @ 25 = IF 448 ELSE 440 THEN THEN ;
: EXPECT-HZ ( -- n ) T-KHZ @ 15 = IF 14318181 ELSE 21052600 THEN ;
: STANDARD { columns rows height khz | expected -- }
 rows height khz SETUP
 TIMING VT>HTOTAL + @ EXPECT-H S" raw80 horizontal period independent of40/80 text glyph width" CHECK
 TIMING VT>HVISIBLE + @ 640 S" raw80 visible pixels" CHECK
 TIMING VT>VTOTAL + @ EXPECT-V S" configured vertical total" CHECK
 TIMING VT>VVISIBLE + @ height S" configured visible scanlines" CHECK
 TIMING VT>FRAME-PIXELS + @ EXPECT-H EXPECT-V * S" exact frame pixel product" CHECK
 TIMING VT>HZ + @ EXPECT-HZ S" selected integer MAME clock" CHECK
 TIMING VT>SKIP + @ FALSE S" standard skipline disabled" CHECK
 0 TIMING VT-FRAME-AT 0 S" zero index is origin" CHECK
 0 0 TIMING VT-HBLANK-AT 640 1000000000 * EXPECT-HZ / S" first horizontal blank begins after visible width" CHECK
 0 TIMING VT-VBLANK-AT height EXPECT-H * 1000000000 * EXPECT-HZ / S" vertical blank begins after visible scanlines" CHECK
 1 TIMING VT-FRAME-AT EXPECT-H EXPECT-V * 1000000000 * EXPECT-HZ / S" one full frame timestamp" CHECK
 EXPECT-V 0 DO
  0 I TIMING VT-LINE-AT I EXPECT-H * 1000000000 * EXPECT-HZ / S" every scanline boundary" CHECK
  0 I TIMING VT-HBLANK-AT I EXPECT-H * 640 + 1000000000 * EXPECT-HZ / S" every horizontal blank boundary" CHECK
 LOOP
 \ This bounded oracle uses signed64 directly: max product is below MAX.
 20001 1 DO
  I TIMING VT-FRAME-AT I EXPECT-H * EXPECT-V * 1000000000 * EXPECT-HZ / S" cumulative indexed frame avoids rounded period drift" CHECK
  I 0 TIMING VT-HBLANK-AT I EXPECT-H * EXPECT-V * 640 + 1000000000 * EXPECT-HZ / S" cumulative phase retains quotient remainder carry" CHECK
 LOOP
 columns 40 = columns 80 = OR TRUE S" driver covers both machine text widths using raw80 CRTC" CHECK ;
: TEST-STANDARDS ( -- )
 40 20 200 15 STANDARD 80 20 200 15 STANDARD
 40 25 200 15 STANDARD 80 25 200 15 STANDARD
 40 20 400 24 STANDARD 80 20 400 24 STANDARD
 40 25 400 24 STANDARD 80 25 400 24 STANDARD ;
: TEST-LONG-AND-CARRY ( -- )
 20 200 15 SETUP
 4 0 TIMING VT-HBLANK-AT 65125591 S" independent remainder carry gives extra nanosecond" CHECK
 4 TIMING VT-FRAME-AT 0 0 TIMING VT-HBLANK-AT + 65125590 S" sum of rounded components would be one nanosecond early" CHECK
 1000000 TIMING VT-FRAME-AT 16270223151949 S" million frame absolute product exceeds64 intermediate" CHECK
 566886633988 TIMING VT-FRAME-AT 9223372036842143565 S" greatest complete signed64 frame timestamp" CHECK
 TIMING OTHER /VIDEO-TIME MOVE 123 OTHER VT>ORIGIN + !
 7 OTHER VT-FRAME-AT 7 TIMING VT-FRAME-AT 123 + S" independent context origin" CHECK
 25 400 24 SETUP
 1000000 TIMING VT-FRAME-AT 18045467068200 S" highresolution million frame exact timestamp" CHECK
 14 0 TIMING VT-HBLANK-AT 252666939 S" highresolution remainder carry" CHECK ;
: TEST-RAW ( -- )
 CRT CRTC-INIT 0 CRT CRTC-COMMAND!
 0 CRT CRTC-DATA! 0 CRT CRTC-DATA! 0 CRT CRTC-DATA! 0 CRT CRTC-DATA!
 CRT 15 0 TIMING VT-CONFIG
 TIMING VT>HTOTAL + @ 32 S" minimum encoded horizontal total" CHECK
 TIMING VT>VTOTAL + @ 2 S" minimum encoded vertical total" CHECK
 TIMING VT>FRAME-PIXELS + @ 64 S" math accepts geometry narrower than renderer" CHECK
 CRT CRTC-STATUS-PEEK CRTC-VE AND 0 S" configuration math does not require display enabled" CHECK
 CRT CRTC-INIT 0 CRT CRTC-COMMAND!
 255 CRT CRTC-DATA! 255 CRT CRTC-DATA! 255 CRT CRTC-DATA! 255 CRT CRTC-DATA! 255 CRT CRTC-DATA!
 CRT OLD-CRTC /CRTC MOVE CRT 15 0 TIMING VT-CONFIG
 TIMING VT>HTOTAL + @ 1296 S" maximum encoded129 columns plus33blank" CHECK
 TIMING VT>VTOTAL + @ 2304 S" maximum encoded64rows plus8blank at32scanlines" CHECK
 TIMING VT>FRAME-PIXELS + @ 2985984 S" bounded maximum frame multiplier" CHECK
 TIMING VT>SKIP + @ TRUE S" skip flag retained without multiplying period" CHECK
 CRT /CRTC OLD-CRTC /CRTC COMPARE 0 S" math preserves complete source CRTC" CHECK
 TIMING SAVED /VIDEO-TIME MOVE
 0 CRT CRTC>FORMAT + C! \ Snapshot remains independent of later register changes.
 1 TIMING VT-FRAME-AT 1 SAVED VT-FRAME-AT S" source writes do not mutate configured snapshot" CHECK
 25 400 24 SETUP TIMING SAVED /VIDEO-TIME MOVE
 $20 CRT CRTC-COMMAND! OTHER VT-INIT CRT 24 0 OTHER VT-CONFIG
 OTHER /VIDEO-TIME SAVED /VIDEO-TIME COMPARE 0 S" VE changes do not change pure geometry or phase" CHECK ;
: REMEMBER ( -- ) TIMING SAVED /VIDEO-TIME MOVE ;
: UNCHANGED ( -- ) TIMING /VIDEO-TIME SAVED /VIDEO-TIME COMPARE 0 S" rejected configure keeps full prior timing" CHECK ;
: BAD-RATE ( -- ) CRT 16 0 TIMING VT-CONFIG ;
: BAD-ORIGIN ( -- ) CRT 15 -1 TIMING VT-CONFIG ;
: COLD-CRTC ( -- ) 0 15 0 TIMING VT-CONFIG ;
: PARTIAL ( -- ) CRT 15 0 TIMING VT-CONFIG ;
: BAD-LINE ( -- ) 0 -1 TIMING VT-LINE-AT DROP ;
: PAST-LAST-LINE ( -- ) 0 TIMING VT>VTOTAL + @ TIMING VT-HBLANK-AT DROP ;
: BAD-OFFSET ( -- ) 0 TIMING VT>FRAME-PIXELS + @ TIMING VT-PIXEL-AT DROP ;
: BAD-INDEX ( -- ) -1 TIMING VT-FRAME-AT DROP ;
: FRAME-OVERFLOW ( -- ) 566886633989 TIMING VT-FRAME-AT DROP ;
: ORIGIN-OVERFLOW ( -- ) 1 TIMING VT-FRAME-AT DROP ;
: OFFSET-OVERFLOW ( -- ) 566886633988 259 TIMING VT-HBLANK-AT DROP ;
: UNREADY ( -- ) 0 OTHER VT-FRAME-AT DROP ;
: NULL-INIT ( -- ) 0 VT-INIT ;
: TEST-ERRORS ( -- )
 20 200 15 SETUP REMEMBER
 ['] BAD-RATE CATCH VT-CONFIG-ERROR S" unsupported monitor rejected" CHECK UNCHANGED
 ['] BAD-ORIGIN CATCH TIME-RANGE-ERROR S" negative origin rejected" CHECK UNCHANGED
 ['] COLD-CRTC CATCH CRTC-STATE-ERROR S" null CRTC rejected" CHECK UNCHANGED
 0 CRT CRTC-COMMAND!
 4 0 DO
  ['] PARTIAL CATCH VT-CONFIG-ERROR S" reset parser incomplete before parameter3 rejected" CHECK UNCHANGED
  I CRT CRTC-DATA!
 LOOP
 CRT 15 0 TIMING VT-CONFIG TIMING VT>READY + @ TRUE S" parameter3 completes geometry before attribute parameter" CHECK
 20 200 15 SETUP
 ['] BAD-LINE CATCH VT-INDEX-ERROR S" negative line rejected" CHECK
 ['] PAST-LAST-LINE CATCH VT-INDEX-ERROR S" line at total rejected" CHECK
 ['] BAD-OFFSET CATCH VT-INDEX-ERROR S" offset at full frame belongs to next index" CHECK
 ['] BAD-INDEX CATCH TIME-RANGE-ERROR S" negative frame index rejected" CHECK
 ['] FRAME-OVERFLOW CATCH TIME-RANGE-ERROR S" next frame exceeds signed ns range" CHECK
 ['] OFFSET-OVERFLOW CATCH TIME-RANGE-ERROR S" valid frame plus horizontal offset can overflow" CHECK
 OTHER VT-INIT ['] UNREADY CATCH VT-STATE-ERROR S" timestamp before configuration rejected" CHECK
 ['] NULL-INIT CATCH VT-STATE-ERROR S" null timing state rejected" CHECK
 CRT 15 TIME-MAX TIMING VT-CONFIG
 0 TIMING VT-FRAME-AT TIME-MAX S" maximal origin valid at zero offset" CHECK
 ['] ORIGIN-OVERFLOW CATCH TIME-RANGE-ERROR S" origin plus period overflow rejected" CHECK ;
TEST-STANDARDS TEST-LONG-AND-CARRY TEST-RAW TEST-ERRORS TEST-END BYE
