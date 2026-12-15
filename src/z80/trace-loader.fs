\ Explicit debug variant; load before any Z80/CPU/machine module. MIT.
\ Fixed Sigma executable and vendor/sigma remain unchanged.
[DEFINED] Z80 [IF] -9330 THROW [THEN]
[DEFINED] PC88-Z80-TRACE-BUILD [IF]
PC88-Z80-TRACE-BUILD 0= [IF] -9330 THROW [THEN]
[ELSE]
TRUE CONSTANT PC88-Z80-TRACE-BUILD
[THEN]
INCLUDE ./z80.fs
