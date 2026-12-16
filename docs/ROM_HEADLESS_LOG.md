# Headless ROM startup trace

This diagnostic runs the local standard ROM set without opening a window. It
does not patch, copy, or include ROM data in Git. Run it from PowerShell:

~~~powershell
.\scripts\run-rom-headless.ps1 -Sigma sigma -RomDir .\roms
~~~

The Forth runner loads all eight standard ROM images, selects V2, initializes
the main and SUB CPUs, attaches the current base I/O dispatch and main IRQ
controller, then advances the headless scheduler to a one-second virtual
deadline. It prints each CPU's final PC and cycle count, the scheduler stop
time, and the retained I/O trace. The wrapper writes the output and SHA-256
manifest under .work/rom-headless/ and verifies that all ROM hashes are
unchanged. That directory is Git-ignored.

## Current observed run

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
