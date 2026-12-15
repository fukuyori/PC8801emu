\ Z80 from Forth Sigma 0.15.3 (MIT). See vendor/sigma/LICENSE and THIRD_PARTY_NOTICES.md.
\ Local loader; the unchanged upstream loader is preserved in vendor/sigma/emu/z80/.
BASE @ DECIMAL
VOCABULARY Z80
ALSO Z80 DEFINITIONS
INCLUDE ./bus.fs
INCLUDE ./cpu.fs
PREVIOUS DEFINITIONS
BASE !
