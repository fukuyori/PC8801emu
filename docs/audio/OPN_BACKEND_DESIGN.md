# OPN backend journal / native FM driver 接続設計（2661の履歴）

この文書は2661時点の設計履歴であり、以下の「現行」「未実装」はその時点を示す。後にOB/OC/journal hookは実装・検証済みとなった。現行契約は [OPN_BACKEND.md](OPN_BACKEND.md)、[OPN_CONTROL.md](OPN_CONTROL.md)、[OPN_JOURNAL_HOOKS.md](OPN_JOURNAL_HOOKS.md)、新driver設計は [OPN_DRIVER_DESIGN.md](OPN_DRIVER_DESIGN.md) を参照する。2661当時、この文書自体はbackend runtimeやjournal hookの実装完了報告ではなかった。現行front timedbusの挙動を保ちながら、独立した音声backendへCPU書込みを一度だけ配送する。実機一致、host PCM、SSG波形、PIC接続はこの文書では検証しない。

## 現行部品と所有

| 部品 | 現状と設計上の扱い |
| --- | --- |
| [opn-timed-bus.fs](../../src/audio/opn-timed-bus.fs) / [契約](OPN_TIMED_BUS.md) | CPU側front。OPT先行期限、status/BUSY、raw registerとGPIO。operator/EGはclockしない |
| [opn-timer.fs](../../src/audio/opn-timer.fs) | 各timerとFMは同一owner内でbind。OPT-WRITEが期限処理→FM-WRITE→timer modeを所有 |
| [opn-phase.fs](../../src/audio/opn-phase.fs) / [位相仕様](OPN_PHASE.md) | MAX 4clock grid、uint32 index、非wrap累積FM ticks。fast countingは波形計算の代用にならない |
| [fm-chip.fs](../../src/audio/fm-chip.fs) | FM-CHIP-STEPがCLOCK→DAC getter→CAPTUREを1回実行。rawとDAC後を区別 |
| [scheduler.fs](../../src/scheduler.fs) / [events.fs](../../src/events.fs) | 128件の共有queue。class0/1/2、device、serial順。callback前POP、失敗したrecordを自動再試行しない |
| [opn-main.fs](../../src/audio/opn-main.fs) | 現在は旧untimed OPNを呼ぶ。timedbus/journal/PICへの切替は別途所有調整が必要 |

frontとbackendは、それぞれ別領域のFM/OPN/OPT/OPHを所有する。backend側は同じbackend FMをbackend OPN/OPTへbindし、front側の4contextと共有しない。backendのGPIO callbackは常に0。GPIO inputを再読出しせず、GPIO output observerも再実行しない。

front FMを丸ごとbackendへcopyしない。frontには未消費CSM liveや進めていないoperator/EGがあり、音声stateではない。backendはcold epochから同じaddress/data/warm列を再生し、自分のtimer/phase/FM stateを進める。SSGの16 raw registersはbackend OPNへ保持するが、SSG発音/resamplingは2359の担当とする。

bound中は原componentのmutable API・raw cellをcallerから直接変更しない。pure診断getterは許す。backend driverだけがbackend timer/phase/FMを進め、他の音声consumerがFM-CHIP-STEPを追加呼出ししない。

## 時刻とjournal payload

標準mkIISRのchip input clockはMAINと同じ3993600Hz。CPU I/O markerのMAIN CYCLESを元CLKとして保持し、queue stampは `CLK MAIN-HZ T>NS` のfloorとする。MAIN命令終了時刻へ置き換えない。

payloadは1cellへ値を詰めず、caller-owned固定slotへのpointerとする。公開後は以下のevent内容をimmutableにし、slotの状態と解放管理だけを別扱いにする。

| field | 内容 |
| --- | --- |
| owner / epoch / front-generation / backend-generation | pointer、cold世代、bind世代。stale payloadの拒否用 |
| sequence / scheduler-event-id | 非wrap単調serialと予約済みevent ID。event IDとslotの対応も検査 |
| original-clock / stamp-ns | 元CLKとそのfloor stamp。双方を保持し、不一致を拒否 |
| operation | ADDRESS、DATA、WARMのいずれか |
| value / selected-address | 8bit正規化value、DATA時の確定address。WARMのvalueは0 |
| state | FREE、RESERVED、COMMITTED、APPLYING、CONSUMED。世代不一致や二重適用は拒否 |

ADDRESSは全書込みを残す。0x2D/2E/2Fによるprescale変更を含み、同値や同時刻でも省略しない。DATAもreadbackが未対応のFM領域・無効registerを含め全書込みを残す。shared latch、KEY edge、prescale/BUSYの副作用があるため、registerごとの最終値へ畳み込まない。DATA再生時にbackend addressがselected-addressと一致することを検査し、違っていればraw write前にDIVERGEDとする。WARMは元CLKを保持し、cold epochを更新しない。

STATUS/DATA readはraw変更journalへ入れない。frontの入力値をbackendで再取得しない。backend timerが自律走行するので、読出しやfront ADVANCEを再生しなければtimerが進まない設計にしない。後続のGPIO外部device入力・host sample deliveryは別payloadになる。

同一CLKの複数書込みはsourceの呼出し順にsequenceを付ける。schedulerではMAIN由来の `E-CPU-NOTIFY`=1 / device0 とし、同時刻・同deviceは予約順serialで再生する。将来SUB由来の音源書込みを追加するならMAINへ偽装せず、別仕様と試験を追加する。

stampから元CLKを逆算しない。例としてCLK72のstampは18028nsであり、`floor(18028*3993600/1e9)` は71。payloadの72を使う。安全horizonをchipclockへ変換して元markerの代わりにしない。schedulerは宣言したfloor stampで配送可否を判断し、callbackでは既知の元CLKを使う。

## backendの処理順

同一CLKでは次の順を固定する。

1. backend timerのdeadline <= CLKを旧mode/旧scaleで処理する。A/B同期限ならAを先にする。
2. 当該CLKのADDRESS/DATA/WARMをjournal順に適用する。
3. 当該CLKがnative FM更新点ならFMを1tick進め、DAC値を更新する。

backend DATA0x24..27は `OPT-WRITE(value,reg,CLK,ticks_before_sample)` に一度だけ渡す。事前FM-WRITEやOPN-DATA-APPLYへの二重配送は禁止。他のDATAはOPNのraw commit経路でFM/SSGを一度更新し、GPIO observerを呼ばない。ADDRESSでは旧scaleの期限/過去grid処理の後にaddress/prescaleを変更し、backend OPT/OPH scaleを揃える。WARMではOPTがFM resetを所有し、OPN bus-only resetとOPH warmを接続する。FM/phaseのwarm保持値は既存APIに従う。

native driverは常にNEXT-NATIVEを見て、未処理native点を飛ばさない。OPH-BEFOREを使う場合、対象区間に未処理native点がないと確認してから非native gridだけをfast skipする。FM ticksをelapsed/dividerで推定せず、OPHのnative lawから得る。native点では `OPH-SAMPLE` のnative-due=trueを検査し、FM-CHIP-STEPを正確に1回呼ぶ。coldのheld DACは0、sample0はnativeで、以後native更新まで同じDACを保持する。

規準例: cold scale6のwrite@72はsample0..68の後・sample72の前なので、TimerBへ渡す累積ticksは1。sample72でticks=2となる。reg write、getter、4clock保持値の読出しはFMを追加clockしない。

prescale変更ではsample indexをresetしない。indexはuint32でwrapし、wrap直後のindex0もnativeになる。累積ticksはsigned64範囲で単調増加し、warmでも保持する。[2629の自然進行と注入fixture](OPN_PHASE.md#2629実ym2203でのnative比較)を再利用し、巨大jumpの算術試験と実native stepの走行比較を混同しない。大量のnative点をBEFORE一発で計数してFM stateを追随済みと扱うことはできない。

## scheduler予約

| event | class / device | 同時刻の役割 |
| --- | --- | --- |
| backend最早timer期限 | `E-DEVICE-DUE`=0 / OPN timer device4 | CPU rawより先。A/Bは1event内でOPT順序を使う |
| journal raw | `E-CPU-NOTIFY`=1 / MAIN0 | GPIO等のfront副作用を再実行せずbackendへ適用 |
| native FM更新 | `E-SAMPLE`=2 / FM device0 | 当該CLKの全CPU raw後に1step |

現在の機器deviceはclock600=2、video=3。timer device4とsample device0はこの接続用に予約する設計値であり、PIC source4と同じ名前空間ではない。scheduler/eventsの実定数を追加するときはownerの許可を得る。

将来の4clock/host PCM observerはnative driverと別の予約であり、このdriverは毎4clockイベントを積まない。最早timer1件と次native1件だけを保持し、各callbackの成功後に次を予約する。native indexやscale変更で次点が変わったら古い予約を取消し、新しいimmutable予約へ交換する。timer/native各々のpending-generationも交換ごとに単調増加させ、payloadには予約時の世代と元CLKを固定コピーする。callbackで現在contextの世代を読むだけにせず、この固定値・event IDと比較する。旧pending slotは取消しまたは取出し確認まで再利用しない。4clock保持値はqueryで取得可能にするが、そのqueryはstateを進めない。

timer callbackは古い世代/IDなら状態変更前に拒否する。期限処理後に次期限を予約する。journal rawでtimer start/stop/scale/warmが変化したら、backendの次timer/native予約を更新する。古いCPU event内から同時刻のclass0を後付けしない。期限<=raw CLKはraw適用前に完了させ、新規timerの初回deadlineはCLKより後であることを検査する。

class2 callbackの中から同時刻class0/1を追加すると既存SCHED-ORDER-CHECKに反する。callbackで過去順へ戻す修復やraw E-ADDによる迂回は禁止。正常経路でこの条件になるならdriverの予約不備として止める。

E-CAPACITY=128は全機器で共有する。journal ringの容量とscheduler空きの両方が必要であり、128件のrawを常時確保できるとは扱わない。source内の次timer/nativeはそれぞれ1件とし、生成時に容量・event serial・時刻overflow・generation overflowを検査する。cancelを伴う交換では旧予約が解放するslotを含めたnet容量を検査し、必要serial個数も先に検査する。raw E-ADDにtransaction/reservation APIはないので、単一thread・再入禁止の制御部でpreflight→cancel/addを実施する。owner以外のcallbackによるraw queue改変は禁止する。

## front予約から公開まで

**2661時点ではOTBにjournal hookがなかった。後に2674で予約・公開・取消hookを実装し、2681でOC配送へ接続済み。** 以下は導入前の設計履歴であり、現行APIはOPN_JOURNAL_HOOKS.md/OPN_CONTROL.mdを参照する。 既存public API単独・observer未設定時の挙動は維持し、field追加なら/OTB変更とcaller再確保を明示する。sourceがまだ存在するかのようなAPI名を先に公開しない。

frontのADDRESS/DATA/WARMは次のtransaction envelopeを使う。

1. binding/時刻/BUSY/phase予測/世代/sequenceの事前検査を行う。
2. immutable payloadの元情報を決定し、journal ringのFREE slotをRESERVEDへする。対応SCHED-EVENTもfront raw変更前に登録する。queue満杯等ならfront rawを変更しない。
3. 現OTBの先行timer/phaseとraw commitを行う。
4. **raw commit直後、外部GPIO callbackより前**に、予約slotを非throwの内部操作でCOMMITTEDへ公開する。
5. 外部GPIO output observerを実行する。正常returnの有無でjournalを再追加しない。

単一threadで予約中のscheduler dispatchは起きず、observerも同じcontrollerのmutationへ再入できない契約とする。RESERVED payloadが実際に配送されたら不整合エラーとして停止する。

DATAの公開点はFM/SSG/timer write、BUSY/NOW/statusの全commit後かつGPIO callback前。ADDRESSはaddress/scaleとOPT/OPH scaleの整合commit後、WARMはtimer/FM/OPN/phaseのwarm処理後。複数cell間の途中throwを外部へ成功と見せない。各commit経路でcallback-freeの公開点を1箇所に絞る。

envelopeにはraw処理開始前/RAW-STARTED/全commit公開済みの段階も記録する。RAW-STARTEDは最初のraw変更より前に立てる。事前にRESERVEDへした後、raw開始前のまま失敗したらeventを取消しslotをFREEへ戻す。RAW-STARTED後かつ公開前の予期しないthrowでは、raw未変更と推測して取消さず、DIVERGEDを立てslotとeventを診断用保持する。部分的なrawを正常なCOMMITTED recordとして再生しない。既に完了したfront timer expiry等は現OTB方針どおり残り得る。raw commit済みならslotを取消したりvalueを変更したりしない。GPIOthrowでもCOMMITTED eventは残す。front raw commit後にpublishが失敗し得るgeneric外部xtは使わず、検証済み内部storeで公開する。

予約前のpreflightはfront全体のtransaction化を意味しない。先行expiryのreload overflowやGPIO input throwなどの既存部分commitは保持する。readはraw slotを消費しないが、失敗後のsource NOW max検査を保つ。

## replay、例外とDIVERGED

backend replayはAPPLYINGを立て、generation/clock/sequence/addressを検査し、全ての事前検査を終えてからnative stateを変更する。正常適用後はCONSUMEDへし、event IDを切り離してslotをFREEへ戻す。記録内容の再利用はeventが取消済みまたは取出し済みと確認してからに限る。

旧slot pointerだけでstale判定しない。owner/epoch/generation/sequence/event IDを合わせて検査し、cold再bindでは保留IDを全取消しして世代を増やす。guard中/in-flightでのdetach/rebindを拒否し、世代/serialをwrapしない。

| 状態 | 扱い |
| --- | --- |
| frontがbackendより先行、COMMITTED journalが未配送 | 正常なlag。DIVERGEDではない |
| front GPIOthrow、raw COMMITTED recordは保持 | 元errorを伝えて実行停止。書込みは失わない。自動再試行せずcallerがfront外部副作用を診断する |
| front precommit失敗、予約取消成功 | raw replayなし。既完了expiry等の部分状態は診断する。安全な命令resumeは保証しない |
| raw commit済みなのに予約/公開が欠落、不正payload、sequence/address/generation不整合 | DIVERGEDをstickyにして新front write/replay/driver mutationを拒否 |
| backend timer/FM/native stepが途中throw、または更新後の次予約を確保できない | DIVERGEDをstickyにする。既commit stateと失敗slotを診断用保持、イベントは自動再試行しない |
| backend raw適用後のconsumer callbackがthrow | 外部作用はrollback不可。DIVERGED/停止として診断し、再送しない。通常backend GPIO callbackは0なのでこの経路を作らない |

DIVERGEDは単なる時刻差の比較ではなく、入力列の一度適用とnative進行の保証が失われたfaultを表すproject契約。元error・元CLK・sequence・operation・front/backend NOW・失敗event IDを保持し、pure診断getterを許す。guardはCATCHで解除する。復旧はmachine/入力chainを停止し、cold epochから全componentとqueueを明示再初期化する。front FM copy、自動warm、欠けたrecordの推測生成、自動retryでの復旧は行わない。

backendの次timer/native予約は計算・範囲・必要空き/serialを可能な限りstate変更前に検査する。次periodがraw register書換えで初めて確定する経路では、scratch計算または予約交換planを使い、native state変更後に通常の容量不足が起きない設計にする。回避不能な内部不整合はDIVERGEDにして止める。

## 分担と完了条件

| 子task | 編集対象の案 | 成果物/完了条件 |
| --- | --- | --- |
| 2661 この設計 | この文書のみ | 現行APIとの対応、未実装接点、時刻/commit/例外境界を根拠とともに確定 |
| 2662 backend context/replay | 新audio backend runtime/test/doc | 独立FM/OPN/OPT/OPH、ADDRESS/DATA/WARM、normal/CH3/CSM/SSG-EG、二重適用/世代/address不正を人工試験。driver前はnative stepを手動で明示 |
| 2663 front journal queue | 新control/queue/test/doc、許可後OTB内部接点 | pre-reserve→publish→GPIO。容量/serial/throw/不正generation、rawを失わないこと、既存OTB685項目維持 |
| 2664 native driver/held DAC | 新driver/test/doc、backend拡張 | native点のみ予約、非native fastskip、DAC保持、timer順、prescale/warm/indexwrap、次予約失敗preflight、DIVERGED cleanup |
| 2665 原本統合比較 | verification C++/Python/fixtures/doc | 固定ymfm MAXからraw/state/native4clock-held列を2回exact。自然進行と注入/巨大算術を区別、変造負例、全既存audio回帰 |

2665の比較ではcold原点0、入力元CLK、native72clock（標準scale6）と4clock保持gridを固定し、遅延補正・位相合わせ・振幅正規化を入れない。原本integer DACと保持値をexact比較する。native tick前後のphase/EG/key/CSM/feedback、timer status/IRQ/deadline、OPH index/ticksを別列で記録し、frontの非clock shadowをnative operator stateと比較しない。

最低限の統合列は、全prescale遷移、CLK72前write、全8algorithm/FB0..7、KEY/CH3/CSM/SSG-EG、同時刻TimerA/B→mode/KEY write→sample、warm、GPIOthrow-after-publish、queue満杯/serial枯渇、stale epoch/pending-generation/ID、double replay、selected-address不一致、timer/native次予約失敗を含む。indexwrapは注入fixtureと明記し、自然時間で数十億sampleを実行したとはしない。fixture・固定source SHA・compiler/Sigma版/hash・全生成物hash・2回再現結果を.workのreportへ保存する。

5葉は工程の所有区分であり、各実装が25分で終わるとの保証ではない。着手時点で30分以上と判明したら、例えば2664を「timer/native予約と順序20分」「DAC保持/prescale/wrap25分」、2665を「原本採取器と基本列25分」「例外/変造/全回帰25分」に分ける。SSG/host PCMはここへ追加せず2359で別に実装する。

MAIN端子へのtimedbus登録・sound gate/MISC32・PIC source4/ACKは2632、SSG resamplerとhost PCMは2359。backend timerは内部IRQ lineを保持するが、PIC observerの具体配線は2632まで0を保つ。CSMはbackend TimerAからFMへ通知し、front shadowをcopyしない。

## 2661で確認したこと・未実施

現行sourceのOTB PREPARE/DATA FINISH→GPIO、OPT advance→FM write、FM-CHIP-STEPの順序、OPH strict-before/indexwrap、schedulerのclass/device/order、E-CAPACITY/serial/CANCEL/POPを読取確認した。根拠は上記の実在ファイルと [TIMEDBUS](OPN_TIMED_BUS.md)、[PHASE](OPN_PHASE.md)、[EVENTS](../EVENTS.md)、[NOTIFICATIONS](../NOTIFICATIONS.md)、[SCHEDULER](../SCHEDULER.md) にある。

固定ymfmは `7c14828549bcfc0fde5347aa32518eb25386d68b`、原本generate/update_prescaleの固定URLはOPN_PHASE.mdに記録済み。本設計は既存の原本比較結果に合わせるproject glueであり、ymfmにjournal/二重front-backend機構があるという主張ではない。

このtaskではruntime、test、scheduler、OTB、Git/tqueを変更せず、波形生成や統合試験も実施していない。後続で原本コードをForthへ翻訳する場合は、既存方針どおりBSD著作権/条件を維持し、独立glueのMITとの由来を区別する。
