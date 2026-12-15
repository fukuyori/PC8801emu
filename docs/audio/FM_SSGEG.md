# FM SSG-EGの参照入力と状態列（2553）

FMオペレータの90h群にあるSSG-EGを対象とする。SSG音源の3チャンネルとは別の機能。参照は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`（BSD-3-Clause、Copyright (c) 2021, Aaron Giles）。実行版へC++を組み込まず、まず未改変の原本から比較用状態を採取する。

入力は `tests/audio/fm-ssgeg-cases.json`。enabled mode0..7とdisabled対照を、AR31のfast/AR20のslow_attack各profileで作成した計18件。全caseでFNUM=8809、DT0/MULT1、TL0、D1R/D2R28、SL0、RR15から始める。最初の768tickではKEYを保持し、fastの繰返し形状を複数周期通す。各caseは新規engineでresetし、2048FM engine tickを進める。

| tick | 操作 |
| --- | --- |
| 0 | 全patchを設定しO1だけKEY ON |
| 768 / 896 | KEY OFF / 再KEY ON |
| 1152 / 1216 | TL63 / TL0 |
| 1280 | AR31へ変更。途中rate変更と初期attack特例を区別 |
| 1536 | enabledなら(mode+3) mod8へ変更 |
| 1600 / 1664 | SSG-EG disable / 元modeを再enable |
| 1792 | 最後のKEY OFF |

各tickで明示writeを配列順に実行してからengine.clockする。単位はFM engine tickで、音源入力clock/ns/host標本ではない。state/phaseはclock後、operator raw出力はその状態から取得する。

## 8モードと採用する原本規則

根拠は原本 `ymfm_fm.ipp` の [clock_ssg_eg_state](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L623)、start_attack/start_release、clock_envelope、envelope_attenuation。原本の注釈や図を転載せず、後続実装で比較する条件を整理する。

| mode | 反復/保持 | 反転 |
| --- | --- | --- |
| 0 | 反復、SSG再開で位相もreset | 初期非反転 |
| 1 | 1回後に保持 | 最終raw減衰1023・非反転 |
| 2 | 反復、位相継続 | 周期ごとに反転切替 |
| 3 | 1回後に保持 | 最終raw減衰512・反転 |
| 4 | 反復、SSG再開で位相もreset | 初期反転 |
| 5 | 1回後に保持 | 最終raw減衰512・反転 |
| 6 | 反復、位相継続 | 初期反転、周期ごとに切替 |
| 7 | 1回後に保持 | 最終raw減衰1023・非反転 |

SSG状態判定はraw減衰bit9を見て、通常EG更新の前に行う。非attackの線形増分はraw減衰512未満で4倍、attackの指数更新まで4倍にはしない。保持モードのattack中処理、連続モードの再attack、release中の最大減衰強制を分ける。反転は出力時の `(512−attenuation) AND 1023` と通常KEY OFF時の減衰変換へ影響する。KEY ONによる再attackとSSGによる再attackは、位相reset/初期反転設定の扱いが異なる。これらは後続2554/2555でForthへ実装する。

## 採取と検証

```powershell
python scripts/render-fm-ssgeg.py
python scripts/render-fm-ssgeg.py --help
```

検証専用MIT wrapper `tests/audio/reference/ssgeg.cpp` は未改変原本のengine.clock、operatorの公開debug/cache/compute_volumeと公開save_restoreを読む。10byte保存形式はphase0..3、atten4..5、stage6、inverted7、applied KEY8、live KEY sources9。phaseと反転は公開getterにも照合してから解釈する。wrapperへSSG-EGの更新規則を再実装しない。

採取列はtick、EGcounter、raw減衰、stage、raw32bit位相、applied KEY、live KEY sources、反転、operator raw出力、AR/D1R/D2R/RR実効rate、SL、TLの15整数。ケースごとに別processで2回採取し、byte単位で再現を確認する。全18件36,864行・552,960整数を採取した。

独立条件として、KEY edge、disable後の反転解除、disabled対照の非反転、fast各保持modeの最終raw値/反転、mode0/4の複数位相reset、mode2/6の反転切替と位相継続を検査した。各caseのKEY edge変造18件を拒否した。入力header/全18組/byte範囲/時刻順と初期patchを検証する。

原本10fileをsnapshot verifyしてからZig0.17.1/C++14で実行した。`.work/fm-ssgeg-reference/result.json` に列定義、各入力/状態hash、suite/wrapper/checker/vendor/実行ファイルhash、compile commandと実compilerを保存する。開始時に旧成功報告を除去する。

これは**原本の参照状態採取と条件検査**。ForthのSSG-EG、native PCM、実機、host音声はまだ比較しておらず、報告でもfalseとする。Forth側は引き続きSSG-EGを明示拒否する。後続実装では通常EG/CSMの旧基準も保持し、この列と同じ入力・更新順を比較する。

## 2554：反転・hold・4倍減衰の部品

`fm-envelope.fs` に次の内部部品を追加した。いずれも同固定原本由来のBSD-3-Clauseで、既存先頭の全文通知を維持する。

| API | 契約 |
| --- | --- |
| `FM-SSG-ATTEN@ ( ch slot fm -- effective )` | 保存反転flagに従うraw減衰の変換。TL加算前 |
| `FM-SSG-LINEAR ( attenuation increment enabled -- next )` | enabledでは512未満に4倍increment、それ以上は維持。disabledは通常increment。最大1023 |
| `FM-SSG-CYCLE ( ch slot fm -- restart )` | 半値境界のhold/交互反転/位相reset/release最大値を処理し、連続modeのdecay/sustainでは再attack要求を返す |

`FM-SSG-LINEAR` はattenuation0..1023、increment0..16を検証する。`FM-SSG-CYCLE` はdisabled時に反転を0へ戻し、enabledで512未満なら状態を保つ。部品自身は再attackを実行しない。現在の実行時CLOCK/PREPAREはSSG-EG拒否を維持し、2555で再attack・KEY境界と同時に接続する。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/fm-ssgeg-parts.fs
python scripts/check-fm-ssgeg-parts.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3で37,509 checks成功。全1024減衰×反転2、全1024減衰×17increment×enabled/disabled、全rawmode/4stage/反転2の境界とrestart要求を確認した。通常attack73、D/S45、release116、CSM112 checksも成功した。

原本operator.clockを使う部品oracleで2,384行（cycle336、linear2,048）がForthと完全一致し、2回再現・4負例拒否を確認した。clock側のEG更新を止めてhold/位相だけを見る試験と、native実効rate/増分で4倍線形更新を見る試験を分ける。再attackが必要な連続modeのdecay/sustain・512以上は部品比較から除外し、2555の完全列で扱う。raw保存値の注入は検証専用。報告は `.work/fm-ssgeg-parts/result.json` に実装/検査器/Sigma/native入力hashとともに保存する。これは完全なSSG-EG実行時やnative PCMの一致ではない。

## 2555：実行時への接続

上記の「未接続」「SSG拒否」は2554までの状態。2555で全8modeを通常のFM実行経路へ接続した。SSG cycleを毎FM tick、通常EGのdivider判定より先に処理する。連続modeでdecay/sustainから再attackし、KEY由来のattackとは位相resetと初期反転の設定を分ける。KEY OFFは反転raw減衰を変換して反転を解除する。operatorの出力は反転後の減衰へTLを加え、quiet判定は原本どおりraw減衰に従う。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/fm-ssgeg.fs
python scripts/check-fm-ssgeg.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

新単体93 checks成功。全8modeのKEY ON/OFF・反転減衰補正、4連続modeの再attack・位相reset/保持と反転引継ぎ、出力TL/純粋getter、disable時解除を確認した。旧拒否期待は受理・counter更新・CSM消費の検証へ置換し、attack73/D-S45/release116/operator24/channel80/CSM118/部品37509 checksが成功した。channelの2件減少は、受理したclockで全contextが不変という古い拒否条件を削除したため。CSMはSSG slotと共存する全KEY/live確認を増やした。

18caseの完全列は36,864行・552,960整数がForthと原本で完全一致した。engineのdirty/cadenceを用いてclockし、全15列とoperator raw出力を比較する。Forth側を2回採取して再現を確認し、54負例を拒否した。phase移動・正規化・許容差は0。getter前後の全FM contextも不変を要求する。報告 `.work/fm-ssgeg/result.json` に元参照reportと全runtime source/Sigma hashを保持する。

この結果はFMオペレータ状態・raw出力の比較で、全FM channelのDAC後PCM、SSG-EGとCSMの全組合せ、host音声、実機を同時に確認したものではない。全体の通常/CH3/CSM/native PCM回帰は2556で行う。

## 2556：DAC後PCM・12operator・既存回帰

```powershell
python scripts/check-fm-ssgeg-pcm.py --sigma ./.work/sigma-fixed/bin/sigma.exe
python scripts/check-fm-ssgeg-pcm.py --help
```

同じ18入力へALG7を設定し、O1をcarrierとして実ym2203.generateのDAC後PCMと比較した。入力eventはFM tick×72へ変換し、5000tick/90,000標本まで進めてKEY OFF後の静音も確認する。加えて全12operatorへ8modeを分散し、ALG/FB、通常KEY、mode変更、SSG disable/enable、CH3特殊周波数、明示CSM満了、warm resetを組み合わせる3profileを比較した。原本wrapperは既存未変更 `reference/csm.cpp` を使用する。

**21case・1,890,000 native標本が整数exact**、3つの混合profileは**1,500,000状態整数もexact**。全Forth列を2回生成して再現し、PCM/状態/4clockずらしの69負例を拒否した。全caseに非ゼロ出力があり、末尾4900tick以降はゼロを要求する。原本のquiet/active channel判定・FM channel出力を通して比較しており、単一operator getterの比較だけで代用しない。報告 `.work/fm-ssgeg-pcm/result.json` に入力、生成Forth、全runtime、wrapper、検査器、compilerとSigmaのhashを記録する。音声の位相探索、正規化、許容差は0。

SSG-EG接続後の通常基準も再実行した。

- 通常EG 1,610,716行・8負例、prepare 624,000整数・3負例を保持。
- channel 2,583,549 scalar行、11固定PCM、4単独CH3 PCM、2本の3ch人工PCMを保持。
- CSM 4,000,000整数・720,000 native標本・48負例を保持。
- CH3全16mode遷移等の4096組と長期列はcomplete=true、4,239,600整数・763,128 native標本・1032負例を保持。

canonicalは通常EG `213438a8012eda53e8ae38b9f457c5746300c974f2971372f2685e7b97413cab`、prepare `9c978510d3b56628a7a4f2eb26d36723eec324748a5eac459347a4df1f8c935c`、channel `0809612f05df28cc8480778a59d87938885c905c2ea825b212d1be31f2ba1c58`、CH3 profile配列 `df9df73181033a7a867129e9a62f234937d2185f249fab0b3951c1882799c3a4` を維持した。古い結果の流用ではなく、現在source hashを持つ報告へ更新した。

ここで全レジスタ値・全KEY組合せ・全rate・全時刻の直積を検査したとはしない。CSM満了は比較器が明示注入し、実timer期限とCPU busの接続は2607以降。host audio/resampling、Linux/macOS、実機は未確認。
