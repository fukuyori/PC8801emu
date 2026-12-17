\ MAIN video/RTC assembly started from the headless starter. Synthetic ROM
\ bytes only; no real ROM is read.
INCLUDE ./../../src/machine-video.fs
INCLUDE ./../../src/headless-run.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO Z80 ALSO PC88-CPU ALSO PC88-IO ALSO PC88-ROMS ALSO PC88-CHARACTERS
ALSO PC88-VIDEO-TIME ALSO PC88-VIDEO-CLOCK ALSO PC88-HEADLESS-RUN ALSO PC88-MACHINE-VIDEO
ALSO PC88-TEST DEFINITIONS DECIMAL

\ Synthetic font bytes in the existing loader buffer.
: FAKE-KANJI ( -- )
 ROM-KANJI1 ROM-BUFFER ROM-KANJI1 ROM-SIZE $5A FILL TRUE ROM-KANJI1 ROM-READY-ADDR ! ;

\ $0000: LD HL,$8000 / loop: IN A,($40) / LD (HL),A / INC HL / JR loop
CREATE SAMPLER $21 C, $00 C, $80 C, $DB C, $40 C, $77 C, $23 C, $18 C, $FA C,
\ $0000: CRTC RESET (OUT $51,0) and 5 parameters with 20 rows, then HALT.
CREATE REPROGRAM
 $3E C, $00 C, $D3 C, $51 C,
 $3E C, $CE C, $D3 C, $50 C, $3E C, $93 C, $D3 C, $50 C, $3E C, $07 C, $D3 C, $50 C,
 $3E C, $DE C, $D3 C, $50 C, $3E C, $13 C, $D3 C, $50 C, $76 C,
VARIABLE PROGRAM VARIABLE PROGRAM-BYTES

: INIT-MACHINE ( -- )
 MAIN-RAM 65536 ERASE SUB-RAM 65536 ERASE
 PROGRAM @ MAIN-RAM PROGRAM-BYTES @ MOVE $76 SUB-RAM C!
 MAIN-RAM MAIN-CPU CPU-INIT SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH MACHINE-VIDEO-RESET ;

: RISES ( -- n ) \ VRTC (bit 5) 0->1 transitions in the sample buffer
 0 $10000 $8001 DO
  MAIN-RAM I + C@ $20 AND MAIN-RAM I 1- + C@ $20 AND 0= AND IF 1+ THEN
 LOOP ;

: VBLANKS ( -- n ) MV-CLOCK VC>VBLANKS + @ ;

: TEST-VRTC ( -- )
 FAKE-KANJI SAMPLER PROGRAM ! 9 PROGRAM-BYTES !
 ['] INIT-MACHINE ['] MACHINE-VIDEO-START 50000000 HEADLESS-RUN-STARTED
 0 S" machine run with video starter succeeds" CHECK
 VBLANKS 2 >= TRUE S" video clock delivers vertical blanks" CHECK
 RISES 2 >= TRUE S" IN 40H shows VRTC rises" CHECK
 RISES VBLANKS - ABS 1 <= TRUE S" IN 40H VRTC rises match clock vblanks" CHECK
 MV-CLOCK VC>TIMING + VT>VVISIBLE + @ 200 S" provisional power-on format has 200 lines" CHECK
 MV-CLOCK VC>TIMING + VT>HZ + @ VT-15-HZ S" default monitor input selects 15 kHz" CHECK ;

: TEST-NO-STARTER ( -- )
 ['] INIT-MACHINE 10000000 HEADLESS-RUN 0 S" run without video starter succeeds" CHECK
 VBLANKS 0 S" without starter the video clock stays idle" CHECK
 RISES 0 S" without starter IN 40H never shows VRTC" CHECK ;

: TEST-REPROGRAM ( -- )
 REPROGRAM PROGRAM ! 25 PROGRAM-BYTES !
 ['] INIT-MACHINE ['] MACHINE-VIDEO-START 40000000 HEADLESS-RUN-STARTED
 0 S" CRTC reprogram run succeeds" CHECK
 MV-CLOCK VC>TIMING + VT>VVISIBLE + @ 160 S" ROM CRTC format replaces provisional geometry" CHECK
 VBLANKS 2 >= TRUE S" clock keeps running after reprogram" CHECK ;

: TEST-RERUN ( -- )
 SAMPLER PROGRAM ! 9 PROGRAM-BYTES !
 ['] INIT-MACHINE ['] MACHINE-VIDEO-START 50000000 HEADLESS-RUN-STARTED
 0 S" second video run succeeds" CHECK
 MV-CLOCK VC>TIMING + VT>VVISIBLE + @ 200 S" rerun restores provisional format" CHECK
 RISES VBLANKS - ABS 1 <= TRUE S" rerun VRTC matches clock" CHECK ;

TEST-VRTC TEST-NO-STARTER TEST-REPROGRAM TEST-RERUN TEST-END BYE
