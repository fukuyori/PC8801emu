# FMエンベロープ：KEY ON・attack（2480）

`src/audio/fm-envelope.fs` はYM2203の通常KEY源、attack rate、attack進行と後続ステージへの受渡しを実装する。decay/sustain/releaseの減衰進行、CSM、SSG-EGの反転・hold・再周期は後続。音声出力やネイティブ実行時ライブラリは追加しない。

## 状態・API

`fm-phase.fs` を必要時にincludeし、`PC88-FM-ENVELOPE` vocabularyへ定義する。共通配置とEGステージ定数は `fm-state.fs` に置き、循環includeを作らない。

- `/FM` は8byte CELLで **2008byte**。2個の上位ラッチ直後に専用1CELL `FM-EG-COUNTER` (=272byte) を追加したため、channel/operator先頭が旧配置から8byte移動する。callerは新 `/FM` と定数で再確保する。旧raw contextの保存互換は対象外。
- operatorは従来の16CELLを維持。cell0=通常キー要求、1=位相、2=`FM-OP-EG-ATTEN`、3=`FM-OP-EG-STAGE`、4=`FM-OP-EG-KEY`（適用済キー0/1）、5=`FM-OP-EG-INVERT`（将来のSSG-EG用、今回は0）、残り10CELL予約。
- `FM-RESET` は冷間初期化としてEG attenuation **1023**、stage **release=4**、それ以外を0にする。新しいymfm機器のconstruct+resetを基準とする。既存機器へymfm `engine.reset()` だけを呼ぶ操作はcounterを保持するため、それと同一のsoft resetを提供するAPIではない。
- stage定数は原本enumどおり `FM-EG-ATTACK`=1、DECAY=2、SUSTAIN=3、RELEASE=4。

| API | スタック・契約 |
| --- | --- |
| `FM-EG-ATTEN@` / `FM-EG-STAGE@` / `FM-EG-KEY@` | `( ch slot fm -- value )` 現在の減衰値/段階/適用済通常キー |
| `FM-EG-COUNTER@` | `( fm -- counter )` 共通uint32 x.2カウンタ |
| `FM-EG-EFFECTIVE-RATE` | `( raw ksr -- rate )` raw=0..63、ksr=0..31、raw0は0、その他はmin(raw+ksr,63) |
| `FM-EG-ATTACK-RATE@` | `( ch slot fm -- rate )` 有効周波数のkeycodeとKSRからattack rateを算出 |
| `FM-EG-INCREMENT@` | `( rate index -- nibble )` rate=0..63、index=0..7、固定表の増分 |
| `FM-EG-NEXT-COUNTER` | `( counter -- next )` x.2・divide3のuint32更新 |
| `FM-EG-PREPARE-OP` / `FM-EG-PREPARE` | `( ch slot fm -- )` / `( fm -- )` 通常KEY要求のedge適用。立上がりでattack・位相reset、立下がりでreleaseへ |
| `FM-EG-OP-CLOCK` | `( counter ch slot fm -- )` 渡されたx.2 counterで1opのattack更新 |
| `FM-EG-CLOCK` | `( fm -- )` 共通counterを1tick進め、全12opのattack更新。位相は更新しない |

呼出順は、レジスタ書込み → 次のFM tick前の `FM-EG-PREPARE` → `FM-EG-CLOCK` → `FM-PHASE-CLOCK-ALL`。現在の音源設定の1 FM tickは72chip clocks。今回のコードはスケジューラへ未接続。PREPARE前に複数の通常KEY書込みが来た場合は最後のレベルだけを適用し、途中のOFF/ONを架空のedgeへ変換しない。held KEYは再triggerしない。

channel/slotは既存の範囲検証（-8900）、EG引数の範囲外は `FM-EG-ARGUMENT-ERROR` (-8903)。SSG-EG enableが立っているoperatorは今回は `FM-EG-UNSUPPORTED-ERROR` (-8904) を返す。全体PREPARE/CLOCKでは全12opを先に検査し、counterや先行opの部分更新を防ぐ。SSG-EGをYM2203の機能から省く方針ではなく、未実装を成功と扱わないための一時的制約。

## 固定原本と動作

ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` をForthへ翻訳したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件・免責全文をソース先頭に保持。独自配置/API/検証wrapperはMIT。

- [fm_operator::reset / prepare / clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L393-L464)：attenuation=EG_MAX=1023、stage=release。PREPAREで通常KEYの適用、counter低2bitが0のtickだけenvelope処理。
- [start_attack / start_release / clock_keystate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L529-L614)：新attackで位相0、現在の減衰値を保持、effective rate>=62なら即座に減衰0。既にattack中のstart_attackは何もしない。KEYOFFはrelease状態へ渡すだけで、今回release減衰を進めない。
- [cache_operator_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L299-L343)、[effective_rate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h#L144-L150)：KSR調整は `keycode >> (KSR ^ 3)`、raw attack rateはAR*2。AR0にはkeyscaleを加えない。keycodeはCH3各slotの有効周波数を使う。
- [attenuation_increment](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L138-L168)：64個の32bit定数をexact移植、8個の4bit増分を取り出す。
- [clock_envelope](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L679-L742)：rate_shift=rate>>2。整数EG counterを左shiftし、低11bit=0の機会だけ指定nibbleで減衰を更新。attackの減少量は `ceil((attenuation+1)*increment/16)` として整数で再現する。
- [engine clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1303-L1320)：x.2 counterは0→1→2→4→5→6→8。3tickごとに整数部が1増える。uint32で折り返す。

attackが0へ到達したtickではまだattack状態で、**次のEG境界**にdecayへ移る。SL=0なら同じ境界でsustainへ進む。今回D/S/Rの更新本体はなく、これらの状態では減衰値を保持して後続実装へ渡す。rate62/63へattack途中で書き換えても、原本のglitch扱いどおり即座に0へせずattack増分も止める。再triggerはOFFをPREPAREで適用した後のONで位相を0にし、現在の減衰値からattackを再開する。

## 検証

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-attack.fs
python scripts/check-fm-envelope.py --sigma ./.work/sigma-fixed/bin/sigma.exe
python scripts/check-fm-envelope.py --help
```

検証専用 `tests/audio/reference/envelope.cpp` は未改変ymfmをincludeし、実際の `fm_engine_base<opn_registers>` のwrite/clockと公開debug gettersで減衰・stage・phase・返却counterを記録する。effective_rateだけはprotectedな原本関数を検証用派生classのusingで公開する。原本の処理を検証wrapperに再実装しない。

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

D1R/D2Rは0、SLは原則15とし、未実装のD/S/R進行が比較へ混入しない。KEYOFF直後は減衰clockを挟まず状態を記録し再ONするので、release進行の一致も主張しない。SSG-EGは無効。全比較は整数差0、順序/種類/入力も検査する。increment/rate/時系列内部値をそれぞれ1変えた3負例を拒否。生成物は `.work/fm-envelope/` のみで、固定参照SHA、実compiler/版/command、Sigma実行版/版/hash、入力・出力・正規化比較列hashを記録する。

実行版は固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` からビルドしたSigma **0.15.3**（SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、compilerはZig **0.17.1**、Windows。単体は **73 checks, 0 failures**。原本 **533488行exact**、3負例拒否を2回確認し正規化列hashも一致。正規化列SHA-256は `b44dd61ea845ef278239b8c16b00f1b9424aa1fbc6b5ad7d8b767c642d9e527c`。新resetに合わせたstate2412項目、phase79項目、table67343項目も回帰成功。phase原本185604行・table原本149004行も整数exact/各3負例拒否を再確認した。完全なFM合成音声・全EG・実機・他OSは未検証。

後続は2481/2482のD/S/R、さらにSSG-EGの8mode参照列（20分）、inverted/hold/交互反転と4倍減衰（25分）、再attack/phase reset/KEYOFF反転補正（25分）、複数周期とKEY境界の原本比較（20分）の検証可能な単位へ分ける。メインが登録した親2552・子2553〜2556の後続タスクで制約を解除し、最終回帰の依存へ組み込む。
