# Headless ROM startup trace

This diagnostic runs the local standard ROM set without opening a window. It
does not patch, copy, or include ROM data in Git. Run it from PowerShell:

~~~powershell
.\scripts\run-rom-headless.ps1 -Sigma sigma -RomDir .\roms
~~~

The Forth runner loads all eight standard ROM images, selects V2, initializes
the main and SUB CPUs, attaches the current base I/O dispatch and main IRQ
controller, then advances the headless scheduler to a one-second virtual
deadline. Since 2026-12-17 it also assembles the MAIN video and RTC devices
(src/machine-video.fs, docs/MACHINE_VIDEO.md) in the initializer and starts
the video clock from the headless starter, so IN 40H returns VRTC. It also
connects the disk 8255 mailbox link between MAIN and SUB (src/machine-disk.fs);
the SUB FDC and drives are not connected yet. It prints each CPU's final PC and cycle count, the scheduler stop
time, and the retained I/O trace. The wrapper writes the output and SHA-256
manifest under .work/rom-headless/ and verifies that all ROM hashes are
unchanged. That directory is Git-ignored.

## Current observed run

On 2026-12-17 (tque 2936) with the disk 8255 link also connected:

- RESULT=0 at virtual time 1,000,000,000 ns. Three runs through the wrapper
  took 0.667 / 0.615 / 0.608 s of wall time (including ROM hashing). SUB now
  executes its command loop, which costs more than the earlier polling.
- MAIN and SUB complete the 8255 handshake: SUB programs its 8255 at T=478,
  MAIN programs its 8255 at MAIN T=928707, MAIN sends command 00H through
  port FDH, and SUB receives it (SUB PC 06DDH-070DH).
- MAIN then waits at PC $37DE reading port FEH (value 80H, handled).
- SUB writes F8H (motor latch) early, then after about 1.9 s of virtual time
  (SUB T=7,747,289, a 2 s diagnostic run in .work/perf/probe-sub.fs) starts
  reading the FDC status port FAH at PC $02AA. The FDC is not connected, so
  the read returns FFH and SUB does not continue. In the 1 s run SUB is still
  in the delay before that read (PC $02BB).
- The next step towards BASIC is therefore the SUB FDC connection.

## Run with video devices only

On 2026-12-17 (HEAD with tque 2931) with the local roms/ set and FORTH Sigma
0.15.3, video devices connected:

- RESULT=0 at virtual time 1,000,002,000 ns. Three runs through the wrapper
  took 0.476 / 0.410 / 0.415 s of wall time (including ROM hashing).
- The ROM no longer stops at the VRTC poll. It programs the CRTC twice: at
  MAIN T=114006 and T=548185 it writes RESET (51H<-00H), parameters
  CE/98/67/DE/13 to 50H, then 43H and 20H to 51H. The final CRTC format is
  CE 98 67 DE 13 (80x25, 8 lines per row, 15 kHz, 200 of 256 lines).
  The video clock delivered 63 vertical blanks and 60 frames.
- MAIN stopped at PC $382B, 3,993,609 cycles, after repeated reads at PC $37DE
  of full port $06FE (low byte $FE, the MAIN side of the disk 8255).
- SUB stopped at PC $00B7, 4,000,008 cycles, reading its own port $FE.
- Both reads are unhandled and return $FF: the disk 8255 link between MAIN and
  SUB is not connected in this runner. That is the next polling point. No
  BASIC prompt has been reached.

## Run before video devices were connected

On 2026-12-16 with the local roms/ set and FORTH Sigma 0.15.3:

- The bounded run returned RESULT=0 at virtual time 1,000,001,502 ns. The
  small overrun is the scheduler reaching the deadline at an instruction
  boundary.
- MAIN stopped at PC $4341, 3,993,606 cycles; SUB stopped at PC $00B7,
  4,000,008 cycles.
- The trace retained the latest 64 I/O operations. It shows repeated unhandled
  reads from full MAIN port $2040 and SUB port $06FE, each returning $FF.
- This run therefore confirms a repeatable firmware polling point, not a
  BASIC prompt or a completed disk operation. No FDC command log was observed.

The exact local output and ROM hashes are generated under .work/rom-headless/
when the command is run. The 64-entry I/O ring is a recent-history buffer; it
does not claim to retain every access from the whole second.
