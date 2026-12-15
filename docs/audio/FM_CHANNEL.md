# FMチャネル：algorithm 0〜3（2484）

`src/audio/fm-channel.fs` はYM2203のalgorithm 0〜3・feedback=0をForthへ接続する。出力getterはcaller-owned context全体を変更しない。algorithm 4〜7は2485、feedback履歴は2486、CSMは2487、SSG-EGは後続。`/FM`=2008byteと既存配置は変更しない。

## APIと未対応条件

`PC88-FM-CHANNEL` vocabulary。必要時に `fm-operator.fs` をincludeする。

| API | スタック・契約 |
| --- | --- |
| `FM-CHANNEL-SAMPLE` | `( ch fm -- raw )` rshift0・clipmax32767のDAC前値 |
| `FM-CHANNEL-OUTPUT` | `( rshift clipmax ch fm -- raw )` 原本と同じsigned shift・clip順による出力 |
| `FM-CHANNEL-CLOCK` | `( fm -- )` 全3chを事前検査してから既存FM-OPERATOR-CLOCKを1回呼ぶ |

rshift=0..31、clipmax=0..32767。範囲外は `FM-CHANNEL-ARGUMENT-ERROR` (-8906)。chは既存0..2の検証(-8900)。algorithm>=4、feedback!=0、reg27 bits6..7==2（原本のCSM判定）は `FM-CHANNEL-UNSUPPORTED-ERROR` (-8905)。SSG-EG enabled slotは既存-8904。

sample側は選択chのalgorithm/FB・global CSM・4slotのSSGを先に検査する。CLOCK側は**全3ch・全12slotをclock開始前に検査**するため、後方chの未対応設定で途中までcounter/EG/位相を進めることはない。既存の通常KEY PREPARE→EG→phaseの順は変えない。getterを何回呼んでもcounter・KEY・EG・phase・予約セルは全て不変。

## 固定原本とrouting

基準ymfmは `7c14828549bcfc0fde5347aa32518eb25386d68b`。`output_4op` の該当routingをForthへ翻訳したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。独自APIと検証wrapperはMIT。原本は未変更。

根拠は [fm_channel::output_4op](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L969-L1075)。論理slot O1/O2/O3/O4はレジスタのoffset0/8/4/12、物理operator indexは0/6/3/9（各ch加算）。評価順は論理O1→O2→O3→O4。

| algorithm | O2への入力 | O3への入力 | O4への入力 | carrier |
| --- | --- | --- | --- | --- |
| 0 | O1 | O2 | O3 | O4 |
| 1 | 0 | O1+O2 | O3 | O4 |
| 2 | 0 | O2 | O1+O3 | O4 |
| 3 | O1 | 0 | O2+O3 | O4 |

各入力は、**合計してから算術右shift1bit**して対象operatorの整数位相へ加える。負の奇数は負方向へ丸める（-3>>1=-2、-16335>>1=-8168）。`FM-CHANNEL-MOD-PHASE` はこの内部補助で、符号付きfloor shiftを使う。位相+modulationが負値や大きな値でも、既存operator lookupの低10bit maskへ渡すので原本のuint32 wrapと同じ最終indexになる。

OPNのopoutはsigned16で、2operatorの合計は最大±16336以内なので中間clipは行わない。algorithm 0〜3の最終carrierはO4のみ。原本はまずO4にrshiftを適用し、追加carrierを加えるごとにclipするため、**0〜3ではclipmaxに対する無条件clipがない**。例えばrshift0/clipmax1でもO4=8168は8168のまま、rshift1/clipmax0なら-8168→-4084のまま。現版clipmaxは範囲検証のみ。

現在のRAW→最後にshiftという内部構成は、O4単独の0〜3に限り同値。2485で4〜7を追加するときは、**carrierごとにsigned shift→追加のたびclip**へ内部経路を組み替える。未shift総和へ最後にshiftしてはならない。API署名は維持できる。

## feedback履歴の責務

原本output_4opはFB=0でもO1を `m_feedback_in` へ保存し、[channel::clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L875-L888) が次tickの先頭でolder/newerをshiftする。今回ForthはFBを0に限定し、getterの純粋性を維持して**履歴保存を行わない**。FB0での数値出力を照合したもので、原本の非公開feedback状態まで一致したとは扱わない。

2486では既存channelの予約cell3/4/5をolder/newer/inへ割り当てる計画。CLOCKで履歴をshiftし、1 native tickに1回の明示captureでO1をinへ保存する責務を分ける。純粋getterは保存しない。途中でFBを有効にした場合にも原本と合うよう、FB0の間からnative tickごとの履歴更新が必要。これらは未実装で、現版ではFB!=0を明示拒否する。

## 検証手順

PowerShell、repo root:

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-channel.fs
python scripts/check-fm-channel.py --sigma ./.work/sigma-fixed/bin/sigma.exe --reference-dir ./.work/audio-main-check
python scripts/check-fm-channel.py --help
```

実行版は固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` のSigma0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。Zig0.17.1、C++14/-O2で検証専用 `tests/audio/reference/channel.cpp` を構築する。未改変ymfm_opn.cppをincludeし、ssg/adpcmの原本をリンクする。runtimeへのnative組込みはない。

全build/cache/tmp/生成物は **`.work/fm-channel/`**。channel.exe、dump.fs、oracle.txt、forth.txt、result.json、および4ケースの入力Forth・時刻列・PCMを保存する。結果JSONに固定参照SHA、compiler/版/command、Sigmaの実行パス/版/hash、runtime/入力/原本manifest/output hashを記録。

### 原本channel関数と実tickの比較

検証wrapperは原本 `debug_channel(0)->output_4op()` を直接呼ぶ。Forthのrouting式を検証wrapperで再実装しない。静的状態は公開operator save_restoreでphase/EGだけを注入し、長さ10byteを検査する。

| 比較 | 行数 |
| --- | ---: |
| ALG4種×patch3種×base phase全1024×shift6種×clip3種 | 221184 |
| 大きな負mod・最大phase等の境界6vector×ALG4×shift6×clip3 | 432 |
| ALG4×4096tick×14値 | 229376 |
| 合計 | **450992** |

shiftは0,1,2,7,15,31、clipは0,1,32767。各base phase pに対して4slotの整数位相をp,3p+37,5p+253,7p+511とし、小数bitもslotごとに0,257,514,771を設定する。patchは全EG/TL0の最大幅、EG=(0,7,127,511)/TL=(32,24,16,0)、EG=(0,0,897,0)/TL=(0,1,0,16)。quietなmodulator、負の合計、位相foldを含める。境界には(767,0,767,0)や最大整数phase0x3fffffを含み、通常rangeを大きく下回る負のmodも原本へ照合する。

実tickの14値はchannel raw、返却EG counter、各4slotのattenuation/stage/phase整数部。通常KEYOFF/ON、途中algorithm変更、FNUM変更も含む。ForthはFM-CHANNEL-CLOCKを使用し、sample前後の**context全2008byte**が不変であることを静的各18出力と全tickで検査する。

### 既存algorithm 0〜3のDAC後PCM比較

既存 `fm_algorithm_0..3` を変更せず使用し、suite/header/hash chain・元render実行ファイル・入力/ログ/PCMを既存checkerで検証する。各ケースのalgorithm値とFB0、各slotのmultiple/TL/AR/D1R/D2R/SL/RR/SSG無効、FNUM/BLOCK、通常KEY全4slotという固定入力条件も機械検査。algorithm/patch TL/KEY bitを崩した12負例を拒否する。

Forthは各caseでFM-RESET、同時刻のwriteを入力順に適用した後、time0,72,144,...にCLOCK→SAMPLEを行う。rawを次tickまで4clock単位で保持し、既存のDAC roundtripを検証側で適用する。channel0だけの入力で他chは静音、SSGは参照で静音と確認したため、4出力形式 `[DAC後FM,0,0,0]` にして比較する。SSGのForth生成や複数FMchの加算・clipを検証したという意味ではない。

各case **65536frame**、全時刻・整数値の完全一致を要求。clock offset0・振幅正規化無し・許容誤差0。PCMの1整数変更と1frameずらしの計8負例を拒否する。native時刻・DAC前channel raw・DAC後FMを区別し、一般algorithm routingがこれら4ケース以外で実機と一致するとは主張しない。

実測は単体 **33 checks, 0 failures**、原本 **450992行exact**、scalar破壊3負例拒否、4case各65536frame exact、PCM8/patch12負例拒否を繰り返し確認。scalar/PCM/raw hashは再採取でも同値。既存operator24/release116/attack73/D-S45/state2412/phase79/table67343項目の回帰も成功。scalar正規化SHA-256は `61044e5ac010f4713f6d2417bb8b4de49a5097d62c68f7096bfac90829a60e69`。各PCM/hashと入力履歴はresult.jsonに保持する。実機・他OS・host audioは未検証。
