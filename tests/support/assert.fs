\ Small assertions for self-authored PC-88 tests; upstream Z80 tests remain separate.
BASE @ DECIMAL
VOCABULARY PC88-TEST
ALSO PC88-TEST DEFINITIONS
VARIABLE CHECKS VARIABLE FAILURES
: CHECK ( actual expected c-addr u -- )
 2SWAP 2DUP = IF 2DROP 2DROP ELSE
  2SWAP ." FAIL " TYPE ."  expected " . ." actual " . CR 1 FAILURES +!
 THEN 1 CHECKS +! ;
: TEST-END ( -- )
 DEPTH 0 S" data stack" CHECK
 CHECKS @ . ." checks, " FAILURES @ . ." failures" CR
 FAILURES @ IF -8899 THROW THEN ;
PREVIOUS DEFINITIONS
BASE !
