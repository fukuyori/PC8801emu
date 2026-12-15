INCLUDE ./../../src/host-window.fs
INCLUDE ./../support/assert.fs
ONLY FORTH ALSO GRAPHICS ALSO PC88-HOST ALSO PC88-HOST-WINDOW ALSO PC88-TEST DEFINITIONS DECIMAL
CREATE RGBA 16 ALLOT CREATE STAGING 16 ALLOT CREATE STAGING-B 16 ALLOT
CREATE WINDOW-A /HOST-WINDOW ALLOT CREATE WINDOW-B /HOST-WINDOW ALLOT
CREATE OLD-A /HOST-WINDOW ALLOT
VARIABLE CAPABLE VARIABLE OPENS VARIABLE SHOWS VARIABLE CLOSES VARIABLE CLOSE-EVENTS
VARIABLE SUBMITTED VARIABLE PAINTED VARIABLE LIVE VARIABLE OPEN-ERROR VARIABLE SHOW-ERROR VARIABLE CLOSE-ERROR
VARIABLE CLOSE-QUERY-ERROR
VARIABLE OLD-CALLS VARIABLE REPLACEMENT-CALLS
CREATE HOST-XTS 5 CELLS ALLOT
: MOCK-AVAILABLE? ( -- flag ) CAPABLE @ ;
: MOCK-OPEN ( width height -- ) 2DROP 1 OPENS +! TRUE LIVE ! OPEN-ERROR @ THROW 1 SUBMITTED +! ;
: MOCK-SHOW ( -- ) 1 SHOWS +! SHOW-ERROR @ THROW 1 SUBMITTED +! ;
: MOCK-CLOSE ( -- ) 1 CLOSES +! CLOSE-ERROR @ THROW FALSE LIVE ! ;
: MOCK-CLOSES ( -- n ) CLOSE-QUERY-ERROR @ THROW CLOSE-EVENTS @ ;
: MOCK-FRAMES ( -- submitted painted ) SUBMITTED @ PAINTED @ ;
: MOCK-WAIT ( ms -- flag ) DROP SUBMITTED @ PAINTED ! TRUE ;
: OLD-FRAME ( addr bytes -- ) 2DROP 1 OLD-CALLS +! ;
: REPLACEMENT ( addr bytes -- ) 2DROP 1 REPLACEMENT-CALLS +! ;
: SAVE-CALLBACKS ( -- )
 ['] HOST-CLOCK DEFER@ HOST-XTS ! ['] HOST-RTC-SEED DEFER@ HOST-XTS CELL+ !
 ['] HOST-INPUT DEFER@ HOST-XTS 2 CELLS + ! ['] HOST-FRAME DEFER@ HOST-XTS 3 CELLS + !
 ['] HOST-PCM DEFER@ HOST-XTS 4 CELLS + ! ;
: NONFRAME-SAME ( -- )
 ['] HOST-CLOCK DEFER@ HOST-XTS @ S" clock callback unchanged" CHECK
 ['] HOST-RTC-SEED DEFER@ HOST-XTS CELL+ @ S" RTC callback unchanged" CHECK
 ['] HOST-INPUT DEFER@ HOST-XTS 2 CELLS + @ S" input callback unchanged" CHECK
 ['] HOST-PCM DEFER@ HOST-XTS 4 CELLS + @ S" PCM callback unchanged" CHECK ;
: FRESH ( -- )
 HW-BINDING @ IF HW-DETACH THEN
 0 CLOSE-ERROR ! HW-OWNER @ ?DUP IF HW-CLOSE THEN
 ['] MOCK-AVAILABLE? IS HW-NATIVE-AVAILABLE? ['] MOCK-OPEN IS HW-NATIVE-OPEN
 ['] MOCK-SHOW IS HW-NATIVE-SHOW ['] MOCK-CLOSE IS HW-NATIVE-CLOSE
 ['] MOCK-CLOSES IS HW-NATIVE-CLOSES ['] MOCK-FRAMES IS HW-NATIVE-FRAMES ['] MOCK-WAIT IS HW-NATIVE-WAIT
 TRUE CAPABLE ! 0 OPENS ! 0 SHOWS ! 0 CLOSES ! 0 CLOSE-EVENTS ! 0 SUBMITTED ! 0 PAINTED !
 FALSE LIVE ! 0 OPEN-ERROR ! 0 SHOW-ERROR ! 0 CLOSE-ERROR ! 0 CLOSE-QUERY-ERROR ! 0 OLD-CALLS ! 0 REPLACEMENT-CALLS !
 RGBA 16 $FF FILL 2 2 STAGING 16 WINDOW-A HW-INIT 2 2 STAGING-B 16 WINDOW-B HW-INIT
 ['] OLD-FRAME IS HOST-FRAME SAVE-CALLBACKS ;
: OPEN-A ( -- ) WINDOW-A HW-OPEN ;
: OPEN-B ( -- ) WINDOW-B HW-OPEN ;
: ATTACH-A ( -- ) WINDOW-A HW-ATTACH ;
: PRESENT-A ( -- ) RGBA 16 WINDOW-A HW-PRESENT DROP ;
: CLOSE-A ( -- ) WINDOW-A HW-CLOSE ;
: REINIT-A ( -- ) 2 2 STAGING 16 WINDOW-A HW-INIT ;
: TEST-BINDING ( -- )
 FRESH WINDOW-OPEN? FALSE S" mocks begin without OS window" CHECK
 OPEN-A OPENS @ 1 S" explicit open uses native boundary once" CHECK
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" opening alone does not bind host frame" CHECK
 OPEN-A OPENS @ 1 S" repeated open same owner idempotent" CHECK
 ATTACH-A ATTACH-A WINDOW-A HW>OLD-FRAME + @ ['] OLD-FRAME S" repeated attach does not save own wrapper" CHECK
 RGBA 16 HOST-FRAME SHOWS @ 1 S" bound HOST-FRAME uploads and submits" CHECK
 OLD-CALLS @ 0 S" while bound old frame callback not called" CHECK NONFRAME-SAME
 HW-DETACH ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" detach restores prior frame callback" CHECK
 RGBA 16 HOST-FRAME OLD-CALLS @ 1 S" old callback works after detach" CHECK
 WINDOW-A HW-OPEN WINDOW-A HW-ATTACH WINDOW-A HW-CLOSE
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" close automatically detaches" CHECK
 HW-OWNER @ 0 S" close releases owner" CHECK LIVE @ FALSE S" mock native resource closed" CHECK
 CLOSE-A CLOSES @ 1 S" repeated close does not close another resource" CHECK
 NONFRAME-SAME WINDOW-OPEN? FALSE S" no real OS window created" CHECK ;
: TEST-OWNERS ( -- )
 FRESH OPEN-A ['] OPEN-B CATCH HW-STATE-ERROR S" another live context cannot take resource" CHECK
 OPENS @ 1 S" failed takeover makes no native call" CHECK
 ['] REINIT-A CATCH HW-STATE-ERROR S" live context cannot be erased" CHECK
 ATTACH-A ['] REPLACEMENT IS HOST-FRAME HW-DETACH
 ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" detach preserves callback replaced by another owner" CHECK
 CLOSE-A ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" close does not restore older callback after detach" CHECK
 OPEN-B WINDOW-B HW-ATTACH WINDOW-B HW-CLOSE
 ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" new window restores the callback present at its attach" CHECK ;
: TEST-CLOSE-EVENT ( -- )
 FRESH OPEN-A ATTACH-A 1 CLOSE-EVENTS !
 WINDOW-A HW-CLOSED? TRUE S" user close count observed" CHECK
 RGBA 16 WINDOW-A HW-PRESENT FALSE S" closed window rejects presentation quietly" CHECK
 RGBA 16 HOST-FRAME SHOWS @ 0 S" host wrapper does not reopen closed native window" CHECK
 WINDOW-A HW>UPLOADS + @ 0 S" closed presentation does not touch upload buffer" CHECK
 CLOSE-A OPENS @ 1 S" no reopen after user close" CHECK
 OPEN-A WINDOW-A HW-CLOSED? FALSE S" explicit reopen uses new close count baseline" CHECK CLOSE-A ;
: TEST-OPEN-FAILURES ( -- )
 FRESH FALSE CAPABLE ! WINDOW-A OLD-A /HOST-WINDOW MOVE
 ['] OPEN-A CATCH -21 S" unavailable native window fails without fallback" CHECK
 OPENS @ 0 S" unavailable native window never attempts startup" CHECK
 WINDOW-A /HOST-WINDOW OLD-A /HOST-WINDOW COMPARE 0 S" capability rejection preserves context" CHECK
 FRESH -1001 OPEN-ERROR !
 ['] OPEN-A CATCH -1001 S" startup error propagated" CHECK
 CLOSES @ 1 S" partial startup cleaned up" CHECK HW-OWNER @ 0 S" successful cleanup releases owner" CHECK
 WINDOW-A HW>LAST-ERROR + @ -1001 S" startup error recorded" CHECK
 WINDOW-A HW>CLEANUP-ERROR + @ 0 S" successful cleanup recorded" CHECK
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" failed open leaves callback alone" CHECK
 FRESH -1001 OPEN-ERROR ! -1002 CLOSE-ERROR !
 ['] OPEN-A CATCH -1001 S" original startup error preserved over cleanup error" CHECK
 WINDOW-A HW>LAST-ERROR + @ -1001 S" original error diagnostic" CHECK
 WINDOW-A HW>CLEANUP-ERROR + @ -1002 S" cleanup error diagnostic" CHECK
 HW-OWNER @ WINDOW-A S" failed cleanup retains resource owner" CHECK
 WINDOW-A HW>FAILED + @ TRUE S" uncertain native resource is failed" CHECK
 ['] ATTACH-A CATCH HW-STATE-ERROR S" uncertain window cannot attach" CHECK
 ['] OPEN-B CATCH HW-STATE-ERROR S" uncertain owner blocks another open" CHECK
 0 CLOSE-ERROR ! CLOSE-A HW-OWNER @ 0 S" explicit close can recover cleanup failure" CHECK ;
: TEST-PRESENT-FAILURE ( -- )
 FRESH OPEN-A ATTACH-A -2001 SHOW-ERROR !
 ['] PRESENT-A CATCH -2001 S" SHOW failure propagated" CHECK
 CLOSES @ 1 S" failed presentation cleans up native resource" CHECK
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" failed presentation restores prior callback" CHECK
 WINDOW-A HW>UPLOADS + @ 1 S" completed RAM upload retained on SHOW failure" CHECK
 WINDOW-A HW>LAST-ERROR + @ -2001 S" SHOW failure recorded" CHECK
 FRESH OPEN-A ATTACH-A ['] REPLACEMENT IS HOST-FRAME -2001 SHOW-ERROR ! -2002 CLOSE-ERROR !
 ['] PRESENT-A CATCH -2001 S" original SHOW error survives close failure" CHECK
 WINDOW-A HW>CLEANUP-ERROR + @ -2002 S" failed close recorded" CHECK
 HW-OWNER @ WINDOW-A S" failed close keeps resource alive for recovery" CHECK
 ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" cleanup preserves new callback owner" CHECK
 0 CLOSE-ERROR ! CLOSE-A ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" recovery close does not overwrite new callback owner" CHECK
 FRESH OPEN-A ATTACH-A 0 RGBA 15 + C!
 ['] PRESENT-A CATCH HW-ARGUMENT-ERROR S" invalid frame closes owned window with original upload error" CHECK
 SHOWS @ 0 S" invalid frame not sent to native show" CHECK
 HW-OWNER @ 0 S" invalid frame cleanup releases owner" CHECK ;
: TEST-CLOSE-RECOVERY ( -- )
 FRESH OPEN-A ATTACH-A -3001 CLOSE-ERROR !
 ['] CLOSE-A CATCH -3001 S" explicit close error propagated" CHECK
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" failed close already restores previous binding" CHECK
 HW-OWNER @ WINDOW-A S" failed explicit close retains owner" CHECK
 ['] REPLACEMENT IS HOST-FRAME 0 CLOSE-ERROR ! CLOSE-A
 ['] HOST-FRAME DEFER@ ['] REPLACEMENT S" recovery close preserves callback installed after first close" CHECK
 HW-OWNER @ 0 S" recovered explicit close releases owner" CHECK ;
: TEST-CLOSE-QUERY-FAILURE ( -- )
 FRESH OPEN-A ATTACH-A -4001 CLOSE-QUERY-ERROR !
 ['] PRESENT-A CATCH -4001 S" failed close query propagates original error" CHECK
 CLOSES @ 1 S" failed close query also cleans up owned window" CHECK
 HW-OWNER @ 0 S" failed close query cleanup releases owner" CHECK
 ['] HOST-FRAME DEFER@ ['] OLD-FRAME S" failed close query cleanup restores callback" CHECK ;
: TEST-PAINT ( -- )
 FRESH OPEN-A WINDOW-A HW-PAINT-COUNTERS 0 S" no mock draw completion yet" CHECK 1 S" initial submission count" CHECK
 10 WINDOW-A HW-PAINT-WAIT TRUE S" mock drawing wait acknowledged" CHECK
 WINDOW-A HW-PAINT-COUNTERS 1 S" painted-through count" CHECK 1 S" submission count unchanged" CHECK
 WINDOW-OPEN? FALSE S" mock paint acknowledgement is not an OS display" CHECK
 CLOSE-A NONFRAME-SAME ;
TEST-BINDING TEST-OWNERS TEST-CLOSE-EVENT TEST-OPEN-FAILURES TEST-PRESENT-FAILURE TEST-CLOSE-RECOVERY TEST-CLOSE-QUERY-FAILURE TEST-PAINT TEST-END BYE
