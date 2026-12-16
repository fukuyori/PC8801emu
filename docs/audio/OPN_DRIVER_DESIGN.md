# OPN native driver設計（2704）

HEAD `737dba2` でOB/OC/OPT/OPH/SCHED/Eと固定ymfmを読み、2664を2704〜2709へ分割した。**この文書の新API・配置は設計であり、2704ではruntimeを変更しない。** 現在はjournal配送と手動OB-NATIVE-STEPまで実装済み。自動timer/native更新は後続で接続する。

## 処理順と所有

| event | class / device | 実処理 |
| --- | --- | --- |
| 最早timer期限1件 | E-DEVICE-DUE=0 / device4 | OB-ADVANCE-TOで同期限A→B、status/IRQ/CSMをcommit |
| CPU raw journal | E-CPU-NOTIFY=1 / MAIN0 | OC-FIREでrawを一度replayし、driver予約を交換 |
| 次native FM点1件 | E-SAMPLE=2 / device0 | OB-NATIVE-STEPを一度呼び、held DAC更新 |

timer/nativeは**各々の最早1件だけ**をqueueへ保持する。毎4clockイベントを作らない。最大2件はdriverの件数で、OCのraw16slotや他機器eventを含む共有E-CAPACITY128の占有を別に数える。device4はtimer eventの識別子で、将来PICのIRQ source4とは別名前空間である。

backendはOB専用FM/OPN/OPT/OPHを保持し、front FMをcopyしない。driverだけがbackendをclockする。GPIO/OPT IRQ observerは0のまま。backend rawを適用してもfront GPIOを再実行しない。SSG rawは保持するが、SSG波形/resampling、host PCM、PICはこのtask群に含めない。

元CLKと `CLK MAIN-HZ T>NS` のfloor stampを両方payloadへ保存する。callbackは元CLKを使い、stampを逆変換しない。CLK72=18028nsの逆floor71を再生時刻へ使わない。3993600Hzでは隣り合うchip CLKのstampは別になるが、他deviceとの同nsは既存class/device順に従う。これはprojectの決定的順序であり、実機の優先順位を測定した主張ではない。

## OBの追加API（2705）

`OB-ADVANCE-TO ( at ob -- )` をpublic追加し、/OB=2408byteを維持する。現在の `OB-ADVANCE` はWORK/guardを前提とする内部helperであり、そのままpublic driverから呼ばない。

- OB-MUTABLE/時刻とWORK phaseを事前検査する。
- 未処理NEXT-NATIVE < atなら変更前拒否。数だけ計数してFM clock済みにしない。
- NEXT-NATIVE == atは未消費のまま許し、timer期限<=atを処理する。
- OPH-BEFOREで進めるのは非native gridだけ。成功時はOPT/status/OPH/OPN NOW/OB NOWを揃える。
- held DAC、raw sequence、FM phase/EGのtickは変更しない。ただしTimerA期限によるCSM liveとstatus/IRQは既存OPTどおり変化する。
- 事前range/time失敗は全state保持。実処理開始後の元errorはOB-DIVERGED/診断へ保存し、guard/WORKを清掃する。既完了expiryは巻き戻さない。

native@T未消費なら `ADVANCE-TO(T) → raw@T（複数可）→ NATIVE-STEP(T)` が合法。sample@T処理後の同TへのADVANCE/rawは従来どおり拒否する。timer callbackをnative点以外の任意chip CLKでも安全に処理できるようになる。

根拠は [OB-TIME-CHECK/内部ADVANCE/STEP](../../src/audio/opn-backend.fs)、[OPT-ADVANCE](../../src/audio/opn-timer.fs)、[OPH-BEFORE/SAMPLE](../../src/audio/opn-phase.fs)。

## driver contextとAPI（2706以降）

vocabularyはPC88-OPN-DRIVER、prefix ODとする。新errorはmainが予約した−9320〜−9329を使う。driverはcaller-ownedで、初回全zeroとし、OCとOBを借用する。front componentのmutable pointerをdriverへ渡して代用しない。

配置案は/OD=624byte（8byte CELL）。header24CELL=192、scratch OPH48、immutable payload4本×12CELL=384。payloadはtimer/native各2bankで、queue中の旧bankを変更せず新planを準備できる。各kindでQUEUEDは最大1本であり、2bankを2event同時予約の意味にしない。実装時に追加fieldが必要ならsource編集前にsize変更を報告する。

headerにはself/OC/OB、driver・OC・backend identity、READY/guard/poison/error/CLK/ID、timer/nativeのactive pointerとgeneration、候補plan pointer/flags、必要serial数、最終処理CLK、plan record pointerを置く。payloadはowner/driverGEN/OCGEN/BKepoch/BKGEN/kind/pendingGEN/元CLK/stamp/eventID/state/期待native indexを保持する。timerの期待index欄は0。全counterは非負signed64の範囲でwrapしない。

2718のレビューでheader23CELLを内部registry LINKへ割り当てた。/OD=624は維持し、INIT成功後に登録、CANCEL成功後に解除する。実POPのpayload ownerやpointerが壊れていても、登録済みdriverの固定bankアドレスと実POP serialから元ownerを特定し、未知pointerを読まず停止するためである。登録中の全領域はcallerが生かし、重複貸出・領域重複を拒否する。通常のsource不一致を自動修復するregistryではない。global reset後の明示解放は後続lifetime実装が必要であり、2718だけでcold破棄契約の実装完了とはしない。

| API | 最終接続時の契約 |
| --- | --- |
| OD-INIT ( control driver -- ) | idleでcold constructor。OC ATTACHED、pending0、seq0、OB/phase cold、両CPUとSCHED-NOW0、全領域非重複を確認。driver単独でsourceをresetしない |
| OD-START ( driver -- ) | 初期native0を予約しACTIVEにする。timerは停止なら予約なし。OCへのtrusted tupleは2708で接続 |
| OD-CANCEL ( driver -- ) | idle、実event ID/xt/payload/stamp/class/device proofを確認して自身の予約だけ取消。SCHED-STOPし再開はcold再構築 |
| OD-DAC@ ( driver -- signed16 ) | OBのheld DACをpureに読む。時間を進めない |
| OD-POISONED?/ERROR@/ERROR-CLOCK@/ERROR-ID@ | pure診断。source不整合時も元errorを保持 |
| OD-NEXT-TIMER@/NEXT-NATIVE@ | 確認済み予約の元CLK。timer停止は−1 |

driverを止めるためにpending eventを消すOD-CANCELと、通常のSCHED-STOPによるpauseを区別する。通常pauseはpending payloadを保持するのでCONTINUE可能。CANCEL後にCPUだけを進めたり、同epochでFM更新を後付けしたりしない。

2706/2707の中間成果では予約core/callbackを単体で試験し、OCへの完全なautomatic再armは2708で初めて有効にする。中間段階を完成したproduction driverとは扱わない。

## immutable予約と交換

planは新bankへ候補CLK/stamp/generationを作り、既QUEUED bankを変更しない。同じkindのCLKが変わらず、元event proofが有効なら古い予約を維持してよい。変更/取消では旧eventのE-IDとxt/payload/stamp/class/deviceを確認し、E-CANCEL=TRUEまたは今回の実POP proofを確認するまで旧bankを再利用しない。

callbackはSCHED-RUNNING/CPU非実行、SCHED-LAST-ID/AT/CLASS/DEVICE、payload owner/identity/pending generation、queue内に旧IDが残らないことを検査してからknown-POPPEDにする。人工direct callbackやCPU inlineはそのproofを作れない。callback冒頭で必要fieldをlocalsへ読み、E-POP scratchの再利用に依存しない。

交換の手順は、pure計画→範囲/順序/容量/serial/generation/bank検査→backend処理→旧予約取消確認→新予約E-ADD→active pointer切替とする。新payloadは追加IDが確定した後QUEUEDへ公開する。予期しない途中errorでは無条件にslotをFREEへせず、plan/旧新bank/IDを診断用保持して停止する。

## 予測はscalar、OPTをclockしない

[OPT-WRITE-BODY](../../src/audio/opn-timer.fs) と [timer-time](../../src/audio/timer-time.fs) を直接照合した。予測で必要なのは現在deadline、mode/value raw register、scale、raw前の明示FM ticksである。次の法則をpure scalar計算で使う。

| raw/期限 | timer計画 |
| --- | --- |
| DATA24/25/26 | 走行中deadlineを変更しない。値は次reloadで反映 |
| DATA27、load bit=0 | 対応deadlineを−1へ |
| DATA27、load bit=1かつ既走行 | 現deadlineを維持。stop/startを捏造しない |
| DATA27、load bit=1かつ停止 | at + OT-A-CLOCKS、またはat + OT-B-CLOCKS(value,scale,ticks,TRUE) |
| ADDRESSによるprescale変更 | 既走行deadlineは維持、reloadで新scaleを使う |
| WARM | A/B停止。FMのwarm保持とphase/index/ticks、held DACを維持 |
| timer期限 | A/B同期限はA→B。次deadlineはdue+現在period、BのfirstはFALSE。最早を次1eventへ |

Bの初回は `(256-value)*16 - (ticks & 15)` を12*scale倍する。ticksはraw前のOPH phase計画から取得し、elapsed/dividerで推定しない。reloadでは位相減算をしない。raw27はtimer値registerを同時変更しないので、その時点のbackend raw36/37/38を読む。reset-status bitはIRQ/statusを変えるが、走行条件以外のdeadline交換を勝手に行わない。

**OPT contextをcopyしてもFM pointerは同じまま。** copyへOPT-ADVANCE/WRITE/WARM/INITを呼ぶと、CSM live、FM raw/KEY、resetへ副作用を与え得る。予測には一切使わない。FM contextをcopyした予測engineも作らない。timer予測はread-only scalarとOT-A/B-CLOCKS/OT-DEADLINEで計算する。

phase予測だけは専用scratch OPHへcopyし、self markをscratchへ直してBEFORE/SCALE/SAMPLE/NEXT-NATIVEを使う。OPHはFM pointerを持たず、scratchの操作はFM/OPTを変更しない。next-grid+4、ticks+1、次native、CLK→ns overflowは実backend変更前に検査する。

## native callbackとheld DAC（2707）

native callbackは予約した元CLKでOB-NATIVE-STEPを一度呼ぶ。FM-CHIP-STEPのCLOCK→DAC→CAPTUREを再実装せず利用し、得られたsigned16をOBが保持する。次のnativeはOPH-NEXT-NATIVEで計算し、一定のat+12*scaleへ置換しない。

理由はMAX出力sample indexがuint32でwrapするため。wrap後index0もnativeで、wrap直前の最後の倍数との間隔は通常周期と異なり得る。既存OPHのwrap計数/自然進行と注入fixtureを再利用する。巨大jumpの算術確認を、数十億native clockを実行した検証とは扱わない。

cold DACは0。raw/getter/非native timer advanceではDACを更新しない。warmも直前DACを保持し、次nativeでreset後FMから更新する。固定ymfmのconstructorのみm_last_fm.clearし、resetはFM/SSG engineをresetする。driverで追加の振幅正規化・遅延補正・再量子化をしない。

固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の [generate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L855)、[update_prescale](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L893)、[clock_fm](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L951) をローカル原本と照合した。MAXのrepeatはscale6/3/2で18/9/6、gridは入力4clock。runtimeは既存Forthだけを呼び、native C++ libraryを導入しない。

## timer callback（2707）

最早期限Tを元CLKとしてOB-ADVANCE-TO(T)する。A/B同時期限はOPTが1callでA→Bを完了し、CSM live/status/内部IRQをcommitする。FMのclockは同Tのnative callbackまで行わない。timerが非native点ならOPHは非native gridだけを前進する。

正常予約では未処理native<Tは先のclass2 eventで既に処理されている。同Tのnativeはclass2なのでまだ未消費。これに反する状態をtimer callbackが見た場合は、数だけfast skipして修復せず停止する。reload periodは正なので次期限はTより後。TimerA最小は24chip clock、Bの初回も正、通常reloadも正であり、同Tのclass0を再追加する必要はない。

## OCへのoptional PLAN/COMMIT/ABORT（2708）

`OC-DRIVER! ( owner plan-xt commit-xt abort-xt control -- )` を追加する。all0は旧manual経路、全非0はtrusted driver bind。同tupleの同値登録だけを許し、差替え/owner変更/解除は全chain cold再INITまで不可。新getter OC-DRIVER-OWNER@をpureにする。

OC headerへ4CELLを追加し、/OCは2816から**2848byte**、slot先頭は128から160へ移す。slot168byteは維持する。cold再確保前提で、既存2816byteの生contextをhot再利用しない。全symbolic callerは再compileし、旧size固定のtests/docsも更新する。変更実施は2708であり、2704現在のruntimeを2848byte実装済みとは扱わない。

hook stackはすべて `( record control -- )`。ownerはgetterからOD pointerとして取得し、各hookは固定driver内部処理とする。

### 正規FIRE内部のguardとpure検査

PLAN/COMMIT/ABORTはOC-FIREの正規実行中、すなわちOC>GUARD=1の状態から呼ばれる。OD側のowner/identity検査はOC-CHECK、OC-DRIVER-OWNER@、generation/backend pointer等のpure getterだけを使い、**OC-MUTABLEを呼ばない**。正規の内部連絡を再入違反として拒否しない。OC guardの解除は外側OC-FIREのCATCH責任とし、ODが勝手に0へ戻さない。driver自身のmutator再入禁止と、このpure照合を混同しない。

### driver停止の即時連絡と予約前health

追加fieldは使わず、owner+PLAN/COMMIT/ABORTの4CELL tupleを維持する。次のprivate連絡と判定を2708で追加する。これは2704時点では未実装である。

- 内部trusted helper `OC-DRIVER-STOP! ( error CLK event-id owner control -- )`。登録owner/identityをpureに照合し、OCへsticky停止/diagnosticとSCHED-STOPを直ちに伝える。callback故障だけでなくOD-CANCEL成功後もcold再構築待ちとして新front予約を拒否させる。CANCELの理由は停止理由として記録し、成功したCANCEL自体を不要にTHROWさせない。通常pauseのSCHED-STOPとは別である。
- このhelperは正規OC>GUARD=1中も呼べる内部連絡で、OC-MUTABLEを経由せず、guardを解除しない。既にOCに初発errorがある場合、後続ABORT/cleanup errorで置換しない。OD側も自身の元errorを保持する。
- private DEFER `(OC-DRIVER-HEALTH?) ( control -- flag )` をOC内に宣言する。owner0ならTRUEとして従来manual経路を維持し、OD module loadの最後に固定pure checkerを設定して前方参照を解く。publicな差替えAPIではない。
- checkerは登録owner/driver self marker、OC/OB identity、ACTIVEかつ非poisonをpureに確認する。OC-MUTABLEを呼ばず、PLANも呼ばず、queue/bank/時計/guard/errorを変更しない。正規FIRE内部のguardを故障と誤判定しない。
- OCの新reserveはslot選択・sequence準備・SCHED-EVENTより前に専用healthを確認する。driver停止/故障をbackend PLAN時まで遅らせない。通常は即時STOP!で既にsticky拒否となり、healthは通知漏れやidentity不整合を割当て前に防ぐ。FALSEの場合は呼出側OCが既存fault経路でsticky停止とSCHED-STOPを行って拒否する。判定関数自身はその副作用を持たない。OC-FIREの再生前にも同じpure判定を利用できる。

2708受入では、OC guard=1からPLAN/COMMIT/ABORTが正常に実行できること、callback fault/OD-CANCEL後の次front ADDRESS/DATA/WARMがslot/E/sequenceを増やさず拒否されること、health単独の全state不変、初発error保持、owner0の旧manual回帰を独立に検証する。

1. OCの実POP/identity/record検査後、PLANで候補deadline/nativeを計算し、予約交換preflightを完了する。新queue eventをまだ追加せず、backendも変更しない。
2. OCがOB-REPLAYする。OPT-WRITEをdriverが重ねて呼ばない。
3. COMMITで実後状態をplanと照合し、予約を交換する。callback/割当て/未検査の容量判断をこの段階へ遅らせない。
4. COMMIT成功後にOC slotをFREEへする。失敗時は元recordとOB sequenceを保持し、自動replayしない。
5. PLAN/OBREPLAYの失敗ではABORTで未公開planだけを清掃する。旧予約や副作用完了を推測で消さない。ABORT自体のunexpected THROWでも発端errorを主errorとして保持する。

source identity、record pointer/sequenceとplanを対応させ、同じplanを別recordへ適用しない。hookは内部trusted接点であり、絶対にTHROWしないと虚偽に保証しない。driver内のunexpected errorはdriver/OCをpoison/STOPPEDにし、SCHED-STOPする。OB側が部分commit済みならDIVERGED/元errorも保持する。

### raw前net容量の証明

OC-FIREに入る時点で、そのraw eventは既にE-POP済み。従って共有queueには少なくとも1件の空きがある。正常ACTIVE driverは既存native予約Nを必ず1件持ち、timer予約Tは0または1件。

- native時刻が不変ならnative追加は0件。timer新規startで最大1件追加なのでPOPの空き1件に収まる。
- native交換時は旧N取消を確認して空きがさらに1件できる。timerが停止→startなら新N+新Tの最大2件を追加するが、POP空き1+旧N取消1=2で収まる。
- 既timerの交換は旧T取消で空き1件を作るためnet0。timer停止はnet−1。native交換もnet0である。

よってrawの予約交換は `追加−取消 <= 1`、追加数そのものは最大2件。PLANはactive event ID/queue proofでこの前提を確認し、old native欠落なら容量が足りると推測せず停止する。順序は**旧取消を確認してから新E-ADD**。両方を先にaddする方式にはしない。

容量とは別に、serialは取消しても回復しない。PLANでexact追加数k（0..2）を求め、`E-LAST-SERIAL <= TIME-MAX-k`、各pending generation+1、bank空き、元CLK→ns、scheduler orderをbackend raw前に検査する。k0ならserialを消費しない。frontでrawがcommit済みでも、backend PLANのserial失敗ではCOMMITTED recordを保持して停止し、front rollbackや正常再試行を約束しない。

この証明はsingle thread、callback中のCPU実行なし、backend GPIO/IRQ observer0、PLAN→OBREPLAY→COMMIT間に他consumerのqueue変更なしを前提とする。将来PIC等が同区間で別eventを追加する場合は、その容量/serialを別途予約するか、queue変更をcritical区間外へ出す必要がある。

### scheduler順序の証明

raw class1@Tの前に旧timer deadline<=Tをclass0で処理済みとする。新start/reloadのperiodは正なので、新timerはTより後。warm/stopは取消だけ。従ってraw class1から同T class0を後付けしない。

新nativeはscratch BEFORE(T)後のgrid以上で、T未満にならない。同Tならclass2/device0なので、現在のclass1から合法的に追加できる。native callbackの後継nativeとtimer callbackのreloadはともに現在Tより後で、過去class/deviceへ戻らない。違反をraw E-ADDで迂回しない。

## 例外とlifetime

START前の引数/範囲/容量拒否は実backend/queueを保持する。実eventがPOP済みで次予約を作れない場合は、backend未変更でもdriver/OCを停止し、known-POPPED recordを診断用保持する。通常のnative/timer eventを黙って消したまま続行しない。

元error、元CLK、kind、event ID、old/new pending GEN、source identityを保存する。getterはpure。guardとscratchはCATCHで清掃し、既完了timer/CSM/phase/DACや外部作用をrollbackしない。unknown E-CANCEL=FALSEを既配送と推測しない。driver故障後はOCの新raw/再armも拒否し、idle検出でもSCHED-STOPする。

cold reset/rebind前にdriverとOCの保留IDをそれぞれ確認して取消す。取消不能なら旧contextを生かしたまま停止し、machine全体のE-RESETでqueueを確実に清掃してから旧contextを破棄する。pending payloadを生かしたままowner/generationを上書きしない。warmはcold identityを変えず、timer停止とFM warm保持だけを再armへ反映する。

## 子taskの成果物と検証

| 子task | 目安 | 完了条件 |
| --- | --- | --- |
| 2704 本設計 | 20分 | API/所有/交換計画/容量・serial・class証明。docsのみ |
| 2705 OB timer-only advance | 20分 | arbitrary chip CLK、native==T未消費/native<T拒否、held不変、部分error/全既存OB回帰 |
| 2706 immutable予約core | 25分 | 2kind×2bank、最早各1event、元CLK/stamp/GEN/ID、START/CANCEL/容量/serial/order proof。まだ自動FMなし |
| 2707 timer/native callbacks | 25分 | 実SCHEDでtimer→native、FMCHIPSTEP1回、held、非native advance、次予約preflight/元error保持 |
| 2708 OC交換統合 | 25分 | optional tuple、/OC2848 cold移行、GUARD中pure照合、即時OC sticky停止/予約前pure health、raw前PLAN→OB→COMMIT/ABORT、actualOC書込みでprescale/mode/warm交換 |
| 2709 境界 | 25分 | 同T A/B→raw→native、全prescale、CSM/warm、index wrap注入、queue/serial/oldID/source破損・停止と回帰 |

30分を超えると判明した子は着手前に再分割する。2709のForth統合試験と、2665の独立ymfm原本比較は別成果物。MAX integer DAC/保持値の原本比較は、位相合わせや振幅正規化なしで後続2665が実施する。実機/host音声の確認はさらに別である。

## 2704で確認した根拠と未実施

[OB](../../src/audio/opn-backend.fs)87/102/144/150付近、[OC](../../src/audio/opn-control.fs)247/254付近、[OPT](../../src/audio/opn-timer.fs)67/96/116付近、[OPH](../../src/audio/opn-phase.fs)54/71/80付近、[SCHED](../../src/scheduler.fs)56/63とcallback前POP、[E](../../src/events.fs)128容量/ADDの事前検査/取消非serial回復を読取確認した。

このtaskではruntime、test、Git/tque、ERROR台帳を変更していない。原本sourceは読み取りのみで、driver波形の生成/比較、実device操作を実施していない。
