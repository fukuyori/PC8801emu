# YM2203のレジスタbusとSSG I/O

`src/audio/opn-io.fs` はYM2203のaddress/data/status bus、SSGのraw registerとPA/PB方向、BUSY、prescale選択metadata、表現済状態のwarm resetを提供する。MAIN44/45の接続は [OPN_MAIN.md](OPN_MAIN.md) を参照。timer進行・IRQは2475、SSGのtone/noise/envelopeは2472〜2474で、今回のstatus読出しをtimer完成とは扱わない。

固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の[ym2203 bus](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L693)、[ssg read/write](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.cpp#L237)、[方向bit定義](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.h#L124)をForthへ移したBSD-3-Clause派生物。Copyright(c)2021 Aaron Giles、全文をsource先頭に保持する。独自caller-owned配置・時間検査・callback APIはMIT。

## 配置とAPI

`PC88-OPN` vocabularyを使う。callerは104bytesの `/OPN` と、別領域の `/FM` を確保する。先にFM-RESETを行い、そのFMをOPNへ借用させる。OPN-INITはborrowed FMを変更せず、自身だけをaddress0・prescale6・SSG16bytesゼロ・BUSY/flags/NOWゼロへ初期化する。

| API | スタックと契約 |
| --- | --- |
| `OPN-INIT` | `( fm opn -- )` cold bus初期化。nullは変更前に拒否 |
| `OPN-WARM-RESET` | `( opn -- )` 現時刻のまま表現済engine/register状態をreset。EG counterなどを保持 |
| `OPN-ADDRESS!` | `( byte now opn -- )` addressを選び、2D/2E/2Fならprescale metadataを変更 |
| `OPN-DATA!` | `( byte now opn -- )` 選択registerへ書込み、BUSY期限を更新 |
| `OPN-DATA@` | `( now opn -- byte )` SSG dataだけを読む。選択addressが10H以上なら0 |
| `OPN-STATUS@` | `( now opn -- byte )` 注入flagsとBUSYを合成 |
| `OPN-ADDRESS@` / `OPN-PRESCALE@` | `( opn -- n )` 現在の選択値 |
| `OPN-SSG-REG@` | `( reg opn -- byte )` 00〜0Fの診断用raw latch |
| `OPN-INPUTS!` | `( pa-xt pb-xt opn -- )` input callbackを設定 |
| `OPN-OUTPUTS!` | `( pa-xt pb-xt opn -- )` output observerを設定 |
| `OPN-STATUS-FLAGS!` | `( flags opn -- )` 下位2bitを明示注入する接続口。現段階はtimerではない |
| `OPN-FM-DIVIDER` | `( opn -- chipclocks )` native FM tickのprescale×12 metadata |
| `OPN-SSG-CLOCK-RATIO` | `( opn -- numerator denominator )` input clockに対するSSG effective clock比 |

bus引数byteは下位8bitへ正規化する。`now`はnsではなく、チップ入力clock単位の非負・非減少整数。同じnowで複数bus操作ができる。過去/負時刻、BUSY期限のsigned cell上限超過は `OPN-TIME-ERROR`（-9011）。nullやzero-initialized未初期化contextは `OPN-STATE-ERROR`（-9010）、診断SSG reg範囲外は `OPN-ARGUMENT-ERROR`（-9012）。任意の未初期化pointerや無効xtを安全に復元するAPIではない。

borrowed FMはOPNより長く保持し、別chipには独立FMを用意する。OPN raw contextは自身のaddressをmarkerとして持つので、別の領域へ単にコピーして実行contextとして使わない。SAVESYS起動時にはFM/OPN/callbackを再構築する。

## bus・方向・BUSY

address書込みはBUSYを開始しない。data書込みはSSG/FMのどちらでも `now+32*prescale` までBUSY。status bit7は `now < busy_end` のときだけ1で、期限ちょうどでは0。BUSY中の再書込みも受け付け、期限を新しく設定する。status読出しはflagsを消さない。

00〜0Fのdata書込みは16byteのraw SSG latchへ格納し、10〜FFは既存FM-WRITEへ渡す。SSG各registerの不要bitもreadbackではそのまま返し、音声側のbit maskは消費側の担当。FM registerをdata portから読み返すことはできず0を返す。タイマーflagの自動設定、mode27Hによるtimer制御/flag解除、IRQ出力は未接続。

SSG reg7 bit6/7はそれぞれPA/PBで、1=output、0=input。input modeではinput callbackを呼び、0xtなら本プロジェクトの未接続入力方針としてFFを返す。ymfm_interface基底のexternal_read既定値は0であり、基底と同じ既定値という意味ではない。output modeのreadは保存済みE/F latchを返す。input中でもE/Fのwriteはlatchに残るが外部outputを呼ばず、output中のE/F writeだけobserverを呼ぶ。方向reg7の変更だけではlatchを外部へflushしない。0xtのoutputは無操作。

SSG0D shape書込みは今回raw保存のみ。同値を書き直したときも本来のenvelope resetが必要になるので、後続SSG実装はraw値のpollだけで完結させず各writeを受け取る接続を追加する。今回tone/noise/envelopeの進行を実装したとはしない。

## callbackと失敗状態

input xtは `( now opn -- byte )`、output xtは `( byte now opn -- )`。inputはread-onlyとして、要求時刻を渡して評価に成功した後にNOWを更新する。throwならOPN/FMは変更しない。callback自身が外部へ行った副作用までrollbackするものではない。

outputはlatchまたはFM、BUSY期限、NOWをcommitした後に呼ぶobserver。throwは伝搬するがchip状態を戻さない。callbackは渡されたcontextを再帰的にread/write/resetしない。inputの返値は8bitに正規化する。callback設定は0またはcallerが用意した有効xtを要求する。

## prescaleと後続へのmetadata

| address書込み | metadataの変更 |
| --- | --- |
| 2D | 6へ |
| 2E | 現在6なら3へ。それ以外は保持 |
| 2F | 2へ |

dataの値ではなくaddressの選択だけで変わる。prescale 6/3/2のnative FM dividerは72/36/24 chipclocks、SSG effective clock比は1/2、1、2。出力fidelityごとの `ym2203::sample_rate()` とnative tickは区別する。今回変更するのはmetadataとBUSY長だけで、FM tick進行、timer予約、SSG再標本化を動かす接続は後続で行う。

constructorのprescale6と、既存ymfm engineのwarm resetは別である。ym2203自身にm_prescaleというfieldはなく、実体はm_fm.clock_prescaleで、update_prescaleがfidelity用のFM samples/outputとSSG resampler関数を設定する。warm resetはこの値を保持し、update_prescaleを呼ばない。native周期metadataとfidelity/output rateを混同しない。

## warm resetの範囲

`OPN-WARM-RESET` は、address、prescale、NOW、hostのBUSY期限、callback設定、borrowed FM bindingを保持する。診断statusflagsとSSG raw16を0へ戻し、FMはFM-WARM-RESETでregister/周波数latch/phase/EG/operator key/SSG invert/channel feedback historyをresetし、FM-EG-COUNTERとprepare countを保持する。未完captureのpending bookkeepingも0へ戻す。外部GPIO callbackは呼ばない。

固定ymfmのfm_engine.resetはEG counterを保持し、channel.resetは古い/新しいfeedbackとfeedback-inを0にする。operator.resetはphase0、attenuation1023、release、invert/key0に戻す。既存FM-RESETはcold resetなので単独ではEG counterも0になり、warmとしてはそのまま使えない。

wholechipのpublic save_restoreでは、warm後にaddress、clock_prescale、EG counterに加えてengine total-clocks/IRQ mask、ym2203 last-FM、resamplerのsample index/last SSG outputが保持されることも確認した。後者の未表現fieldを新しく作ったり、完全chip warm状態と一致したと称したりしない。SSG発振器/timer等を接続する後続作業では、そのengine resetとtimer取消も統合する必要がある。今回のAPIは表現済FM/register/bus状態のwarm resetで、最終音声やresamplerの復元試験ではない。

## PC-88の配線参照

[固定MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L1555)のmk2srは44/45にYM2203を置き、PAはmouse/joystick portのlow4bitにF0Hを合成、PBはbits4/5の2bitにFCHを合成して読む。PB出力bits0/1は同portのpin6/7へ接続する。音源IRQはINT4へ向かう。これらはMAMEの対象ファイルBSD-3-Clause、copyright-holder Angelo Saleseの配線事実の参照で、今回のbusだけではMAIN/SUB I/O、実joystick、mouse、INT4へ接続していない。

## 人工試験

```text
<Sigma実行ファイル> tests/audio/opn-io.fs
python scripts/check-opn-bus.py --sigma <Sigma実行ファイル> --zig <Zig実行ファイル>
```

固定Sigma 0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` で3724件が成功した。既存bus/GPIO/BUSY試験にwarm field保持、raw SSGとpending bookkeeping reset、callback非通知、同時刻の繰返しwarmを追加した。

検証専用 `tests/audio/reference/opn-bus.cpp` は未改変ymfmをincludeし、公開save_restoreだけで前後状態を取得・検査する。private/protectedのアクセス変更は行わない。固定保存長はwholechip482、engine405、operator10、channel6bytesとしてguardし、serialized fieldとdebug operator/channelの公開save_restoreを照合する。prescale6/3/2×EG counter5値（0、1、2、12345678H、FFFFFFFFH）で、表現済状態の**5445行がForthとexact一致**、checkerの5変異も拒否した。入力hostは本プロジェクトの未接続入力方針へ合わせ、external_readを明示FFで実装する。

generated Forth、実行体、cacheは `.work/opn-bus/` に置く。原本manifest、compile/実行終了codeと完了行も検査する。referenceのC++は検証専用で、実行時音源へリンクしない。MAIN44/45は別のglue試験で確認し、この原本比較自体が音声波形、実timer/IRQの完成を意味するものではない。

2598でwarm resetのFM初期化を `FM-WARM-RESET` へ接続し、EG counterに加えてprepare cadence counterも保持、dirty maskを7へ戻すようにした。raw SSG registerとstatusのreset、address/prescale/BUSY/外部callbackの保持は従来どおり。統合単体3726 checks、MAIN接続864 checks、既存native warm5445 rows exact/5負例を確認。prepareそのものの624000整数比較は [FM channel](FM_CHANNEL.md) を参照。


2630で内部commit parts（OPN-DATA-DEADLINE/APPLY/FINISH、OPN-BUS-WARM-RESET）を分離した。公開API・104byte配置・従来callback時点は維持する。partsは外部用APIではない。新しい [front timedbus](OPN_TIMED_BUS.md) はOPT/OPHと接続し、timer modeの二重FM writeを避ける。timed binding中に原OPN/OPT/OPHのmutable APIや内部partsを直接呼ぶことは禁止し、OTB経由を使う。

現在のOPN-WARM-RESETはFM-WARM-RESETへ委譲してEG counterとprepare countを保持する（初期のEG counterだけの手動退避は置換済み）。timed warmはOPT側がFM warmを所有し、OPN-BUS-WARM-RESETでSSG/statusのみclearする。後続MAIN/backend/PICの接続を今回のuntimed回帰へ含めない。
