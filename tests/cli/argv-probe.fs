\ Exercise the real Sigma argv interface against the production parser.
INCLUDE ./../../src/cli.fs
ALSO PC88-CLI DEFINITIONS
: CLI-PROBE ( -- )
 CLI-PARSE
 CLI-HELP? @ IF CLI-USAGE ELSE ." CLI-ARGS-OK" CR THEN ;
CLI-PROBE
BYE
