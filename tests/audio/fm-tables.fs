INCLUDE ./../../src/audio/fm-tables.fs
INCLUDE ./../support/assert.fs
ALSO PC88-FM-TABLES ALSO PC88-TEST DEFINITIONS DECIMAL
: BAD-ATTEN ( -- ) -1 FM-ATTEN>VOLUME DROP ;
: LARGE-ATTEN ( -- ) 8192 FM-ATTEN>VOLUME DROP ;
: BAD-CODE ( -- ) 8192 FM-DAC-DECODE DROP ;
: TEST-SYMMETRY ( -- )
 256 0 DO I FM-SIN-ATTEN 511 I - FM-SIN-ATTEN S" quarter reflection" CHECK
 I FM-SIN-ATTEN 512 I + FM-SIN-ATTEN S" half-wave magnitude" CHECK
 I FM-WAVE@ 32768 OR 512 I + FM-WAVE@ S" negative sign bit" CHECK LOOP
 1024 0 DO I FM-WAVE@ I 1024 + FM-WAVE@ S" modulo phase" CHECK LOOP ;
: TEST-DAC ( -- )
 0 FM-DAC-ROUNDTRIP 0 S" zero DAC" CHECK
 -513 FM-DAC-ROUNDTRIP -514 S" negative truncation is toward minus infinity" CHECK
 513 FM-DAC-ROUNDTRIP 512 S" positive quantization" CHECK
 -32769 FM-DAC-ROUNDTRIP -32768 S" lower overflow clamp" CHECK
 32768 FM-DAC-ROUNDTRIP 32767 S" upper overflow clamp differs from roundtrip encode/decode" CHECK
 -32769 FM-DAC-ENCODE 7168 S" lower encoded overflow" CHECK
 32768 FM-DAC-ENCODE 8191 S" upper encoded overflow" CHECK
 -32768 32768 SWAP DO
 I FM-DAC-ENCODE FM-DAC-DECODE I FM-DAC-ROUNDTRIP S" every signed16 encode/decode roundtrip" CHECK LOOP ;
0 FM-SIN-ATTEN 2137 S" first log sine" CHECK
255 FM-SIN-ATTEN 0 S" quarter last log sine" CHECK
0 FM-ATTEN>VOLUME 8168 S" maximum magnitude" CHECK
8191 FM-ATTEN>VOLUME 0 S" maximum attenuation" CHECK
TEST-SYMMETRY TEST-DAC
' BAD-ATTEN CATCH FM-TABLE-ARGUMENT-ERROR S" negative attenuation rejected" CHECK
' LARGE-ATTEN CATCH FM-TABLE-ARGUMENT-ERROR S" unsafe shift domain rejected" CHECK
' BAD-CODE CATCH FM-TABLE-ARGUMENT-ERROR S" invalid DAC code rejected" CHECK
TEST-END BYE
