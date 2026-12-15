\ Structural sector tests use self-authored memory buffers only.
INCLUDE ./../../src/d88.fs
ALSO PC88-D88 DEFINITIONS DECIMAL
VARIABLE CHECKS VARIABLE FAILURES
: ASSERT ( flag c-addr u -- )
 ROT IF 2DROP ELSE ." FAIL " TYPE CR 1 FAILURES +! THEN 1 CHECKS +! ;
: ASSERT= ( actual expected c-addr u -- ) 2>R = 2R> ASSERT ;
CREATE IMAGE 4096 ALLOT
CREATE DISK-CONTEXT D88-CONTEXT-BYTES ALLOT
CREATE LE16-EXAMPLE 18 C, 52 C,
: U16! { value address -- } value 255 AND address C! value 8 RSHIFT 255 AND address 1+ C! ;
: U32! { value address -- }
 value 255 AND address C! value 8 RSHIFT 255 AND address 1+ C!
 value 16 RSHIFT 255 AND address 2 + C! value 24 RSHIFT 255 AND address 3 + C! ;
: TRACK! ( offset track -- ) 4 * IMAGE 32 + + U32! ;
: SECTOR! { offset c h r n count density deleted status bytes -- }
 c IMAGE offset + C! h IMAGE offset 1+ + C! r IMAGE offset 2 + + C! n IMAGE offset 3 + + C!
 count IMAGE offset 4 + + U16! density IMAGE offset 6 + + C!
 deleted IMAGE offset 7 + + C! status IMAGE offset 8 + + C! bytes IMAGE offset 14 + + U16! ;
: FRESH ( -- )
 IMAGE 4096 ERASE 1200 IMAGE 28 + U32!
 900 0 TRACK! 688 1 TRACK! 900 2 TRACK! 1100 163 TRACK!
 688 1 0 7 9 2 64 16 176 3 SECTOR!
 707 1 0 7 9 2 127 85 160 5 SECTOR!
 900 2 1 3 0 1 0 0 0 16 SECTOR!
 IMAGE 704 + 3 17 FILL IMAGE 723 + 5 34 FILL IMAGE 916 + 16 51 FILL ;
: HEADER ( -- ) IMAGE 1200 DISK-CONTEXT D88-PARSE-HEADER ;
: VALIDATE ( -- ) DISK-CONTEXT D88-VALIDATE-SECTORS ;
: PARSE-ALL ( -- ) HEADER VALIDATE ;
: ZEROED? { address length -- flag }
 length 0 ?DO address I + C@ IF FALSE UNLOOP EXIT THEN LOOP TRUE ;
: CHECK-FAILED ( -- )
 DISK-CONTEXT D88-HEADER-VALID? TRUE S" sector failure retains valid header" ASSERT=
 DISK-CONTEXT D88-SECTORS-VALID? FALSE S" sector failure invalidates sector view" ASSERT=
 DISK-CONTEXT D88>SECTOR-COUNTS + D88-TRACK-COUNT CELLS ZEROED? S" sector count cache cleared" ASSERT ;
: TEST-VALID ( -- )
 LE16-EXAMPLE D88-LE16@ 13330 S" explicit little endian 16 bits" ASSERT=
 FRESH HEADER
 DISK-CONTEXT D88-SECTORS-VALID? FALSE S" header validation alone is not sector validation" ASSERT=
 VALIDATE DISK-CONTEXT D88-SECTORS-VALID? TRUE S" sector view published" ASSERT=
 0 DISK-CONTEXT D88-TRACK-LIMIT 1100 S" next numeric offset bounds unordered track" ASSERT=
 1 DISK-CONTEXT D88-TRACK-LIMIT 900 S" lower physical offset ends at next track" ASSERT=
 2 DISK-CONTEXT D88-TRACK-LIMIT 1100 S" duplicate offset shares physical bounds" ASSERT=
 163 DISK-CONTEXT D88-TRACK-LIMIT 1200 S" last physical track ends at image end" ASSERT=
 3 DISK-CONTEXT D88-TRACK-LIMIT 0 S" unused track has no extent" ASSERT=
 0 DISK-CONTEXT D88-TRACK-SECTORS 1 S" first logical track count" ASSERT=
 1 DISK-CONTEXT D88-TRACK-SECTORS 2 S" two-sector track" ASSERT=
 2 DISK-CONTEXT D88-TRACK-SECTORS 1 S" duplicate track count" ASSERT=
 3 DISK-CONTEXT D88-TRACK-SECTORS 0 S" unused track count" ASSERT=
 163 DISK-CONTEXT D88-TRACK-SECTORS 0 S" zero count permits unformatted track" ASSERT=
 0 1 DISK-CONTEXT D88-SECTOR-AT IMAGE 688 + S" first sector address" ASSERT=
 1 1 DISK-CONTEXT D88-SECTOR-AT IMAGE 707 + S" variable actual lengths locate next header" ASSERT=
 IMAGE 688 + D88-SECTOR-CHRN 9 S" raw N can differ from actual size" ASSERT=
 7 S" raw R" ASSERT= 0 S" raw H" ASSERT= 1 S" raw C" ASSERT=
 IMAGE 688 + D88-SECTOR-COUNT@ 2 S" raw track count" ASSERT=
 IMAGE 688 + D88-SECTOR-DENSITY@ 64 S" raw density" ASSERT=
 IMAGE 688 + D88-SECTOR-DELETED@ 16 S" raw deleted flag" ASSERT=
 IMAGE 688 + D88-SECTOR-STATUS@ 176 S" raw data CRC status" ASSERT=
 IMAGE 707 + D88-SECTOR-DENSITY@ 127 S" unknown density preserved" ASSERT=
 IMAGE 707 + D88-SECTOR-DELETED@ 85 S" unknown deleted value preserved" ASSERT=
 IMAGE 707 + D88-SECTOR-STATUS@ 160 S" raw ID CRC status" ASSERT=
 IMAGE 688 + D88-SECTOR-DATA 3 S" actual data length not calculated from N" ASSERT=
 IMAGE 704 + S" first data address" ASSERT=
 IMAGE 707 + D88-SECTOR-DATA 5 S" second actual length" ASSERT=
 IMAGE 723 + S" second data address" ASSERT=
 1 0 7 9 0 1 DISK-CONTEXT D88-FIND-CHRN IMAGE 688 + S" first matching CHRN" ASSERT=
 1 0 7 9 1 1 DISK-CONTEXT D88-FIND-CHRN IMAGE 707 + S" second matching CHRN retained" ASSERT=
 1 0 7 9 2 1 DISK-CONTEXT D88-FIND-CHRN 0 S" no further duplicate CHRN" ASSERT=
 1 0 8 9 0 1 DISK-CONTEXT D88-FIND-CHRN 0 S" missing CHRN" ASSERT=
 FRESH 1 IMAGE 692 + U16! 196 IMAGE 702 + U16! PARSE-ALL
 0 1 DISK-CONTEXT D88-SECTOR-AT D88-SECTOR-DATA 196 S" payload ending exactly at track bound accepted" ASSERT= DROP
 FRESH 1 IMAGE 692 + U16! 0 IMAGE 702 + U16! PARSE-ALL
 0 1 DISK-CONTEXT D88-SECTOR-AT D88-SECTOR-DATA 0 S" sector header without data accepted" ASSERT= DROP ;

: TEST-BROKEN ( -- )
 FRESH 1190 163 TRACK! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" truncated first sector header rejected" ASSERT= CHECK-FAILED
 FRESH 184 IMAGE 702 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" truncated second sector header rejected" ASSERT= CHECK-FAILED
 FRESH 1 IMAGE 692 + U16! 197 IMAGE 702 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" data crossing next physical track rejected" ASSERT= CHECK-FAILED
 FRESH 300 IMAGE 914 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" data crossing later track rejected" ASSERT= CHECK-FAILED
 FRESH 1 IMAGE 1104 + U16! 85 IMAGE 1114 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" data crossing declared image end rejected" ASSERT= CHECK-FAILED
 FRESH 1 IMAGE 711 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" inconsistent repeated count rejected" ASSERT= CHECK-FAILED
 FRESH 65535 IMAGE 692 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" count cannot fit headers in track" ASSERT= CHECK-FAILED
 FRESH 256 IMAGE 692 + U16! HEADER ['] VALIDATE CATCH D88-SECTOR-ERROR S" high count byte is not ignored" ASSERT= CHECK-FAILED
 FRESH HEADER VALIDATE
 1 IMAGE 711 + U16! ['] VALIDATE CATCH D88-SECTOR-ERROR S" failed revalidation clears old successful cache" ASSERT= CHECK-FAILED
 FRESH PARSE-ALL DISK-CONTEXT D88-SECTORS-VALID? TRUE S" successful revalidation after errors" ASSERT= ;

: BAD-LOW-INDEX ( -- ) -1 1 DISK-CONTEXT D88-SECTOR-AT DROP ;
: BAD-HIGH-INDEX ( -- ) 2 1 DISK-CONTEXT D88-SECTOR-AT DROP ;
: EMPTY-INDEX ( -- ) 0 3 DISK-CONTEXT D88-SECTOR-AT DROP ;
: BAD-OCCURRENCE ( -- ) 1 0 7 9 -1 1 DISK-CONTEXT D88-FIND-CHRN DROP ;
: NO-SECTOR-STATE ( -- ) 1 DISK-CONTEXT D88-TRACK-SECTORS DROP ;
: TEST-ACCESS ( -- )
 FRESH PARSE-ALL
 ['] BAD-LOW-INDEX CATCH D88-SECTOR-INDEX-ERROR S" negative sector index rejected" ASSERT=
 ['] BAD-HIGH-INDEX CATCH D88-SECTOR-INDEX-ERROR S" sector index upper bound rejected" ASSERT=
 ['] EMPTY-INDEX CATCH D88-SECTOR-INDEX-ERROR S" empty track has no sector zero" ASSERT=
 ['] BAD-OCCURRENCE CATCH D88-SECTOR-INDEX-ERROR S" negative match occurrence rejected" ASSERT=
 HEADER ['] NO-SECTOR-STATE CATCH D88-STATE-ERROR S" reparsing header invalidates sector access" ASSERT=
 DISK-CONTEXT D88-RESET ['] VALIDATE CATCH D88-STATE-ERROR S" sector validation requires header" ASSERT=
 DISK-CONTEXT D88-SECTORS-VALID? FALSE S" missing header does not publish sectors" ASSERT=
 IMAGE 4096 ERASE D88-HEADER-BYTES IMAGE 28 + U32!
 IMAGE D88-HEADER-BYTES DISK-CONTEXT D88-PARSE-HEADER VALIDATE
 0 DISK-CONTEXT D88-TRACK-SECTORS 0 S" no tracks is an empty sector view" ASSERT= ;

: TEST-ALL ( -- )
 TEST-VALID TEST-BROKEN TEST-ACCESS
 DEPTH 0 S" data stack" ASSERT=
 CHECKS @ . ." D88 sector checks, " FAILURES @ . ." failures" CR ;
TEST-ALL FAILURES @ [IF] -4648 THROW [THEN] BYE
