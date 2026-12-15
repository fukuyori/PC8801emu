\ Private-ROM test: reads only at runtime and never creates a saved image.
INCLUDE ./../../src/roms.fs
ALSO PC88-ROMS DEFINITIONS DECIMAL
: VERIFY-LOCAL ( -- )
 NEXT-ARG DUP 0= IF 2DROP -24 THROW THEN
 ROM-LOAD-SET
 ROMS-READY? 0= IF -4617 THROW THEN
 ." 8 standard ROMs loaded; not a BASIC boot test" CR ;
VERIFY-LOCAL BYE
