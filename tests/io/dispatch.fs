INCLUDE ./../../src/io.fs
INCLUDE ./../support/assert.fs
ALSO Z80 ALSO PC88-CPU ALSO PC88-ROMS ALSO PC88-MEMORY ALSO PC88-IO ALSO PC88-TEST DEFINITIONS DECIMAL

VARIABLE SEEN-PORT VARIABLE SEEN-VALUE
: INPUT-A ( port -- byte ) SEEN-PORT ! $11 ;
: INPUT-B ( port -- byte ) SEEN-PORT ! $22 ;
: OUTPUT ( byte port -- ) SEEN-PORT ! SEEN-VALUE ! ;
: WAIT-INPUT ( port -- byte ) DROP 9 CYCLES +! $33 ;
: PREPARE ( -- )
 ROM-RESET ROM-COUNT 0 DO TRUE I ROM-READY-ADDR ! LOOP
 ROM-MODE-V2 ROM-MODE! MAIN-MEMORY-INIT
 SUB-RAM 65536 ERASE SUB-RAM SUB-CPU CPU-INIT
 IO-RESET MAIN-IO-ATTACH SUB-IO-ATTACH ;
: TEST-DISPATCH ( -- )
 PREPARE
 $AB23 MAIN-PORT-IN 255 S" unmapped main IN" CHECK
 $AB23 SUB-PORT-IN 255 S" unmapped sub IN" CHECK
 8 $AB23 MAIN-PORT-OUT 9 $AB23 SUB-PORT-OUT
 ['] INPUT-A $23 MAIN-IN! ['] INPUT-B $23 SUB-IN!
 $AB23 MAIN-PORT-IN $11 S" main registered IN" CHECK
 SEEN-PORT @ $AB23 S" full port preserved" CHECK
 $CD23 SUB-PORT-IN $22 S" sub separate IN" CHECK
 ['] INPUT-B $123 MAIN-IN!
 $23 MAIN-PORT-IN $22 S" masked registration replaces handler" CHECK
 0 $23 MAIN-IN! $23 MAIN-PORT-IN 255 S" main IN unregister" CHECK
 $23 SUB-PORT-IN $22 S" unregister leaves other CPU" CHECK
 ['] OUTPUT $24 MAIN-OUT! ['] OUTPUT $24 SUB-OUT!
 $345 $AA24 MAIN-PORT-OUT SEEN-VALUE @ $45 S" OUT byte normalized" CHECK
 SEEN-PORT @ $AA24 S" OUT full port preserved" CHECK
 0 $24 MAIN-OUT! 88 SEEN-VALUE ! 7 $24 MAIN-PORT-OUT
 SEEN-VALUE @ 88 S" OUT unregister ignores write" CHECK
 6 $24 SUB-PORT-OUT SEEN-VALUE @ 6 S" sub OUT independent" CHECK
 0 $24 SUB-OUT! 0 $23 SUB-IN!
 $23 SUB-PORT-IN 255 S" sub IN unregister" CHECK
 91 SEEN-VALUE ! 6 $24 SUB-PORT-OUT
 SEEN-VALUE @ 91 S" sub OUT unregister" CHECK
 IO-TRACE-COUNT @ 0 S" trace default off" CHECK ;

: TEST-TRACE ( -- )
 PREPARE MAIN-CPU CPU-SELECT $1234 R.PC ! 17 CYCLES !
 ['] WAIT-INPUT $20 MAIN-IN! TRUE IO-TRACE!
 $AB20 MAIN-PORT-IN $33 S" traced IN result" CHECK
 0 IO-TRACE@ { record -- }
 record TRACE-CPU + @ MAIN-CPU S" trace CPU" CHECK
 record TRACE-PC + @ $1234 S" trace PC before handler" CHECK
 record TRACE-CYCLES + @ 17 S" trace marker before handler wait" CHECK
 CYCLES @ 26 S" artificial handler added wait" CHECK
 record TRACE-PORT + @ $AB20 S" trace port" CHECK
 record TRACE-DIRECTION + @ IO-IN S" trace IN direction" CHECK
 record TRACE-VALUE + @ $33 S" trace IN value" CHECK
 record TRACE-HANDLED + @ TRUE S" trace handled" CHECK
 $99 $AB21 MAIN-PORT-OUT
 1 IO-TRACE@ DUP TRACE-DIRECTION + @ IO-OUT S" trace OUT direction" CHECK
 DUP TRACE-VALUE + @ $99 S" trace ignored OUT value" CHECK
 TRACE-HANDLED + @ FALSE S" trace unhandled" CHECK
 $AB21 MAIN-PORT-IN DROP
 2 IO-TRACE@ DUP TRACE-VALUE + @ 255 S" trace unmapped IN value" CHECK
 TRACE-HANDLED + @ FALSE S" trace unmapped IN unhandled" CHECK
 FALSE IO-TRACE! $AB21 MAIN-PORT-IN DROP
 IO-TRACE-COUNT @ 3 S" disabled trace does not append" CHECK
 IO-TRACE-CLEAR IO-TRACE-COUNT @ 0 S" trace clear" CHECK
 TRUE IO-TRACE! 70 0 DO I $A0 SUB-PORT-OUT LOOP
 IO-TRACE-COUNT @ 64 S" trace bounded capacity" CHECK
 0 IO-TRACE@ TRACE-VALUE + @ 6 S" overflow discards oldest" CHECK
 63 IO-TRACE@ DUP TRACE-VALUE + @ 69 S" newest record" CHECK
 TRACE-CPU + @ SUB-CPU S" trace sub identity" CHECK ;
: INVALID-TRACE ( -- ) 64 IO-TRACE@ DROP ;
: NEGATIVE-TRACE ( -- ) -1 IO-TRACE@ DROP ;

: PUT-PROGRAM ( ram -- )
 $8000 + DUP >R
 $DB R@ C! $23 R@ 1+ C! $D3 R@ 2 + C! $24 R> 3 + C! DROP ;
: STEP ( context -- ) DUP CPU-SELECT CYCLES @ 1+ SWAP CPU-RUN ;
: TEST-INSTRUCTIONS ( -- )
 PREPARE MAIN-RAM PUT-PROGRAM SUB-RAM PUT-PROGRAM
 MAIN-CPU CPU-SELECT $8000 R.PC ! 0 R.A ! CPU-FLUSH
 SUB-CPU CPU-SELECT $8000 R.PC ! 0 R.A ! CPU-FLUSH
 ['] INPUT-A $23 MAIN-IN! ['] INPUT-B $23 SUB-IN!
 ['] OUTPUT $24 MAIN-OUT! ['] OUTPUT $24 SUB-OUT!
 TRUE IO-TRACE!
 MAIN-CPU STEP SUB-CPU STEP MAIN-CPU STEP SUB-CPU STEP
 MAIN-CPU CPU-SELECT R.A @ $11 S" actual main IN" CHECK
 SUB-CPU CPU-SELECT R.A @ $22 S" actual sub IN" CHECK
 CYCLES @ 22 S" actual IN OUT T states" CHECK
 IO-TRACE-COUNT @ 4 S" actual CPU trace count" CHECK
 0 IO-TRACE@ DUP TRACE-CYCLES + @ 7 S" actual IN marker" CHECK
 TRACE-PC + @ $8002 S" PC points past operands at callback" CHECK
 2 IO-TRACE@ DUP TRACE-CYCLES + @ 18 S" actual OUT marker" CHECK
 DUP TRACE-PORT + @ $1124 S" actual OUT upper byte" CHECK
 TRACE-VALUE + @ $11 S" actual OUT main value" CHECK
 3 IO-TRACE@ TRACE-VALUE + @ $22 S" actual OUT sub value" CHECK
 MAIN-RAM MAIN-CPU CPU-INIT
 PORT-IN-XT @ ['] NO-PORT-IN S" CPU init clears attachment" CHECK
 MAIN-IO-ATTACH PORT-IN-XT @ ['] MAIN-PORT-IN S" reattach after init" CHECK ;

: TEST-MEMORY ( -- )
 PREPARE MAIN-CPU CPU-SELECT
 $A5 ROM-N88 ROM-BUFFER C! $77 MAIN-RAM C!
 0 READ $A5 S" initial ROM selected" CHECK
 $02 $31 MAIN-PORT-OUT GFX-CONTROL @ 2 S" port31 memory mode" CHECK
 0 READ $77 S" port31 updates CPU read map" CHECK
 $91 $32 MAIN-PORT-OUT $32 MAIN-PORT-IN $91 S" port32 readback" CHECK
 $FF $70 MAIN-PORT-OUT $70 MAIN-PORT-IN $FF S" port70 readback" CHECK
 0 $78 MAIN-PORT-OUT $70 MAIN-PORT-IN 0 S" port78 wraps" CHECK
 0 $71 MAIN-PORT-OUT $71 MAIN-PORT-IN 0 S" port71 readback" CHECK
 $60 $5C DO
  99 I MAIN-PORT-OUT GVRAM-SELECT @ I $5C - S" GVRAM port selection" CHECK
 LOOP
 $5C MAIN-PORT-IN $F8 S" GVRAM main status" CHECK
 0 $5D MAIN-PORT-OUT $5C MAIN-PORT-IN $FA S" GVRAM plane status" CHECK
 $31 MAIN-PORT-IN $FF S" DIP input remains unimplemented" CHECK
 $32 SUB-PORT-IN $FF S" sub has no main memory ports" CHECK
 ['] INPUT-A $23 MAIN-IN! TRUE IO-TRACE! $23 MAIN-PORT-IN DROP
 IO-RESET $23 MAIN-PORT-IN $FF S" reset removes custom ports" CHECK
 IO-TRACE-COUNT @ 0 S" reset clears trace" CHECK
 IO-TRACE-ENABLED @ FALSE S" reset disables trace" CHECK
 PORT-IN-XT @ ['] MAIN-PORT-IN S" IO reset preserves attachment" CHECK ;

: TEST-MEMORY-INSTRUCTION ( -- )
 PREPARE MAIN-CPU CPU-SELECT
 $8000 R.PC ! 2 R.A ! $D3 $8000 WRITE $31 $8001 WRITE
 MAIN-CPU STEP GFX-CONTROL @ 2 S" CPU OUT31 changes memory mode" CHECK
 R.PC @ $8002 S" memory port callback returns without recursive run" CHECK
 CYCLES @ 11 S" memory port OUT timing" CHECK ;

TEST-DISPATCH TEST-TRACE
' INVALID-TRACE CATCH -8830 S" invalid trace index" CHECK
' NEGATIVE-TRACE CATCH -8830 S" negative trace index" CHECK
TEST-INSTRUCTIONS TEST-MEMORY TEST-MEMORY-INSTRUCTION TEST-END BYE
