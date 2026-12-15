INCLUDE ./../../src/time.fs
INCLUDE ./../support/assert.fs
ALSO PC88-TIME ALSO PC88-TEST DEFINITIONS DECIMAL
: TEST-RATES ( -- )
 MAIN-HZ MAIN-HZ T>NS NS-PER-SECOND S" main one second" CHECK
 SUB-HZ SUB-HZ T>NS NS-PER-SECOND S" sub one second" CHECK
 NS-PER-SECOND MAIN-HZ NS>T-CEIL MAIN-HZ S" main reverse second" CHECK
 NS-PER-SECOND SUB-HZ NS>T-CEIL SUB-HZ S" sub reverse second" CHECK
 1 MAIN-HZ T>NS 250 S" main cycle rounded down" CHECK
 1 SUB-HZ T>NS 250 S" sub cycle exact" CHECK
 250 MAIN-HZ NS>T-CEIL 1 S" main at integer cycle timestamp" CHECK
 251 MAIN-HZ NS>T-CEIL 2 S" main next integer timestamp" CHECK
 250 SUB-HZ NS>T-CEIL 1 S" sub exact cycle" CHECK
 251 SUB-HZ NS>T-CEIL 2 S" sub rounded up" CHECK
 0 MAIN-HZ T>NS 0 S" zero cycles" CHECK
 0 SUB-HZ NS>T-CEIL 0 S" zero nanoseconds" CHECK ;
: TEST-LONG ( -- )
 \ Products exceed 64 bits although the quotients are representable.
 125942169600000 MAIN-HZ T>NS 31536000000000000 S" main one year" CHECK
 126144000000000 SUB-HZ T>NS 31536000000000000 S" sub one year" CHECK
 31536000000000000 MAIN-HZ NS>T-CEIL 125942169600000 S" year reverse" CHECK
 TIME-MAX 1 1 TIME-SCALE-FLOOR TIME-MAX S" maximum exact signed result" CHECK
 TIME-MAX TIME-MAX TIME-MAX TIME-SCALE-FLOOR TIME-MAX S" double product at signed limit" CHECK
 TIME-MAX TIME-MAX TIME-MAX TIME-SCALE-CEIL TIME-MAX S" ceiling exact signed limit" CHECK ;
: TEST-PERIODS ( -- )
 1 600 PERIOD-NS 1666666 S" first 600Hz event" CHECK
 2 600 PERIOD-NS 3333333 S" second event keeps fraction" CHECK
 600 600 PERIOD-NS NS-PER-SECOND S" 600 events reach one second" CHECK
 600000000 600 PERIOD-NS 1000000000000000 S" long absolute event index" CHECK
 10000 0 DO
  I MAIN-HZ T>NS { ns -- }
  ns MAIN-HZ NS>T-CEIL I S" cycle timestamp round trip" CHECK
  ns 1+ MAIN-HZ NS>T-CEIL I 1+ S" next ns does not execute early" CHECK
 LOOP ;
: BAD-RATE ( -- ) 1 0 T>NS DROP ;
: NEGATIVE-RATE ( -- ) 1 -1 T>NS DROP ;
: BAD-TIME ( -- ) -1 MAIN-HZ T>NS DROP ;
: BIG-QUOTIENT ( -- ) TIME-MAX 2 1 TIME-SCALE-FLOOR DROP ;
: DOUBLE-OVERFLOW ( -- ) TIME-MAX TIME-MAX 1 TIME-SCALE-FLOOR DROP ;
: CEIL-OVERFLOW ( -- ) TIME-MAX 1- DUP TIME-MAX 2 - TIME-SCALE-CEIL DROP ;
: NS-CEIL-OVERFLOW ( -- ) 9223372027631403780 1000000001 NS>T-CEIL DROP ;
: LONG-OVERFLOW ( -- ) 9223372037 1 T>NS DROP ;
TEST-RATES TEST-LONG TEST-PERIODS
9223372036 1 T>NS 9223372036000000000 S" largest whole seconds at 1Hz" CHECK
TIME-MAX NS-PER-SECOND NS>T-CEIL TIME-MAX S" nanosecond rate signed limit" CHECK
' BAD-RATE CATCH TIME-RANGE-ERROR S" zero rate rejected" CHECK
' NEGATIVE-RATE CATCH TIME-RANGE-ERROR S" negative rate rejected" CHECK
' BAD-TIME CATCH TIME-RANGE-ERROR S" negative time rejected" CHECK
' BIG-QUOTIENT CATCH TIME-RANGE-ERROR S" unsigned quotient above signed max rejected" CHECK
' DOUBLE-OVERFLOW CATCH TIME-RANGE-ERROR S" double quotient overflow rejected" CHECK
' CEIL-OVERFLOW CATCH TIME-RANGE-ERROR S" ceiling increment overflow rejected" CHECK
' NS-CEIL-OVERFLOW CATCH TIME-RANGE-ERROR S" independently calculated ns ceiling overflow" CHECK
' LONG-OVERFLOW CATCH TIME-RANGE-ERROR S" next whole second exceeds signed range" CHECK
TEST-END BYE
