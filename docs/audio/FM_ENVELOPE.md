# FMエンベロープ：通常KEYとADSR（2480〜2482）

`src/audio/fm-envelope.fs` はYM2203の通常KEY源、keyscale、attack/decay/sustain/release進行を実装する。CSM合成は [FM_CSM.md](FM_CSM.md)（2599）、SSG-EGの反転・hold・再周期は [FM_SSGEG.md](FM_SSGEG.md)（2554〜2556）で追加した。下記の初期タスクの非対応記述・旧件数は履歴として残し、現行仕様は各追加節を参照する。ネイティブ実行時ライブラリは追加しない。

## 状態・API

`fm-phase.fs` を必要時にincludeし、`PC88-FM-ENVELOPE` vocabularyへ定義する。共通配置とEGステージ定数は `fm-state.fs` に置き、循環includeを作らない。

- `/FM` は2480時点で8byte CELLの **2008byte**。2598でprepare管理2CELLを追加し **2024byte** へ移行した（[FM_RUNTIME.md](FM_RUNTIME.md)）。2個の上位ラッチ直後に専用1CELL `FM-EG-COUNTER` (=272byte) を追加したため、channel/operator先頭が旧配置から8byte移動する。callerは新 `/FM` と定数で再確保する。旧raw contextの保存互換は対象外。
- operatorは16CELLを維持。cell0=通常キー要求、1=位相、2=`FM-OP-EG-ATTEN`、3=`FM-OP-EG-STAGE`、4=`FM-OP-EG-KEY`（適用済キー0/1）、5=`FM-OP-EG-INVERT`（SSG反転）、6=`FM-OP-CSM-LIVE`、残り9CELL予約。
- `FM-RESET` は冷間初期化としてEG attenuation **1023**、stage **release=4**、それ以外を0にする。新しいymfm機器のconstruct+resetを基準とする。既存機器へymfm `engine.reset()` だけを呼ぶ操作はcounterを保持するため、それと同一のsoft resetを提供するAPIではない。
- stage定数は原本enumどおり `FM-EG-ATTACK`=1、DECAY=2、SUSTAIN=3、RELEASE=4。

| API | スタック・契約 |
| --- | --- |
| `FM-EG-ATTEN@` / `FM-EG-STAGE@` / `FM-EG-KEY@` | `( ch slot fm -- value )` 現在の減衰値/段階/適用済通常キー |
| `FM-EG-COUNTER@` | `( fm -- counter )` 共通uint32 x.2カウンタ |
| `FM-EG-EFFECTIVE-RATE` | `( raw ksr -- rate )` raw=0..63、ksr=0..31、raw0は0、その他はmin(raw+ksr,63) |
| `FM-EG-ATTACK-RATE@` | `( ch slot fm -- rate )` 有効周波数のkeycodeとKSRからattack rateを算出 |
| `FM-EG-DECAY-RATE@` / `FM-EG-SUSTAIN-RATE@` | `( ch slot fm -- rate )` D1R/D2R*2へ同じkeyscaleを適用 |
| `FM-EG-RELEASE-RATE@` | `( ch slot fm -- rate )` RR*4+2へkeyscaleを加え最大63。RR0も非ゼロ |
| `FM-EG-SUSTAIN-LEVEL@` | `( ch slot fm -- attenuation )` SL0..14はSL*32、SL15は31*32=992 |
| `FM-EG-INCREMENT@` | `( rate index -- nibble )` rate=0..63、index=0..7、固定表の増分 |
| `FM-EG-NEXT-COUNTER` | `( counter -- next )` x.2・divide3のuint32更新 |
| `FM-EG-PREPARE-OP` / `FM-EG-PREPARE` | `( ch slot fm -- )` / `( fm -- )` 通常KEY要求のedge適用。立上がりでattack・位相reset、立下がりでreleaseへ |
| `FM-EG-OP-CLOCK` | `( counter ch slot fm -- )` 渡されたx.2 counterで1opのattack/decay/sustain/release更新 |
| `FM-EG-CLOCK` | `( fm -- )` 共通counterを1tick進め、全12opのattack/decay/sustain/release更新。位相は更新しない |

呼出順は、レジスタ書込み → 次のFM tick前の `FM-EG-PREPARE` → `FM-EG-CLOCK` → `FM-PHASE-CLOCK-ALL`。現在の音源設定の1 FM tickは72chip clocks。今回のコードはスケジューラへ未接続。PREPARE前に複数の通常KEY書込みが来た場合は最後のレベルだけを適用し、途中のOFF/ONを架空のedgeへ変換しない。held KEYは再triggerしない。

channel/slotは既存の範囲検証（-8900）、EG引数の範囲外は `FM-EG-ARGUMENT-ERROR` (-8903)。SSG-EG enableが立っているoperatorは今回は `FM-EG-UNSUPPORTED-ERROR` (-8904) を返す。全体PREPARE/CLOCKでは全12opを先に検査し、counterや先行opの部分更新を防ぐ。SSG-EGをYM2203の機能から省く方針ではなく、未実装を成功と扱わないための一時的制約。

## 固定原本と動作

ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` をForthへ翻訳したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件・免責全文をソース先頭に保持。独自配置/API/検証wrapperはMIT。

- [fm_operator::reset / prepare / clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L393-L464)：attenuation=EG_MAX=1023、stage=release。PREPAREで通常KEYの適用、counter低2bitが0のtickだけenvelope処理。
- [start_attack / start_release / clock_keystate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L529-L614)：新attackで位相0、現在の減衰値を保持、effective rate>=62なら即座に減衰0。既にattack中のstart_attackは何もしない。KEYOFFはrelease状態へ渡し、2482で追加したRRによる進行を次のEG境界以降の更新機会で行う。
- [cache_operator_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L299-L343)、[effective_rate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h#L144-L150)：KSR調整は `keycode >> (KSR ^ 3)`、raw attack rateはAR*2。AR0にはkeyscaleを加えない。keycodeはCH3各slotの有効周波数を使う。
- [attenuation_increment](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L138-L168)：64個の32bit定数をexact移植、8個の4bit増分を取り出す。
- [clock_envelope](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L679-L742)：rate_shift=rate>>2。整数EG counterを左shiftし、低11bit=0の機会だけ指定nibbleで減衰を更新。attackの減少量は `ceil((attenuation+1)*increment/16)` として整数で再現する。
- [engine clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1303-L1320)：x.2 counterは0→1→2→4→5→6→8。3tickごとに整数部が1増える。uint32で折り返す。

attackが0へ到達したtickではまだattack状態で、**次のEG境界**にdecayへ移る。SL=0なら同じ境界でsustainへ進む。2481ではdecay/sustainの各rateを使って増分を加え、1023へ飽和させる。raw D1R/D2R=0はkeyscaleによらず保持する。2482ではreleaseもRRのrateによる線形増分と1023飽和を行う。rate62/63へattack途中で書き換えても、原本のglitch扱いどおり即座に0へせずattack増分も止める。再triggerはOFFをPREPAREで適用した後のONで位相を0にし、現在の減衰値からattackを再開する。

## 検証

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-attack.fs
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-decay.fs
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-release.fs
python scripts/check-fm-envelope.py --sigma ./.work/sigma-fixed/bin/sigma.exe
python scripts/check-fm-envelope.py --help
```

検証専用 `tests/audio/reference/envelope.cpp` は未改変ymfmをincludeし、実際の `fm_engine_base<opn_registers>` のwrite/clockと公開debug gettersで減衰・stage・phase・返却counterを記録する。effective_rateだけはprotectedな原本関数を検証用派生classのusingで公開する。原本の処理を検証wrapperに再実装しない。

2480のattack基準は次の533488行。2481のcheckerでも先頭にそのまま維持し、原本出力の基準prefix hashを確認する。

| 比較対象 | 件数 |
| --- | ---: |
| 原本64定数の8nibble全値 | 512 |
| raw rate64×keyscale32 | 2048 |
| 全32keycodeの到達可能な周波数×KSR4×AR32の実cache rate | 4096 |
| AR32×KSR4、FNUM617/BLOCK4、各初期点+512tick | 65664観測点 |
| 最低の非ゼロrate（AR1/KSR0/packed0）、65536tick | 65536観測点 |
| rate変更glitch・KEYOFF/ON再triggerの原本trace | 504観測点 |
| SL0最大attackの境界trace | 4観測点 |
| 時系列の4値（attenuation/stage/phase/counter）と上記静的値の合計 | **533488行** |

このattack基準のD1R/D2Rは0、SLは原則15とし、attack以外の進行が比較へ混入しない。KEYOFF直後は減衰clockを挟まず状態を記録し再ONするので、このattack基準だけではrelease進行の一致を主張せず、2482の追加比較を後述する。SSG-EGは無効。全比較は整数差0、順序/種類/入力も検査する。2480のincrement/rate/時系列内部値を変えた3負例に、2481のD/S cache rate・時系列内部値の2負例を加えて拒否。生成物は `.work/fm-envelope/` のみで、固定参照SHA、実compiler/版/command、Sigma実行版/版/hash、入力・出力・正規化比較列hashを記録する。

実行版は固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` からビルドしたSigma **0.15.3**（SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、compilerはZig **0.17.1**、Windows。単体は **73 checks, 0 failures**。原本 **533488行exact**、3負例拒否を2回確認し正規化列hashも一致。正規化列SHA-256は `b44dd61ea845ef278239b8c16b00f1b9424aa1fbc6b5ad7d8b767c642d9e527c`。新resetに合わせたstate2412項目、phase79項目、table67343項目も回帰成功。phase原本185604行・table原本149004行も整数exact/各3負例拒否を再確認した。完全なFM合成音声・全EG・実機・他OSは未検証。

後続はCSM、さらにSSG-EGの8mode参照列（20分）、inverted/hold/交互反転と4倍減衰（25分）、再attack/phase reset/KEYOFF反転補正（25分）、複数周期とKEY境界の原本比較（20分）の検証可能な単位へ分ける。メインが登録した親2552・子2553〜2556の後続タスクで制約を解除し、最終回帰の依存へ組み込む。


## 2481の追加仕様と原本比較

配置・`/FM`=2008は変更しない。decayの閾値はSL0..14→0..448（32刻み）、SL15→992。sourceの `eg_sustain |= (eg_sustain + 1) & 0x10` と同じ展開である。EG境界で状態遷移を先に判定し、その後で新しいstageのrateによる更新を行う。減衰を増やしてSLを越えたtickではdecayのまま、次のEG境界でsustainとなる。途中でSLを下げて既存減衰値以下にした場合も次のEG境界で移り、減衰値をSLまで戻さない。sustain中にSLを上げてもdecayへ戻らない。D1R/D2Rの変更は次のEG境界で参照する。decay/sustainの最大rate62/63はattackのglitch制限を受けず増分を加える。

根拠は上記 `clock_envelope` と [cache_operator_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L330-L343)。SSG-EGが有効な場合の4倍増分・反転等は今回未実装として-8904を維持する。

| 追加対象 | 行数 |
| --- | ---: |
| 全32keycode×KSR4×rate32、D1R/D2Rの実cache | 8192 |
| SL0..15の実cache閾値 | 16 |
| D1R/D2Rそれぞれ全32raw rate×KSR0/3、初期点+512tick、4値 | 262656 |
| 最低非零D1R/D2R（packed0/KSR0）、各32768tick、4値 | 262144 |
| SL全16値、各初期点+512tick、4値 | 32832 |
| 途中D1R/D2R/SL変更とKEYOFF受渡し、458観測点×4値 | 1832 |
| 追加分 | **567672** |
| 既存attack基準を含む総数 | **1101160** |

時間列の4値は減衰値・stage・phase整数部・原本返却counter。すべて未改変の原本engineの実clock/debug gettersと比較する。D1R sweepではD2R=0/SL15、D2R sweepではD1R=0/SL0とし、各段階を独立して検査する。SL sweepはD1R31/D2R0、境界比較はKEYOFF後のclockを行わない。このD/S基準の範囲にはrelease進行を含めず、2482の追加比較を後述する。

固定Sigma0.15.3で `fm-decay.fs` **45 checks, 0 failures**。新しい総数 **1101160行exact**、5負例拒否を2回確認し、正規化hashも一致。正規化列SHA-256は `a5484c1f07cd0de121076941fa159b1eee77e45c0a69d5c5cc28596e91e7bb21`。既存attack基準prefixの正規化SHA-256は引き続き `b44dd61ea845ef278239b8c16b00f1b9424aa1fbc6b5ad7d8b767c642d9e527c` を要求する。全rate/keyscaleの静的比較と、KSR0/3に絞った時間列を区別しており、全パラメータ直積の全時刻を網羅したとは主張しない。既存attack73/state2412/phase79/table67343項目も固定Sigma0.15.3で回帰成功。


## 2482：releaseと全12operatorの通常KEY制御

レイアウト変更なし。release rateは `min(RR*4+2+keyscale,63)`。RR=0でも基礎rate=2であり、D1R/D2Rのraw0保持とは異なる。sourceの [cache_operator_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L338-L343) に従う。releaseは1023へ飽和した後もstage=releaseを保つ。KEYOFFそのものは減衰値・位相を変えず、今の減衰からRRで進む。

再KEYONはPREPAREでOFFが適用済みの場合にedgeとなる。通常ARでは現在の減衰値を保持してattackへ戻し位相0、最大effective AR>=62では同時に減衰0にする。held KEYの同値書込みでは位相をresetしない。OFF→ONをPREPARE前に連続して書いた場合は最終レベルのみを見てedgeを作らない。reg28のlow2bits=3は全opのキーに影響せず、YM2203でbit2はOPNA追加chとして解釈しない。raw KEY要求はwrite時に、applied KEYはPREPARE時に変わる。

追加の原本比較:

| 2482の追加対象 | 行数 |
| --- | ---: |
| RR16×keycode32×KSR4の実cache rate | 2048 |
| RR全16値×KSR0/3、初期点+512tick、4値 | 65664 |
| 最低RR0（packed0/KSR0）、65536tick、4値 | 262144 |
| 途中RR変更・release中の再KEYON、8616観測点×4値 | 34464 |
| 3ch全16keymask・held/coalesced/retrigger/invalid/bank bit・位相wrap、1729観測点×12op×7値 | 145236 |
| 2482追加分 | **509556** |
| 2480・2481を含む総数 | **1610716** |

全12opは、原本の `debug_operator` と [fm_operator::save_restore](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L408-L421) を公開APIで利用する。固定版のserialized operatorは [saved-stateの型別save](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm.h#L430-L447) により10byte：phase0..3、atten4..5、stage6、inverted7、applied key8、live key9。長さ・atten/stageのdebug getter・phase整数部のdebug getterも照合してから利用する。private/publicの書換えや原本改変は行わない。

7値はattenuation、stage、**raw32 phase**、counter、applied normal-key、live normal-key(bit0)、SSG inverted=0。論理slot順O1/O2/O3/O4は物理operator indexの0/6/3/9にchを足して取得する。各maskを書いた直後とPREPARE後を別に記録してKEY要求・適用の分離も検証する。全12opへ異なるmultiple/KSR/D1R/D2R/SL/RRとチャネル周波数を設定し、一律の無音/同値で対応間違いを隠さない。

32bit位相wrap検証では、公開save_restoreで取得した10byteのphase部分だけを `0xfffffff0 + logical_op_index` へ変更して原本へrestoreし、Forthも `FM-PHASE!` で同じ値を設定する。他の状態・原本コードは変更しない。その後の実engine.clockで、全opのraw32更新を照合する。これは検証用の状態注入であり、実行版に原本C++を組み込むものではない。

固定Sigma0.15.3でrelease単体 **116 checks, 0 failures**、原本 **1610716行exact**、破壊負例8件を2回確認。正規化列SHA-256は `213438a8012eda53e8ae38b9f457c5746300c974f2971372f2685e7b97413cab` で両回一致。旧attackの533488行と旧D/Sを含む1101160行のprefix hashをそれぞれ保持する。release cache rateと全opのraw phase/applied keyにも破壊負例を追加した。既存attack73/D-S45/state2412/phase79/table67343項目の回帰も固定0.15.3で成功。CSM/SSG-EGは依然として範囲外で、実機音声・Forth合成波形一致を主張しない。


2599でprepare時にnormalとCSM liveを合成し、edge適用後にCSM liveを消費する処理を追加した。旧2480〜2482のCSM範囲外という記述は当時の履歴。engineのdirty/cadenceと低level毎回prepareの違い、現行CSM範囲と原本比較結果は [FM_CSM.md](FM_CSM.md)。
