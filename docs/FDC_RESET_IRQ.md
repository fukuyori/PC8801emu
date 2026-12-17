# FDC chip reset・READY polling・IRQ理由の採用仕様

2650の調査・API確定記録と2651のstate core実装記録。`src/fdc-irq.fs`はreset/reason/poll/IRQを実装し、境界回帰は2652、Sense commandは2648、SUB接続は2649に残す。[command frontend](FDC_COMMANDS.md)の診断用FRONTEND-RESETと、外部RESET線を持つchip resetを区別する。

## 参照元

| 資料 | 確認箇所 | 表示 |
| --- | --- | --- |
| NEC [μPD765A/μPD765B datasheet](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/UPD765_Datasheet_OCRed.pdf) | 印刷5-4、RESET/INT/READY、5-11/12のstatus | NEC発行scan。原文・図は転載しない |
| NEC [μPD765A/7265](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/upd765A.pdf) | 印刷6-22〜6-24のSIS・IRQ理由とデータaccess | 同上 |
| MAME `922fe7634458e210f17941c021cf597fa391323e` [upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp) / [upd765.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.h) | `device_start/reset`、`reset_w`、`soft_reset/end_reset`、`run_drive_ready_polling`、`get_ready/check_irq`、`command_end`、`fifo_r/w` | BSD-3-Clause、Olivier Galibert |
| 同版 [pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp) | 標準`pc80s31_device::device_add_mconfig`、F8 TC/motor | BSD-3-Clause、Angelo Salese / Olivier Galibert |

標準側は`UPD765A(..., true, true)`でREADYとselect線を接続する。VA側のREADY切断例や、PC/ATのDOR外部gateを持ち込まない。標準AはDORをCPUへ公開しないが、MAME内部gateの初期値0CHでreset解除・IRQ許可となる。今回のprofileはreset gateだけを公開し、独自のIRQ maskや無条件4drive reset IRQを追加しない。

NEC一次資料はRESETでINT/DRQがlowになり、SRT/HUT/HLTは保持され、RDY highならreset後1.024ms内にIRQが生じるとする。初版の具体的なpoll時刻・pending扱いは下記の標準MAME variantを採用する。PCN保持は`soft_reset`がPCNを書き換えない事実からの互換方針であり、一次資料が内部PCN値を保証したと拡張しない。Specify raw全16bit（ND含む）の保持もMAMEに合わせる。

## chip resetとheld中のbus

| 操作・状態 | 採用する動作 |
| --- | --- |
| cold IRQ context構築 | borrowed FDC、物理READY入力mask0、lastReady0、PCN全unit0、理由空、service/line0、callbackなし |
| RESET assertのedge | frontend command/result/READ-WRITE transfer scratchを清掃、transfer request/active・drive busy・全pending/serviceを0、lastReady0。受領済みWRITE byteは媒体に残り、未受領部は触らない。Specify・PCN・software handler/callback binding・物理READY入力を保持。TC command-local doneは解除するが、外部TC input levelは保持 |
| RESET held | IRQ line0。coreにproject表現`FDC-PHASE-RESET=3`を追加し、MSR0、data readFF、data write無視。実行中commandを成功完了にしない |
| RESET releaseのedge | 空COMMANDへ、最初のpollをrelease時刻+100000nsへ |
| 同値RESETの反復 | 再clear・poll位相再設定を行わない |

coreの既存phase0/1/2はCOMMAND/EXECUTION/RESULTのまま保持する。phase3はproject内の表現で、MAME enumの数値をそのまま移すものではない。診断用`FDC-FRONTEND-RESET`はdrive理由やIRQをresetしないため、chip resetの代用にしない。

WRITE byteの媒体反映は各byte受領時に確定するため、RESETは既に受け取ったprefixを巻き戻さない。未受領tailはそのまま残る。reset境界ではFDC+D88 21試験の中でactive READ、active WRITE、TC後pending result、TC held-levelとrequest/remaining/result cleanupを人工fixtureで確認する。bitcell/CRC/GAP処理中のresetタイミングはbyte-level media modelの範囲外。

resetで後続seek/mediaの仕事を取り消す接続は、そのbackend/coordinator側でも必要になる。現時点は実media jobがない。reset-heldへ到着したbackend完了POSTは古い仕事として診断拒否する契約とし、IRQをraiseして成功扱いしない。

## 4つのREADY入力とpoll時刻

READY入力は4bit。chipはunit0〜3を区別し、標準boardの物理2drive以外は後続board側でnot-readyを与える。bit2/3を0/1へaliasしない。入力とlastReadyは別で、入力はbackendが与える現在値、lastReadyはchipが最後にsampleした値。

1. reset releaseから100000ns後が初回、以後1024000nsごとの固定poll。
2. poll時、coreがCOMMANDでcollector空のときだけREADYをsampleする。partial command、EXEC、RESULT、reset-heldではsampleしない。
3. busy/collectorによるskipでもpoll cursorは周期分進める。後からCOMMANDへ戻っても過去のsampleを追い直さない。
4. READYがlastReadyから変わると、lastReadyを更新する。unitに既pendingがなければST0=`C0H | unit | (not-ready ? 08H : 0)`を保持してservice IRQを立てる。
5. 既pendingなら新しいREADY reasonを上書きせず、serviceも再raiseしない。lastReadyだけは新値へ進むため、この変化は別queueに蓄積されない。

4入力が0のままならreset release後もreason/IRQは発生しない。READY highのunitだけが初回sampleで条件付き理由を作る。これはPC/AT風の無条件4reasonではない。

API時刻は非負整数ns、非減少。入力やcore phaseを変更する前に旧状態をADVANCEするcaller契約を採用する。`READY!(mask, now)`も先に旧入力で到達済みpollを処理してからpinを変える。同時刻のpollとpin変更はこの順で固定する。port/coordinatorでの自動接続は2649以降。

呼出し間でcore/READYが一定である契約の下、大きなADVANCEはperiodを解析的に前進し、毎pollのloopを避ける。次回pollがsigned TIME-MAXを超える場合は−1へdisarmする。これはprojectの整数時刻上限の方針で、実chipがその時刻に停止するというsource仕様ではない。release+100000ns自体が範囲外なら、その表現可能区間にはpollがないものとしてdisarmする。

## reason recordとIRQ lineを分ける

各unitはST0、PCN、原因kind（READY/SEEK）、filledを1件保持する。SISはMAME同様unit昇順に選ぶ。SEEK/RECALIBRATE完了は#2439でこのFIFOへ接続した。

- READY pollは既pendingを保持する。
- seek/recalibrateの完了POSTは同unitのrecordを置換する。固定MAME `command_end(!data_completion)`はfilled/seekを更新するため、READY非上書き規則を全原因へ広げない。他unitは保持する。
- data command完了やbyte要求のIRQは、SIS用recordを必ず作るものではない。service latchとbyte-request因子を別に管理する。

IRQ lineは`(service-latch OR (Specify.ND AND byte-request)) AND reset-released`。transfer activeをさらにANDする独自条件は入れない。これはMAMEの`irq OR internal_drq`を既存core fieldへ接続する表現で、実byte要求の設定はbackendが行う。DMA/DACKを実装済みとする意味ではない。

pending maskをIRQへ直ORしない。MAMEのFIFOアクセスはserviceをclearし得るが、未読ST0 recordは残る。SISの最終byteでのseek理由再assertとbusy解除は既存SENSE/FIFO処理で行う。IRQ level0とpendingなしは同義ではない。

## API案と例外契約

以下はstate child2651で実装したAPI。`/FDC-IRQ`は24個の8byte cell（192byte）、caller所有。`src/fdc-irq.fs`をINCLUDEし、`PC88-FDC-IRQ` vocabularyを使用する。

| API候補 | 契約 |
| --- | --- |
| `FDC-IRQ-INIT ( fdc irq -- )` | caller-owned `/FDC-IRQ`を構築しcoreを借用。chip reset操作は別に明示 |
| `FDC-IRQ-RESET! ( asserted now-ns irq -- )` | edgeで上記chip reset。Forth flagを正規化 |
| `FDC-IRQ-ADVANCE ( now-ns irq -- )` | 旧core/pin状態でpoll cursorを進める。過去時刻は変更前に拒否 |
| `FDC-IRQ-READY! ( mask now-ns irq -- )` | mask0〜15を検査し、ADVANCE後に4入力を更新 |
| `FDC-IRQ-POST! ( st0 pcn kind unit now-ns irq -- )` | 実backendが理由を報告。kind/byte/unit/ST0 unit整合を先に検査し、READY保持/SEEK置換を区別 |
| `FDC-IRQ-SERVICE! ( flag now-ns irq -- )` | backend/将来FIFO hookがservice因子を変更。recordを勝手に消費しない |
| `FDC-IRQ-SYNC ( irq -- )` | coreの現在のnon-DMA requestを含めてlineを再計算。新しいpoll時刻を進めない |
| `FDC-IRQ-OBSERVE! ( xt irq -- )` | observer `( level occurrence-ns irq -- )`。0で無効 |
| `FDC-IRQ-LEVEL@ ( irq -- flag )` | 正規化0/1の現在線 |
| `FDC-IRQ-PENDING@ ( irq -- mask )` | unit0〜3のfilled mask |
| `FDC-IRQ-REASON@ ( unit irq -- st0 pcn kind filled )` | filledがfalseのrecord内容は理由として解釈しない |
| `FDC-IRQ-PCN@ ( unit irq -- byte )` | 現在のunit PCN metadata |
| `FDC-IRQ-NOW@ / FDC-IRQ-NEXT@ ( irq -- ns )` | 確定済みnow／次poll（−1はdisarm） |

借用coreはIRQ contextより長く生存させ、直接core変更後はSYNC、時刻付き操作前はADVANCEを行う。自動observer hookやbus wrapperは後続であり、この段階でcoreの全mutatorへ暗黙同期したとはしない。

1つのcoreを制御するIRQ objectは1つに限定するcaller契約で、registryによる所有権検査は行わない。bind中にFRONTEND-RESETやraw core fieldの変更でheld状態を迂回しない。INITはcoreを変更せずcold IRQ metadataだけを作るため、稼働中chipを再初期化する代用にはしない。既にRESET phaseのcoreへINITする操作は拒否する。coreの`/FDC`領域と新IRQの`/FDC-IRQ`領域が重なる場合は、ERASE前に引数エラーとし両領域を保持する。getterはread-onlyでSIS消費処理ではない。エラーはstate −9205、引数 −9206、時刻 −9207、同IRQ context再入 −9208、reset-heldへのPOSTなどreset契約違反 −9209。

全mutatorはIRQ自身のcallback guardを先に検査する。chip RESETだけはcoreの`FDC-MUTATE-CHECK`も行い、実行中backendからfrontendを破壊させない。POST/SERVICE/SYNCはcore backendから必要なためcoreの実行guardを拒否条件にしない。IRQ observer→core backend→同IRQ contextの経路はIRQ再入エラーとなり、双方のguardは解除される。core backendに既に渡ったcommandはcommit済みとして残る。

引数・時刻・core guardを変更前に検査する。IRQ observerはpostcommit通知で、throw後も新line、pending、時刻、reset状態をrollbackせず、guardを解除して元errorを返す。callback中の同IRQ contextのINIT/RESET/READY/ADVANCE/POST/SERVICE/observer変更は拒否し、readonly getterは許可する。任意の外部side effectをrollbackする仕組みは作らない。

時刻付き複合操作はまず旧状態のADVANCEを行うため、既到達pollのIRQ通知でthrowすればそのpollまではcommit済みで、続くreset/pin操作には進まない。この場合も全呼出しのatomic rollbackと主張せず、失敗後は診断・fresh resetまたは明示再同期をcallerが行う。通常の入力不正はADVANCE前に検出する。

## 分割と予定検証

メインが2647を2650根拠/API→2651state core→2652境界回帰へ分割した。2651/2652ではassert/held/release/repeat、100us前/丁度/後、1024us周期、busy/partial skip、4unit READY変化とpending保持・seek置換、Specify/PCN保持、serviceとbyte-request/reset gate、2context、overflow disarm、callback例外と再入を人工時間で確認する。

2651の人工単体試験は`tests/disk/fdc-reset-irq.fs`（114 checks）。reset held bus、Specify/PCN保持、READYの最初のpollとskip、pending/lineの分離、SEEK置換、non-DMA request、2context、事前引数検査、backend内POST/SYNC許可とRESET拒否、通知throw後のcommitとguard cleanupを確認する。

2652では`tests/disk/fdc-irq-boundaries.fs`（9721 checks）を追加した。初期READY 16通り×次READY 16通りを、実装のpoll helperを使わない期待mask・ST0と比較する。既pendingへのnot-ready変化によるlastReady更新、全4unitへのSEEK置換、同時4unitの通知、100000ns/1124000nsの前・丁度、pin変更とpollの同時刻順を確認する。CMD空・partial CMD・EXEC・RESULTの4状態×16maskについて、40000000nsへの一括advanceを39回の個別poll時刻によるadvanceと比較し、両core全byteとIRQの借用先pointer以外の全fieldが一致する。held中skipとrelease後の再開、10^18nsの正確な位相、TIME-MAX丁度の最終poll・直後のdisarmも固定値で検証する。巨大回数のpoll loopは使わない。

callback検証は8つのpublic mutatorの同context再入、POST/RESET/SYNCのpostcommit throw、future READY/RESET/SERVICE/POSTより先に旧poll通知がthrowする複合境界を含む。事前不正入力と過去時刻ではcontext全byte保持を比較し、通知throwでは確定済みline・reason・now・next cursorを保持してguardを解除する契約を確認する。境界試験中の再定義警告も除き、既存単体のpreloaded vocabularyと領域alias拒否に加えて、丁度隣接するcore/IRQ領域の受入を確認する。これらは人工pin/backend・時刻だけの試験で、外部デバイスの実測ではない。

固定Sigma 0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）で、既存command 392/frontend 3278/MSR 802と上記2本を合わせて14307 checks、失敗0。repo rootと`tests/disk`からの実行を確認した。2652でruntime変更は不要だった。当時未実装だったSEEK/RECALIBRATE completion→SISは下記#2439で人工backendへ接続した。自動timer、実SUB・media・ROMのIRQ受入は未実装・未検証。

## SEEK/RECALIBRATE完了との接続（#2439）

`src/fdc-seek.fs`の`FDC-SEEK-COMPLETE! ( cylinder unit generation now irq core -- )`は、unitとseek世代を照合し、reset後または同unitで置き換えられた古いcompletionを拒否する。受理時は現在PCNとbusyを更新し、`FDC-IRQ-POST!`へST0/PCN/SEEK reasonを登録する。RESET assertでは各unitの世代を無効化し、target/headを消去する。世代値がsigned cell上限なら、seek開始/resetを状態変更前に拒否する。

completion前に時刻付きIRQの旧pollを先に処理する。そこでobserverがthrowした場合seek状態は未変更。seek状態とreasonをcommitした後のIRQ observer throwでは、確定済み状態を保持して元errorを返す。固定Sigma 0.15.3の`tests/disk/fdc-seek.fs` 43 checksで、SEEK/RECALIBRATE、unit/head、SISのST0/PCN、reset後と同unit再seek後の古いtoken拒否、世代上限、observer例外後commitを人工データで確認した。タイマーによる自動completion、実ROM/実drive動作は未検証。

**利用者決定（2026-12-17）**：SEEK/RECALIBRATEの自動completion時刻は、SPECIFYで指定されたステップ間隔×移動トラック数から計算し、schedulerのeventで完了させる（即時完了は採用しない）。SRTと実時間の対応、not-ready driveでの結果は、NECデータシートと固定MAMEで確認してから実装する。

## SEEK/RECALIBRATEの時間とnot-ready（#2938、2026-12-17）

固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp)（`recalibrate_start`、`seek_start`、`delay_cycles`、`seek_continue`）、[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)（machine設定、reset時の`set_rate`）、[floppy.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/imagedev/floppy.cpp)（`ready_r`/`set_ready`）で確認した事実。コードは転載していない（BSD-3-Clause、Olivier Galibert）。

| 項目 | 確認した事実 |
| --- | --- |
| PC80S31の構成 | μPD765A、8 MHz水晶、READYはdrive接続かつpoll有効。resetで転送rateを250000 bpsに設定する |
| 1ステップの時間 | ステップ信号2.5 µsの後、`500×(16−SRT)` rate周期待つ。250000 bpsでは **(16−SRT)×2 ms**。SRTはSPECIFY第1parameterの上位4bit |
| SEEK | 現在PCNと目標の差の回数だけステップし、PCNを1ずつ更新する。目標に達した後さらに10 µs待ってST0=SE（20H）＋unitで完了。移動0でも10 µsかかる |
| RECALIBRATE | 最大77ステップ。driveのTRK00信号で終了し、PCN=0。終了後20 µs待ってST0=SE＋unitで完了。77ステップでTRK00に達しなければST0にFAIL（40H）＋SE＋EC（10H）を立てて終了 |
| not-ready drive | SEEK・RECALIBRATEとも、開始時にREADYでなければステップせず即座に終了する。ST0は unit＋NR（08H）＋FAIL（40H）＋SE（20H）＝ **68H＋unit** |
| ディスクのないdrive | MAMEのfloppyは、ディスクが入っていないとREADY信号を非活性（not ready）にする |

実ROM（mk2SR SUB）は初期化でSPECIFY `DA 19` を送る（[SUB_ROM_BOUNDARY.md](SUB_ROM_BOUNDARY.md)）。SRT=DH なので1ステップ (16−13)×2＝6 ms となる。

NEC μPD765Aデータシートでの確認は未実施（参照URLが自動取得に403を返した）。データシートの値との一致は未確認とする。以上はMAMEの振る舞いであり、実機の測定ではない。

### 自動完了の実装（#2939）

`src/fdc-seek-timer.fs` の `FDC-SEEK-TIMER-BIND ( irq core -- )` が、`FDC-SEEK-BIND` のSEEK/RECALIBRATE handlerを置き換える。commandを受けると、SUBの現在時刻に上表の時間を足した時刻にscheduler event（device 6）を予約し、その時刻に `FDC-SEEK-COMPLETE!` または異常終了ST0を通知する。

- 1ステップ時間は `FDC-SEEK-STEP-NS`＝(16−SRT)×2 ms＋2.5 µs（rate 250000 bps固定）。
- READYは `FDC-IRQ-READY!` のmaskで判定する。not-readyは時間0でST0＝68H＋unit。
- RECALIBRATEはdriveの位置を持たないため、現在PCNのステップ数でtrack 0に達するとみなす。PCNが77を超えるときだけ77ステップ後にST0＝70H＋unitで失敗する。
- chip resetや同じunitへの新しいcommandで世代が変わったeventは、何もせず捨てる。
- bindはscheduler queueが空かresetされた後（machine initializer内）で呼ぶ。
- 試験 `tests/disk/fdc-seek-timer.fs`（29 checks、人工commandのみ）。


