INCLUDE ./../../src/keyboard-native.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO PC88-KEYBOARD ALSO PC88-KEYBOARD-HOST ALSO PC88-KEYBOARD-NATIVE ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE NK /KEYBOARD ALLOT CREATE NH /KEYBOARD-HOST ALLOT
CREATE NN /KEYBOARD-NATIVE ALLOT
CREATE NK2 /KEYBOARD ALLOT CREATE NH2 /KEYBOARD-HOST ALLOT
CREATE NOLD /KEYBOARD-HOST ALLOT CREATE KMOLD /KEYBOARD ALLOT
CREATE NBITMAP 32 ALLOT CREATE NWORK 16 ALLOT CREATE NMAP 256 ALLOT
CREATE NQUEUE 1024 CELLS ALLOT VARIABLE NCOUNT VARIABLE NPOS VARIABLE NCALLS
VARIABLE NACKS VARIABLE NAVAIL VARIABLE NSUPPORT VARIABLE NEDGES VARIABLE NTHROW
VARIABLE NREENTER VARIABLE NLIMIT VARIABLE NSCAN VARIABLE NKIND
CREATE NEDGEIDS 256 CELLS ALLOT CREATE NEDGEPRESSED 256 CELLS ALLOT
: MOCK-NEXT ( -- scan kind true | false )
 1 NCALLS +! NPOS @ NCOUNT @ >= IF FALSE EXIT THEN
 NQUEUE NPOS @ 2* CELLS + DUP @ SWAP CELL+ @ 1 NPOS +! TRUE ;
: MOCK-RESYNC ( address -- )
 NBITMAP SWAP 32 MOVE 1 NACKS +! NCOUNT @ NPOS ! ;
: MOCK-AVAILABLE ( -- flag ) 1 NAVAIL +! TRUE ;
: MOCK-SUPPORTED ( scan -- flag ) 1 NSUPPORT +! 4 256 WITHIN ;
' MOCK-NEXT IS KN-NEXT ' MOCK-RESYNC IS KN-RESYNC
' MOCK-AVAILABLE IS KN-AVAILABLE? ' MOCK-SUPPORTED IS KN-SUPPORTED?
: NADD { scan kind -- }
 scan NQUEUE NCOUNT @ 2* CELLS + ! kind NQUEUE NCOUNT @ 2* 1+ CELLS + ! 1 NCOUNT +! ;
: NBIT+ { scan -- } NBITMAP scan 3 RSHIFT + DUP C@ 1 scan 7 AND LSHIFT OR SWAP C! ;
: NSNAPSHOT-COUNT { id host | count target -- count }
 0 TO count 256 0 DO I host KH-MAP IF TO target target id = IF
  NBITMAP I 3 RSHIFT + C@ 1 I 7 AND LSHIFT AND IF count 1+ TO count THEN
 THEN ELSE DROP THEN LOOP count ;
: NOBSERVER { id pressed host -- }
 id NEDGEIDS NEDGES @ CELLS + ! pressed NEDGEPRESSED NEDGES @ CELLS + ! 1 NEDGES +!
 host KH>BUSY + @ TRUE S" host guarded during observer" CHECK
 id host KH-KEYBOARD@ KB-HELD? pressed S" matrix committed before observer" CHECK
 id host KH-COUNT@ 0<> pressed S" counts committed before observer" CHECK
 host KH>LAST-KIND + @ 3 = IF
  256 0 DO I host KH-HELD? NBITMAP I 3 RSHIFT + C@ 1 I 7 AND LSHIFT AND 0<>
   S" whole source snapshot committed before first notification" CHECK LOOP
  KB-ID-LIMIT 0 DO I KB-SUPPORTED? IF
   I host NSNAPSHOT-COUNT I host KH-COUNT@ S" all target counts committed before notification" CHECK
   I host NSNAPSHOT-COUNT 0<> I host KH-KEYBOARD@ KB-HELD? S" whole matrix committed before notification" CHECK
  THEN LOOP
 THEN
 NREENTER @ IF 1 NN KN-POLL DROP THEN
 NTHROW @ IF -7771 THROW THEN ;
: NFRESH ( -- )
 NK KB-INIT NK2 KB-INIT NH /KEYBOARD-HOST ERASE NH2 /KEYBOARD-HOST ERASE
 NK NH KH-INIT NK2 NH2 KH-INIT NN /KEYBOARD-NATIVE ERASE NH NN KN-INIT
 NBITMAP 32 ERASE NMAP 256 KH-UNMAPPED FILL
 0 NCOUNT ! 0 NPOS ! 0 NCALLS ! 0 NACKS ! 0 NAVAIL ! 0 NSUPPORT !
 0 NEDGES ! 0 NTHROW ! 0 NREENTER ! 1 NLIMIT ! ['] NOBSERVER NH KH-SINK! ;
: NSAVE ( -- ) NH NOLD /KEYBOARD-HOST MOVE NK KMOLD /KEYBOARD MOVE ;
: NSAME ( -- )
 NH /KEYBOARD-HOST NOLD /KEYBOARD-HOST COMPARE 0 S" host preserved" CHECK
 NK /KEYBOARD KMOLD /KEYBOARD COMPARE 0 S" matrix preserved" CHECK ;
: NPOLL ( -- ) NLIMIT @ NN KN-POLL DROP ;
: NEVENT ( -- ) NSCAN @ NKIND @ NH KH-EVENT ;
: TEST-NATIVE-BOUNDS ( -- )
 NFRESH NAVAIL @ 0 S" INIT does not query/open native backend" CHECK
 NCALLS @ 0 S" INIT never consumes global queue" CHECK
 KN-AVAILABLE? TRUE S" explicit capability query" CHECK NAVAIL @ 1 S" availability defer called once" CHECK
 4 KN-SUPPORTED? TRUE S" explicit scan query" CHECK NSUPPORT @ 1 S" support defer called once" CHECK
 4 1 NADD 4 2 NADD 5 1 NADD
 0 NN KN-POLL 0 S" zero bound consumes nothing" CHECK NCALLS @ 0 S" no zero-bound call" CHECK
 2 NN KN-POLL 2 S" bounded tap count" CHECK NEDGES @ 2 S" short tap both edges" CHECK
 KB-A NK KB-HELD? FALSE S" tap finished up" CHECK NPOS @ 2 S" third event retained" CHECK
 256 NN KN-POLL 1 S" remainder drained" CHECK NCALLS @ 4 S" empty false stack handled" CHECK
 KB-B NK KB-HELD? TRUE S" next poll delivers remaining press" CHECK
 NSAVE -1 NLIMIT ! ['] NPOLL CATCH KH-ARGUMENT-ERROR S" negative bound rejected" CHECK NSAME
 257 NLIMIT ! ['] NPOLL CATCH KH-ARGUMENT-ERROR S" upper bound rejected" CHECK NSAME
 NH KH-FAILED? FALSE S" invalid bound not sticky" CHECK ;
: TEST-NATIVE-AGGREGATE ( -- )
 NFRESH 40 1 NADD 88 1 NADD 40 2 NADD
 256 NN KN-POLL 3 S" independent Return sources" CHECK NEDGES @ 1 S" one aggregate press" CHECK
 KB-RETURN NH KH-COUNT@ 1 S" final source remains" CHECK
 88 NBIT+ 224 NBIT+ 0 3 NADD 4 1 NADD
 256 NN KN-POLL 1 S" resync consumes one marker then exits" CHECK
 NACKS @ 1 S" atomic snapshot ack once" CHECK NPOS @ NCOUNT @ S" unread history discarded by ack" CHECK
 NEDGES @ 1 S" unchanged aggregate produces no artificial edge" CHECK
 224 NH KH-HELD? TRUE S" unmapped held usage preserved" CHECK
 NBITMAP 32 ERASE 4 NBIT+ 0 3 NADD
 256 NN KN-POLL 1 S" second resync" CHECK NEDGES @ 3 S" one release and one press after full commit" CHECK
 KB-RETURN NK KB-HELD? FALSE S" stale Return released" CHECK KB-A NK KB-HELD? TRUE S" new A pressed" CHECK
 224 NH KH-HELD? FALSE S" stale unmapped usage released" CHECK
 0 3 NADD 256 NN KN-POLL DROP NEDGES @ 3 S" repeated sticky identical snapshot is idempotent" CHECK ;
: TEST-NATIVE-CUSTOM ( -- )
 NFRESH KB-A NMAP 4 + C! KB-A NMAP 5 + C! KB-B NMAP 200 + C!
 NMAP 256 NH KH-MAP! 4 NBIT+ 5 NBIT+ 200 NBIT+ 255 NBIT+
 0 3 NADD 256 NN KN-POLL DROP
 KB-A NH KH-COUNT@ 2 S" custom duplicate targets counted" CHECK
 KB-B NH KH-COUNT@ 1 S" custom high scan mapped" CHECK NEDGES @ 2 S" aggregate notifications only" CHECK
 NH2 KH-ALL-UP? TRUE S" second caller context isolated" CHECK
 4 2 NADD 256 NN KN-POLL DROP KB-A NH KH-COUNT@ 1 S" edge after snapshot uses reconstructed counts" CHECK
 NEDGES @ 2 S" intermediate release after resync stays aggregate-down" CHECK ;
: TEST-NATIVE-FAILURE ( -- )
 NFRESH 4 NBIT+ 5 NBIT+ 0 3 NADD TRUE NTHROW !
 ['] NPOLL CATCH -7771 S" original observer error preserved" CHECK
 NH KH-FAILED? TRUE S" snapshot observer error poisons chain" CHECK
 NH KH>BUSY + @ FALSE S" host guard cleared" CHECK NN KN>BUSY + @ FALSE S" adapter guard cleared" CHECK
 KB-A NK KB-HELD? TRUE S" first key committed" CHECK KB-B NK KB-HELD? TRUE S" later key already committed" CHECK
 5 NH KH-HELD? TRUE S" full source bitmap retained despite first callback error" CHECK
 NH KH>LAST-ERROR + @ -7771 S" diagnostic preserves source error" CHECK
 ['] NPOLL CATCH KH-STATE-ERROR S" failed chain cannot retry" CHECK
 NK KB-INIT NK NH KH-INIT NH NN KN-INIT 0 NTHROW !
 NH KH-ALL-UP? TRUE S" full chain reINIT recovers state" CHECK
 NFRESH 4 1 NADD TRUE NREENTER ! ['] NPOLL CATCH KH-STATE-ERROR S" observer native reentry rejected" CHECK
 NH KH-FAILED? TRUE S" uncaught reentry poisons chain" CHECK
 NN KN>BUSY + @ FALSE S" reentry cleanup" CHECK
 NFRESH 0 9 NADD ['] NPOLL CATCH KH-ARGUMENT-ERROR S" malformed native kind rejected" CHECK
 NH KH-FAILED? TRUE S" consumed malformed input requires chain reINIT" CHECK
 NFRESH 1 3 NADD ['] NPOLL CATCH KH-ARGUMENT-ERROR S" resync requires scan zero" CHECK NACKS @ 0 S" bad marker does not ack" CHECK ;
: NSNAPSHOT ( -- ) NBITMAP 32 NWORK NH KH-SNAPSHOT! ;
: NBAD-LENGTH ( -- ) NBITMAP 31 NWORK NH KH-SNAPSHOT! ;
: NBAD-OVERLAP ( -- ) NBITMAP 32 NBITMAP NH KH-SNAPSHOT! ;
: TEST-SNAPSHOT-VALIDATION ( -- )
 NFRESH NSAVE ['] NBAD-LENGTH CATCH KH-ARGUMENT-ERROR S" snapshot length exact" CHECK NSAME
 ['] NBAD-OVERLAP CATCH KH-ARGUMENT-ERROR S" snapshot workspace overlap rejected" CHECK NSAME
 NMAP 256 NH KH-MAP! 127 NMAP 200 + C! NSAVE
 ['] NSNAPSHOT CATCH KH-ARGUMENT-ERROR S" entire map validated before snapshot commit" CHECK NSAME
 NH KH-FAILED? FALSE S" snapshot preflight error nonsticky" CHECK ;
: MOCK-NEXT-THROW ( -- ) -7772 THROW ;
: MOCK-RESYNC-THROW ( address -- ) DROP -7773 THROW ;
: TEST-NATIVE-HOST-ERRORS ( -- )
 NFRESH ['] MOCK-NEXT-THROW IS KN-NEXT
 ['] NPOLL CATCH -7772 S" native event throw preserved" CHECK
 NH KH-FAILED? TRUE S" native transport throw poisons chain" CHECK
 NN KN>BUSY + @ FALSE S" native event throw clears guard" CHECK
 ['] MOCK-NEXT IS KN-NEXT
 NFRESH 0 3 NADD ['] MOCK-RESYNC-THROW IS KN-RESYNC
 ['] NPOLL CATCH -7773 S" resync transport throw preserved" CHECK
 NH KH-FAILED? TRUE S" resync failure poisons chain" CHECK
 NN KN>BUSY + @ FALSE S" native resync throw clears guard" CHECK
 NH KH-ALL-UP? TRUE S" resync throw before adoption leaves front unchanged" CHECK
 ['] MOCK-RESYNC IS KN-RESYNC ;
: NOVER-HOST ( -- ) NBITMAP 32 NH NH KH-SNAPSHOT! ;
: NOVER-KB ( -- ) NK 32 NWORK NH KH-SNAPSHOT! ;
: NOVER-MAP ( -- ) NBITMAP 32 NMAP NH KH-SNAPSHOT! ;
: NNULL-SNAPSHOT ( -- ) 0 32 NWORK NH KH-SNAPSHOT! ;
: NNULL-ADAPTER ( -- ) 1 0 KN-POLL DROP ;
: NOVER-INIT ( -- ) NH NH KN-INIT ;
: TEST-NATIVE-REGIONS ( -- )
 NFRESH NMAP 256 NH KH-MAP! NSAVE
 ['] NOVER-HOST CATCH KH-ARGUMENT-ERROR S" old workspace cannot overlap host" CHECK NSAME
 ['] NOVER-KB CATCH KH-ARGUMENT-ERROR S" bitmap cannot overlap matrix context" CHECK NSAME
 ['] NOVER-MAP CATCH KH-ARGUMENT-ERROR S" old workspace cannot overwrite profile" CHECK NSAME
 ['] NNULL-SNAPSHOT CATCH KH-ARGUMENT-ERROR S" null bitmap rejected before commit" CHECK NSAME
 ['] NNULL-ADAPTER CATCH KH-STATE-ERROR S" null adapter rejected" CHECK NSAME
 ['] NOVER-INIT CATCH KH-ARGUMENT-ERROR S" adapter cannot overlap host context" CHECK NSAME ;
: TEST-SNAPSHOT-MAXIMUM ( -- )
 NFRESH 0 NH KH-SINK! NMAP 256 KB-A FILL NMAP 256 NH KH-MAP!
 NBITMAP 32 $FF FILL NSNAPSHOT KB-A NH KH-COUNT@ 256 S" artificial all-scans alias fits count" CHECK
 256 0 DO I NH KH-HELD? TRUE S" every snapshot bit preserved" CHECK LOOP
 NBITMAP 32 ERASE NSNAPSHOT NH KH-ALL-UP? TRUE S" all snapshot bits release" CHECK ;
TEST-NATIVE-BOUNDS TEST-NATIVE-AGGREGATE TEST-NATIVE-CUSTOM TEST-NATIVE-FAILURE TEST-SNAPSHOT-VALIDATION
TEST-NATIVE-HOST-ERRORS TEST-NATIVE-REGIONS TEST-SNAPSHOT-MAXIMUM
TEST-END BYE
