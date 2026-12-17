\ Automatic SEEK/RECALIBRATE completion events for the PC80S31 FDC. New MIT
\ code. Timing and not-ready facts: docs/FDC_RESET_IRQ.md (#2938, fixed MAME
\ 922fe763 upd765.cpp/pc80s31k.cpp behaviour; no code imported).
\ scheduler.fs first: fdc-seek.fs leaves PC88-FDC as the definition wordlist.
[UNDEFINED] PC88-SCHED [IF] INCLUDE ./scheduler.fs [THEN]
[UNDEFINED] PC88-FDC-SEEK [IF] INCLUDE ./fdc-seek.fs [THEN]
BASE @ DECIMAL
VOCABULARY PC88-FDC-SEEK-TIMER
ALSO Z80 ALSO PC88-CPU ALSO PC88-TIME ALSO PC88-EVENTS ALSO PC88-SCHED
ALSO PC88-FDC ALSO PC88-FDC-IRQ ALSO PC88-FDC-SEEK ALSO PC88-FDC-SEEK-TIMER DEFINITIONS
-9225 CONSTANT FDC-SEEK-TIMER-STATE-ERROR
6 CONSTANT FDC-SEEK-TIMER-DEVICE
2500 CONSTANT FST-STEP-PULSE-NS     \ step signal before the step-rate wait
10000 CONSTANT FST-SEEK-SETTLE-NS   \ after the last SEEK step (also 0 steps)
20000 CONSTANT FST-RECAL-SETTLE-NS  \ after RECALIBRATE reaches track 0
77 CONSTANT FST-RECAL-STEPS
$68 CONSTANT FST-ST0-NOT-READY      \ NR + abnormal termination + SE
$70 CONSTANT FST-ST0-NO-TRACK0      \ EC + abnormal termination + SE

VARIABLE FST-CORE 0 FST-CORE !
VARIABLE FST-IRQ 0 FST-IRQ !
CREATE FST-IDS 4 CELLS ALLOT FST-IDS 4 CELLS ERASE
CREATE FST-GENS 4 CELLS ALLOT FST-GENS 4 CELLS ERASE
CREATE FST-ST0 4 CELLS ALLOT FST-ST0 4 CELLS ERASE      \ 0 = normal completion
CREATE FST-PCN 4 CELLS ALLOT FST-PCN 4 CELLS ERASE
: FST-CELL ( unit table -- addr ) SWAP CELLS + ;

\ Step time with the PC80S31 fixed 250000 bps rate: (16-SRT) x 2 ms.
: FDC-SEEK-STEP-NS ( core -- ns ) FDC-SPECIFY@ 2DROP DROP 16 SWAP - 2000000 * FST-STEP-PULSE-NS + ;
: FST-NOW ( -- ns )
 ACTIVE-CPU @ SUB-CPU = IF CYCLES @ ELSE SUB-CPU CTX-BUS + @ THEN SUB-HZ T>NS ;
: FST-READY? ( unit -- flag ) 1 SWAP LSHIFT FST-IRQ @ FIRQ>READY + @ AND 0<> ;

: (FST-POST) { st0 cylinder unit generation now | core irq mask -- }
 FST-CORE @ TO core FST-IRQ @ TO irq core FDC-MUTATE-CHECK
 1 unit LSHIFT TO mask
 core FDC>DRIVE-BUSY + @ mask AND 0= generation unit core FDC-SEEK-GENERATION@ <> OR
 IF FDC-SEEK-TIMER-STATE-ERROR THROW THEN
 now irq FDC-IRQ-ADVANCE
 cylinder core FDC>DRIVE-CYLINDERS + unit CELLS + !
 core FDC>DRIVE-BUSY + @ mask INVERT AND core FDC>DRIVE-BUSY + !
 st0 unit OR cylinder FDC-REASON-SEEK unit now irq FDC-IRQ-POST! ;

: FST-FIRE { time unit | generation now st0 -- }
 0 unit FST-IDS FST-CELL !
 unit FST-GENS FST-CELL @ TO generation
 \ Chip reset and every new command bump the unit generation: stale if changed.
 generation unit FST-CORE @ FDC-SEEK-GENERATION@ <> IF EXIT THEN
 \ SUB may already be up to the scheduler quantum past the event time.
 time FST-IRQ @ FDC-IRQ-NOW@ MAX TO now
 unit FST-ST0 FST-CELL @ TO st0
 st0 IF st0 unit FST-PCN FST-CELL @ unit generation now (FST-POST) EXIT THEN
 unit FST-PCN FST-CELL @ unit generation now FST-IRQ @ FST-CORE @ FDC-SEEK-COMPLETE! ;

: FST-ARM { delay st0 cylinder unit | old -- }
 unit FST-IDS FST-CELL @ TO old old IF old E-CANCEL DROP 0 unit FST-IDS FST-CELL ! THEN
 unit FST-CORE @ FDC-SEEK-GENERATION@ unit FST-GENS FST-CELL !
 st0 unit FST-ST0 FST-CELL ! cylinder unit FST-PCN FST-CELL !
 FST-NOW delay + E-DEVICE-DUE FDC-SEEK-TIMER-DEVICE ['] FST-FIRE unit SCHED-EVENT
 unit FST-IDS FST-CELL ! ;

: (FST-RECALIBRATE) { core | unit pcn steps -- }
 core FDC>COMMAND + 1+ C@ 3 AND TO unit unit core FDC-CYLINDER@ TO pcn
 core (FDC-RECALIBRATE)
 unit FST-READY? 0= IF 0 FST-ST0-NOT-READY pcn unit FST-ARM EXIT THEN
 \ Track 0 is taken as the current PCN; the drive's own position is not modelled.
 pcn FST-RECAL-STEPS > IF
  FST-RECAL-STEPS core FDC-SEEK-STEP-NS * FST-ST0-NO-TRACK0 pcn unit FST-ARM EXIT
 THEN
 pcn core FDC-SEEK-STEP-NS * FST-RECAL-SETTLE-NS + 0 0 unit FST-ARM ;

: (FST-SEEK) { core | unit pcn target -- }
 core FDC>COMMAND + 1+ C@ 3 AND TO unit core FDC>COMMAND + 2 + C@ TO target
 unit core FDC-CYLINDER@ TO pcn
 core (FDC-SEEK)
 unit FST-READY? 0= IF 0 FST-ST0-NOT-READY pcn unit FST-ARM EXIT THEN
 target pcn - ABS core FDC-SEEK-STEP-NS * FST-SEEK-SETTLE-NS + 0 target unit FST-ARM ;

\ Replaces the plain FDC-SEEK-BIND handlers. Call where the scheduler queue is
\ empty or already reset (machine initializer); earlier event ids are dropped.
: FDC-SEEK-TIMER-BIND { irq core -- }
 core FDC-MUTATE-CHECK irq FDC-IRQ-CHECK FIRQ>CORE + @ core <> IF FDC-SEEK-TIMER-STATE-ERROR THROW THEN
 core FST-CORE ! irq FST-IRQ !
 FST-IDS 4 CELLS ERASE FST-GENS 4 CELLS ERASE FST-ST0 4 CELLS ERASE FST-PCN 4 CELLS ERASE
 ['] (FST-RECALIBRATE) FDC-CMD-RECALIBRATE core FDC-HANDLER!
 ['] (FST-SEEK) FDC-CMD-SEEK core FDC-HANDLER! ;
: FDC-SEEK-TIMER-EVENT@ ( unit -- id ) FST-IDS FST-CELL @ ;
PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS PREVIOUS DEFINITIONS
BASE !
