\ Apply command-line ROM root and BASIC mode. New Forth code under MIT.
\ Include system.fs and cli.fs before this adapter.
BASE @ DECIMAL
VOCABULARY PC88-CLI-ROM
ALSO PC88-ROMS ALSO PC88-SYSTEM ALSO PC88-CLI ALSO PC88-CLI-ROM DEFINITIONS

: CLI-ROM-ROOT ( -- c-addr u )
 CLI-ROM-DIR# @ IF CLI-ROM-DIR CLI-ROM-DIR# @ ELSE ROM-DEFAULT-DIR THEN ;

\ Call only while the machine is stopped. ROM-LOAD-SET is transactional and
\ leaves the chosen mode unchanged; reset memory only after every ROM loads.
: CLI-APPLY-ROM ( -- )
 CLI-ROM-ROOT ROM-LOAD-SET CLI-MODE @ SYSTEM-MODE-RESET ;

PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
