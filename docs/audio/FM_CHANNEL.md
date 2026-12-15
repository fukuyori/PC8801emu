# FMチャネル：algorithm 0〜7・feedback（2484〜2486）

`src/audio/fm-channel.fs` はYM2203の全8algorithm・feedback0〜7をForthへ接続する。出力getterはcaller-owned context全体を変更しない。CSM明示通知は [FM_CSM.md](FM_CSM.md)（2599）、SSG-EGは後続。2598でprepare管理headerを追加し `/FM`=2024byteへ移行した（[FM_RUNTIME.md](FM_RUNTIME.md)）。

## APIと未対応条件

`PC88-FM-CHANNEL` vocabulary。必要時に `fm-operator.fs` をincludeする。

| API | スタック・契約 |
| --- | --- |
| `FM-CHANNEL-SAMPLE` | `( ch fm -- raw )` rshift0・clipmax32767のDAC前値 |
| `FM-CHANNEL-OUTPUT` | `( rshift clipmax ch fm -- raw )` 原本と同じsigned shift・clip順による出力 |
| `FM-CHANNEL-CLOCK` | `( fm -- )` 事前検査→履歴shift→dirty/cadence prepare→EG/phase→全ch capture-pending |
| `FM-CHANNEL-CAPTURE` | `( ch fm -- )` clock後の新O1値をfeedback inへ1回だけ保存 |
| `FM-CHANNEL-CAPTURE-ALL` | `( fm -- )` 全chのcapture可否を事前検査して保存 |
| `FM-CHANNEL-FB-OLDER@`, `FM-CHANNEL-FB-NEWER@`, `FM-CHANNEL-FB-IN@` | `( ch fm -- sample )` 各履歴を参照（診断用、ch範囲のみ検査） |
| `FM-CHANNEL-CAPTURE-DUE?` | `( ch fm -- flag )` 現tickのcapture待ち |

rshift=0..31、clipmax=0..32767。範囲外は `FM-CHANNEL-ARGUMENT-ERROR` (-8906)。chは既存0..2の検証(-8900)。reg27 bits6..7==2（原本のCSM判定）は `FM-CHANNEL-UNSUPPORTED-ERROR` (-8905)。SSG-EG enabled slotは既存-8904。

sample側は選択ch・4slotのSSGを先に検査する（2599でCSM80の拒否を解除）。CLOCK側は**全3ch・全12slotをclock開始前に検査**するため、後方chの未対応設定で途中までcounter/EG/位相を進めることはない。履歴shiftはoperatorのPREPARE/EG/phaseより前に行う。通常KEY PREPAREは履歴を変更しないため、原本のPREPARE→channel履歴shiftとも観測結果は同じ。getterを何回呼んでもcounter・KEY・EG・phase・予約セルは全て不変。

## 固定原本とrouting

基準ymfmは `7c14828549bcfc0fde5347aa32518eb25386d68b`。`output_4op` の該当routingをForthへ翻訳したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。独自APIと検証wrapperはMIT。原本は未変更。

根拠は [fm_channel::output_4op](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L969-L1075)。論理slot O1/O2/O3/O4はレジスタのoffset0/8/4/12、物理operator indexは0/6/3/9（各ch加算）。評価順は論理O1→O2→O3→O4。

| algorithm | O2への入力 | O3への入力 | O4への入力 | carrier |
| --- | --- | --- | --- | --- |
| 0 | O1 | O2 | O3 | O4 |
| 1 | 0 | O1+O2 | O3 | O4 |
| 2 | 0 | O2 | O1+O3 | O4 |
| 3 | O1 | 0 | O2+O3 | O4 |
| 4 | O1 | 0 | O3 | O2+O4 |
| 5 | O1 | O1 | O1 | O2+O3+O4 |
| 6 | O1 | 0 | 0 | O2+O3+O4 |
| 7 | 0 | 0 | 0 | O1+O2+O3+O4 |

各入力は、**合計してから算術右shift1bit**して対象operatorの整数位相へ加える。負の奇数は負方向へ丸める（-3>>1=-2、-16335>>1=-8168）。`FM-CHANNEL-MOD-PHASE` はこの内部補助で、符号付きfloor shiftを使う。位相+modulationが負値や大きな値でも、既存operator lookupの低10bit maskへ渡すので原本のuint32 wrapと同じ最終indexになる。

OPNのopoutはsigned16で、2operatorの合計は最大±16336以内なので中間clipは行わない。algorithm 0〜3の最終carrierはO4のみ。原本はまずO4にrshiftを適用し、追加carrierを加えるごとにclipするため、**0〜3ではclipmaxに対する無条件clipがない**。例えばrshift0/clipmax1でもO4=8168は8168のまま、rshift1/clipmax0なら-8168→-4084のまま。0〜3ではclipmaxは範囲検証のみ。

2484のRAW→最後にshiftという構成は、O4単独の0〜3に限り同値。2485では内部を `FM-CHANNEL-ROUTE` の4operator値とOUTPUTのcarrier合成へ分け、API署名を維持して **carrierごとsigned shift→追加のたびclip** へ置き換えた。RAW/SAMPLEはrshift0・clipmax32767のデフォルト出力を返す。

初期値は `O4 >> rshift`（無条件clip無し）。alg7でO1、alg4〜7でO2、alg5〜7でO3をこの順に加え、**各追加の直後**に `[-clipmax-1, clipmax]` へclipする。原本の `int32_t clipmin = -clipmax - 1` を保持するのでclipmax0なら[-1,0]、clipmax1なら[-2,1]。一度clipした値へ次を加えるため、最後に全総和をclipする方法と異なる。

例えばalg7の(A,B,C,D)=(8168,-8168,8168,-8168)、clipmax1はD+A→0、+B→-2、+C→1で最終1（全総和を最後だけclipすると0）。各carrier=25でrshift1なら12×4=48（総和後shiftの50とは異なる）。各carrier=-25なら-13×4=-52。これらを単体試験でも数値固定する。

## feedback履歴とCLOCK/CAPTURE

[原本output_4op](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L980-L988) のO1変調量は、FB=0なら0、FB=1..7なら `(older+newer) signed>>(10-FB)`。通常のmodulator用half shiftをさらに加えない。O1の位相へこの値を加え、低10bitの波形lookupへ渡す。FB7ならshift3、FB1ならshift9。負の合計もfloor。

[原本channel clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L875-L888) の順にolder←newer、newer←前tickのinを移す。原本output_4opは今回のO1をinへ書くが、Forthはgetterを純粋に保つため、この保存だけを明示CAPTUREへ分離した。FB=0でも毎native tickで新O1を記録し、途中FB enable時に正しい過去2値を使う。KEYON/OFF・FNUM/DT/multiple/ALG/FBの変更で履歴をresetしない。

既存channel cell3/4/5/6がolder/newer/in/pending、cell7は予約。`/FM`=2008byteは不変、FM-RESETで全履歴・pending=0。順序:

```text
write registers (previous tick capture is already complete)
FM-CHANNEL-CLOCK       # shift old histories; prepare/EG/phase; all pending=1
FM-CHANNEL-SAMPLE      # read as often as needed; entire context unchanged
FM-CHANNEL-CAPTURE-ALL # save O1 to in; pending=0
hold the DAC output until the next native tick
```

未CLOCKのcapture、同tick二重capture、capture未完のまま次CLOCK、部分capture後のCAPTURE-ALLは **FM-CHANNEL-SEQUENCE-ERROR (-8907)** で、各処理の変更前に拒否する。CAPTURE-ALLは全chを事前検査するため、一部を更新してから失敗しない。個別CAPTUREを使うなら3ch全てを個別に完了する。FB0でも同じ手順が必要。

CLOCKとcaptureの間にレジスタ・位相・EGを書き換えない低level契約。書込み前にcaptureを完了する。FM-WRITEを横断してこれらの変更を自動検出する機能ではない。getterはcapture前後で同じ出力を返す（inは次CLOCKまで変調へ影響しない）。

## 検証手順

PowerShell、repo root:

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-channel.fs
python scripts/check-fm-channel.py --sigma ./.work/sigma-fixed/bin/sigma.exe --reference-dir ./.work/audio-main-check
python scripts/check-fm-channel.py --help
```

実行版は固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` のSigma0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。Zig0.17.1、C++14/-O2で検証専用 `tests/audio/reference/channel.cpp` を構築する。未改変ymfm_opn.cppをincludeし、ssg/adpcmの原本をリンクする。runtimeへのnative組込みはない。

全build/cache/tmp/生成物は **`.work/fm-channel/`**。channel.exe、dump.fs、oracle.txt、forth.txt、result.json、および4ケースの入力Forth・時刻列・PCMを保存する。結果JSONに固定参照SHA、compiler/版/command、Sigmaの実行パス/版/hash、runtime/入力/原本manifest/output hashを記録。

### 2484の原本channel関数と実tickの比較

検証wrapperは原本 `debug_channel(0)->output_4op()` を直接呼ぶ。Forthのrouting式を検証wrapperで再実装しない。静的状態は公開operator save_restoreでphase/EGだけを注入し、長さ10byteを検査する。

| 比較 | 行数 |
| --- | ---: |
| ALG4種×patch3種×base phase全1024×shift6種×clip3種 | 221184 |
| 大きな負mod・最大phase等の境界6vector×ALG4×shift6×clip3 | 432 |
| ALG4×4096tick×14値 | 229376 |
| 合計 | **450992** |

shiftは0,1,2,7,15,31、clipは0,1,32767。各base phase pに対して4slotの整数位相をp,3p+37,5p+253,7p+511とし、小数bitもslotごとに0,257,514,771を設定する。patchは全EG/TL0の最大幅、EG=(0,7,127,511)/TL=(32,24,16,0)、EG=(0,0,897,0)/TL=(0,1,0,16)。quietなmodulator、負の合計、位相foldを含める。境界には(767,0,767,0)や最大整数phase0x3fffffを含み、通常rangeを大きく下回る負のmodも原本へ照合する。

実tickの14値はchannel raw、返却EG counter、各4slotのattenuation/stage/phase整数部。通常KEYOFF/ON、途中algorithm変更、FNUM変更も含む。ForthはFM-CHANNEL-CLOCKを使用し、sample前後の**context全2008byte**が不変であることを静的各18出力と全tickで検査する。

### 既存algorithm 0〜7のDAC後PCM比較

既存 `fm_algorithm_0..7` を変更せず使用し、suite/header/hash chain・元render実行ファイル・入力/ログ/PCMを既存checkerで検証する。各ケースのalgorithm値とFB0、各slotのmultiple/TL/AR/D1R/D2R/SL/RR/SSG無効、FNUM/BLOCK、通常KEY全4slotという固定入力条件も機械検査。algorithm/patch TL/KEY bitを崩した24負例を拒否する。

Forthは各caseでFM-RESET、同時刻のwriteを入力順に適用した後、time0,72,144,...にCLOCK→SAMPLE→CAPTURE-ALLを行う。rawを次tickまで4clock単位で保持し、既存のDAC roundtripを検証側で適用する。channel0だけの入力で他chは静音、SSGは参照で静音と確認したため、4出力形式 `[DAC後FM,0,0,0]` にして比較する。SSGのForth生成や複数FMchの加算・clipを検証したという意味ではない。

各case **65536frame**、全時刻・整数値の完全一致を要求。clock offset0・振幅正規化無し・許容誤差0。PCMの1整数変更と1frameずらしの計16負例を拒否する。native時刻・DAC前channel raw・DAC後FMを区別し、一般algorithm routingがこれら8ケース以外で実機と一致するとは主張しない。

2484時点の実測は単体 **33 checks, 0 failures**、原本 **450992行exact**、scalar破壊3負例拒否、4case各65536frame exact、PCM8/patch12負例拒否を繰り返し確認。scalar/PCM/raw hashは再採取でも同値。既存operator24/release116/attack73/D-S45/state2412/phase79/table67343項目の回帰も成功。scalar正規化SHA-256は `61044e5ac010f4713f6d2417bb8b4de49a5097d62c68f7096bfac90829a60e69`。各PCM/hashと入力履歴はresult.jsonに保持する。実機・他OS・host audioは未検証。


## 2485の全8ALG・3ch拡張検証

既存450992行を先頭に保持し、その原本prefixの正規化hash `61044e5ac010f4713f6d2417bb8b4de49a5097d62c68f7096bfac90829a60e69` が変わらないことをchecker内で要求する。その後に次を追加した。

| 2485追加対象 | 行数 |
| --- | ---: |
| 全8ALG×patch3×ch0全1024base phase×shift6×clip3 | 442368 |
| 全8ALG×patch3×ch1/ch2各256base phase×shift6×clip3 | 221184 |
| 3ch×全8ALG×境界6vector×shift6×clip3 | 2592 |
| ALG4〜7×4096実tick×14値 | 229376 |
| clip helperを原本clampへ直接比較する端点・範囲外45組 | 45 |
| 2485追加分 | **895565** |
| 2484を含む総数 | **1346557** |

ch1/ch2のbase phaseは0,4,...,1020の256値に絞り、ch0の全1024値と区別する。4slotの整数位相はp+ch*17、3p+37+ch*47、5p+253+ch*73、7p+511+ch*97、小数bitは(ch*4+slot)*73。TL/EGとch/slotの状態を別々に設定し、原本の各debug_channel(ch)->output_4opへ直接照合する。単一chの結果を他chへ複製する試験ではない。getter前後の全context不変も引き続き要求する。

新4ALGの実tickはKEYOFF/ON、途中ALG変更（7→0を含む）、FNUM変更を行い、raw/counterと4slotのEG/stage/phaseを比較する。FBは全て0、CSM/SSG-EGは無効。native referenceも0〜7の全8既存caseへ拡張し、以前の4PCMの値を保持する。

単体は **54 checks, 0 failures**。既存operator24/release116/attack73/D-S45/state2412/phase79/table67343項目も固定Sigma0.15.3で回帰成功。3chの異なる正負/小振幅、各slotのcarrier routing、carrier個別の負floor、正負clip端点と加算順を確認。原本 **1346557行exact**、scalar負例4件（新しいrouting領域の破壊も追加）、全8case各65536frame exact、PCM16/patch24負例拒否を2回確認し、scalar/8PCM/raw hashも一致した。2485時点ではFB履歴・CSM・SSG-EG・3ch混合DAC・実機は未検証だった。2486の追加比較を後述する。


32767という通常clip上限は4carrierの最大32672を上回るため、通常routingだけではその上下の境界を踏まない。追加45組はclip=0,1,32767、value=-40000,-32769,-32768,-32767,-3,-2,-1,0,1,2,3,32766,32767,32768,40000を、原本の公開 [clamp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm.h#L96-L111) に直接渡してForth helperと比較する。単体でも[-32768,32767]の一致・直外を固定した。

2485 scalar正規化SHA-256は `9a2f6b59e1d82507f3e3153b895bb614f87329b51721e9d0b3b266773a8e712b`。元の0〜3のprefix/hashと4PCMも保持し、新しい4〜7 PCM/hashと合わせてresult.jsonへ記録する。


各operatorのrawピークは±8168だが、複数carrierを持つchannel rawは最大±32672となる。これはDAC前のchannel値であり、既存DAC roundtripや複数ch混合の後の値とは区別する。


## 2486：feedbackと途中周波数変更の追加比較

既存の1346557行（scalar hash `9a2f6b59e1d82507f3e3153b895bb614f87329b51721e9d0b3b266773a8e712b`）を先頭に保持して照合する。FB0数値は同じだが、既存tick生成器も明示CAPTURE-ALLを追加し、FB0から履歴を記録するようにした。getter不変性と履歴commitを混同しない。

| 追加比較 | 行数 |
| --- | ---: |
| 3ch×8ALG×FB0..7×履歴4vector×base phase32×shift3×clip3 | 221184 |
| 8192tick×3ch×18値 | 442368 |
| 追加分 | **663552** |
| 既存を含む合計 | **2010109** |

履歴vectorは(older,newer,in)=(0,0,0),(8168,8168,-25),(-8168,-8167,25),(-25,8168,-8168)。32base phaseは0,32,...,992。static outputは原本関数を直接呼ぶ。旧3ch/full phase範囲は2485の比較を保持し、追加FBの全phase直積を網羅したとは扱わない。

原本channelの公開save_restoreは [signed16×3=6byte](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L825-L833)。長さ6を確認し、旧/新履歴とinを符号付きで読む。各tickの18値はolder/newer/in-before、channel raw、in-after-output、counterと、4slotのatten/stage/phase。Forthはgetter前後を全context比較してからCAPTUREし、原本output_4opがcommitしたinと一致を要求する。ここはdebug channelへの直接呼出しによる履歴比較。

全FB/ALGの途中変更、FNUM・DT・multiple変更、長いKEYOFF/quiet後の再KEYON、短いOFF/ONも含む。capture-before-clock/double-capture/missing-capture/partial-ALL、FB0の履歴記録、負合計のshiftを単体検査する。resetは既存2412項目を保持。

### 実ym2203のquiet最適化を含むnative比較

既存8ALGに `fm_feedback_0_3_7`、`fm_frequency_block_multiple`、`fm_detune_zero_positive_negative` を追加し、固定11caseをDAC後でexact比較する。frequency caseだけ98304frame、他10caseは各65536frame。元8PCM/hashは保持する。source metadata/hash chainと、追加3caseの初期patch・全イベント履歴も機械検査する。PCM変造/1frameずらし22負例、patch/KEY破壊33負例を拒否する。

さらに検証専用 `channel.exe --native` は標準入力の固定人工列を**実際のym2203.generate**へ適用し、81920frame（327680clocks）の3ch混合・DAC後をForthへ照合する。mode/timer/SSGは無効、fidelity最大・prescale6、time0原点・72clock更新/4clock保持。FB0..7の歩進、ALG・FNUM・DT・multiple変更、長いquiet、quiet中のFB変更、その後の再KEYON、短いOFF/ON、FB0期間からのFB7 enableを含む。

100000〜131000clockは原本で完全静音を要求し、132000〜150000と165000〜180000は再発音の非ゼロを要求する。1整数変造と4clockずらしの2負例も拒否する。入力・Forthプログラム・原本/Forth時刻列・PCMのhashをresult.jsonのsynthetic_feedback_nativeに保持する。native-input.txt等は全て .work/fm-channel/。

この比較はdebug channel直呼びとは別に、[engine outputのactive-channel判定](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1328-L1360) を経る実機器クラスを使う。非SSG-EGではeffective EG>=raw EG、power table最大8168なので、raw EG>=832なら全phaseで振幅0（832*4/256=13、8168>>13=0）。releaseでactive判定が消える896より手前からO1値/inは0となる。通常releaseの増分は最大8/EGcycleなので2個の履歴もquiet到達前に0になる。quiet中に原本がoutput_4opを省略しても保持in=0で、Forthのcapture0と同じ。SSG反転やCSMはこの根拠の範囲外で引続き未対応。

実測は固定Sigma0.15.3/Zig0.17.1で単体 **86 checks, 0 failures**、scalar **2010109行exact**、scalar5負例拒否、固定11caseと実native3ch caseも2回exact。scalar/native/hashも再実行で同値。既存operator24/release116/attack73/D-S45/state2412/phase79/table67343項目も回帰成功。syntheticのForth DAC前混合幅は-24870..25173で、この列が16bit DAC飽和端点を踏んだとは扱わない。CSM/SSG-EG・実機・host audio・他OSは未検証。


2486 scalar正規化SHA-256: `3037256b82a13b7ff43de7d69107f5e16a7b5cd608c8bda831b105381955be90`。実native3ch synthetic PCM SHA-256: `642aff11de019bff7999c4455a7230f0e403bfed83100ebbd56d2f64f7f00ea0`、入力SHA-256: `d272400de2a9fe94b45cf0ed4e7c64ffb19bf58f8ee0da23dbead8c4a2def6d3`。旧8PCMのSHAを保持し、追加FB/frequency/detuneの3PCMを別recordへ記録する。native比較は計11固定caseの753664frameとsynthetic81920frameを区別し、全caseが65536frameとは表記しない。


## 2588：CH3特殊周波数の波形・通常KEY境界

**runtimeの変更は行わず**、既存の周波数選択・normal KEY・feedback captureを原本へ追加照合した。原本 [opn_registers::multi_freq/csm](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h#L197-L200) では、27のbits6..7が非0なら特殊周波数、**2（80）のときだけCSM**。40とC0は特殊周波数を選ぶがCSMではない。通常mode0ではCH3全slotがA2/A6、40/C0ではO1=A9/AD、O2=AA/AE、O3=A8/AC、O4=A2/A6。

追加単体:

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-ch3.fs
python scripts/check-fm-channel.py --sigma ./.work/sigma-fixed/bin/sigma.exe --reference-dir ./.work/audio-main-check --ch3-reference-dir ./.work/ch3-reference
```

新単体44項目はnormal/40/C0の選択、全4slot normal KEY保持、mode writeがraw27以外の音源状態を変更しないこと（2598ではdirty maskも7へ更新）、位相/historyをresetしないこと、特殊群内・通常群内の共有high latch、通常/特殊latchの独立を確認する。O3だけをrelease/retriggerして、他3slotの位相を保持しO3だけ位相0へ戻す。80はregへ保持できるが、CLOCK/SAMPLEでは従来の-8905で変更前拒否を継続する。

### 原本の実clockと35値のtrace

以前の2010109行とhash `3037256b82a13b7ff43de7d69107f5e16a7b5cd608c8bda831b105381955be90` を先頭に保持し、**8ALG×2048tick×35値=573440行**を追加。総数 **2583549行exact**。35値はCH3 raw/mode/counter/feedback older/newer/in-before/in-afterの7値と、各4slotの有効BLOCK:FNUM、phase step、EG、stage、raw32 phase、applied KEY、live normal KEYの7値ずつ。

正常周波数と3つの特殊周波数には異なるFNUM/BLOCKを設定し、DT/multipleも4slotで変える。0→40→C0→0、特殊highだけのwrite、AD high→AA low（特殊群共有）、A4 high→A2 low（通常群をch間共有）、O3だけのKEYOFF/ON、FB0→7を含む。raw getter全context不変と、毎tick CAPTUREを継続する。原本cache_operator_dataのblock_freq/phase_stepと公開operator/channelの保存値を使い、Forthの選択表を検証wrapperへ再実装しない。

### 既存isolated CH3 4ケース

`tests/audio/fm-ch3-cases.json` / `.work/ch3-reference` の固定4caseを変更せず、各65536frameをtime0/72clock更新・4clock保持・offset0でForthへexact比較した。入力patch、KEY bit、high→lowの順、4つの異なる周波数は既存 [check-ch3-reference.py](../../scripts/check-ch3-reference.py) の検査を再利用する。Forthの出力から理論carrier周期も確認し、O1/O2/O3の3種類の周波数入替えを拒否する。既存15case（11一般+4CH3）の全frameは1015808で、別に2つのsynthetic native列を扱う。

### 実ym2203のmode・共有latch・KEY切替

新しい人工列 `synthetic_ch3_modes_shared_latches_keys` は実ym2203.generateとForthを **81920frame** exact比較する。normal/40/C0、CH3全8ALG、FB7、特殊highのみのwriteと別slot low、通常highを別chへ書いてCH3 lowへ適用、O3だけの通常KEYOFF/ONを含む。通常ch0/ch1も鳴らし続け、global modeの変更でそれらが誤ってCH3特殊周波数へ変わらないことを混合波形でも比較する。KEYOFF後300000〜327680clockのquietと各mode区間の非ゼロを要求し、1整数変更・4clockずらしの2負例を拒否する。

`.work/fm-channel/` のch3-native-input.txt / ch3-native.fs / ch3-native-oracle.txt / ch3-native-forth.txt / ch3-native.s32leと、result.jsonのsynthetic_ch3_native/isolated_ch3_nativeに履歴/hashを保存する。旧feedback syntheticの81920frameも保持する。全比較のepoch0、event first、DAC後、許容差0、正規化無しという条件は変えない。

この子タスクは**CSM80での自動KEYを実装/検証しない**。2589のTimerA通知・CSM KEYと2590の切替回帰へ進み、実TimerAの時刻生成との接続は2475側の後続。SSG-EGも引続き未対応。今回の特殊周波数波形成功を、これらの完了や実機確認とは扱わない。


2588結果: 固定Sigma0.15.3で新CH3単体44項目、既存channel86/operator24/release116/attack73/D-S45/state2412/phase79/table67343項目が全て成功。2583549行scalarと15固定case・2 native syntheticを2回比較し、全て整数exact・hash不変。追加モードtrace破壊を含むscalar6負例と、既存PCM/patch変造、CH3の3swapを拒否した。scalar正規化SHA-256は `0809612f05df28cc8480778a59d87938885c905c2ea825b212d1be31f2ba1c58`、CH3 synthetic PCMは `cfb08be916427c9ef781804b9805100c71695694755ff9b2a06d4dc61a9c1a7c`、入力SHAは `d337e07360b560528ee5506d82d79a07659908655a04c94ef4134f587bd837c0`。mixed raw幅は-24454..24337で、この新列もDAC飽和端点の検査には使わない。


2598ではCHANNEL-CLOCKのprepareをdirty短絡/clean4097tick cadenceへ変更した。FM-CHANNEL-PREPAREはCLOCKの全ch事前検査後に使う内部helperで、単独の汎用clock入口ではない。CLOCKは拒否検査後にだけcount/dirty/履歴を更新する。getter/CAPTUREはcountを進めない。新配置2024byte・reset・624000整数exact・既存native回帰は [FM_RUNTIME.md](FM_RUNTIME.md)。旧2486/2588の2008byteと試験数は各時点の履歴。CSMは引続き明示拒否する。


2599ではCSM80のCLOCK/SAMPLE拒否を解除し、TimerA通知とprepare時normal|CSM合成を接続した。旧節のCSM未対応/拒否は各タスク当時の履歴。現行の制約・解除時刻・原本波形比較は [FM_CSM.md](FM_CSM.md) に従う。SSG-EGは引続き変更前に拒否する。


2590: normal/CH3/CSMの指定因子4096組と共有ラッチ・cadence境界を追加比較し、runtime修正なしで原本と一致した。[FM_CH3_MODES.md](FM_CH3_MODES.md) に対象因子・独立位相式・結果と未検証範囲を記録する。
