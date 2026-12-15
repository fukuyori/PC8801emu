# FM位相・周波数更新（2479）

`src/audio/fm-phase.fs` はYM2203（非LFO）の位相stepを整数で計算し、caller-ownedな32bit位相を更新する。音量・EG・KEY遷移・algorithm・波形出力・スケジューラ接続は今回の対象外。実行時にC++/Pythonを使用しない。

## APIと状態配置

`fm-state.fs` を必要時にincludeし、`PC88-FM-PHASE` vocabularyに次を定義する。contextは従来の `/FM` を確保して `FM-RESET` する。

| API | スタック・意味 |
| --- | --- |
| `FM-FREQ-KEYCODE` | `( packed -- keycode )` 14bit BLOCK:FNUMから5bitキーコード |
| `FM-DETUNE` | `( dt keycode -- signed-adjustment )` DT=0..7、keycode=0..31 |
| `FM-FREQ-STEP` | `( packed dt multiple -- step )` multipleはレジスタ値0..15。0=0.5倍 |
| `FM-PHASE-STEP@` | `( channel slot fm -- step )` 有効レジスタからstepを計算。CH3特殊周波数を反映 |
| `FM-PHASE@` / `FM-PHASE!` | `( channel slot fm -- raw32 )` / `( raw32 channel slot fm -- )` 位相の参照・設定 |
| `FM-PHASE-RESET` | `( channel slot fm -- )` 明示的に位相0へ。後続KEY/EG処理から使用する入口 |
| `FM-PHASE-INDEX@` | `( channel slot fm -- index )` `(raw32 >> 10) & 1023`、波形表用 |
| `FM-PHASE-CLOCK` | `( channel slot fm -- )` 1operatorを1tick更新 |
| `FM-PHASE-CLOCK-ALL` | `( fm -- )` 3ch×4slotを1tick更新 |

`FM-OP-PHASE` は既存operator構造のcell1。cell0の通常キーBooleanを保持し、2480でcell2..5をEG状態へ割当て、残り10CELLは予約（[FM_ENVELOPE.md](FM_ENVELOPE.md)）。`/FM-OPERATOR`=16CELL、`/FM` は2480で2008byteとなり、2598でprepare管理2CELLを追加して2024byte（8byte CELL）へ移行した（[FM_RUNTIME.md](FM_RUNTIME.md)）。callerは更新後の配置定数とサイズで再確保する。`FM-RESET` は位相も0にする。`FM-WRITE` の変更はなく、周波数・DT/multiple・mode・KEY書込みで位相をresetしない。KEYによる位相resetは2480の通常KEY/attack遷移が `FM-PHASE-RESET` を明示的に呼んで実装した。

通常tickは現在の音源設定（YM2203、prescale6、入力3993600Hz）で72 chip clocksに相当する。`FM-PHASE-CLOCK` 自体は時刻・BUSY・timer・KEY状態を見ず、呼出し1回につき無条件に加算する。EGによる動作条件や時刻接続が完成したという意味ではない。

packed=0..16383、dt=0..7、multiple=0..15、raw32=0..4294967295を検証し、範囲外は `FM-PHASE-ARGUMENT-ERROR` (-8902)。channel/slotは既存の検証で-8900。書込みAPIは不正値を状態変更前に拒否する。caller-owned領域の確保・有効ポインタは呼出側の責任。

## 固定根拠と整数演算

ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の次をForthへ翻訳したBSD-3-Clause派生物。Copyright (c) 2021, Aaron Giles、条件・免責全文を先頭に保持。独自APIと配置はMIT。

- [detune_adjustment](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L171-L194)：32×4=128個の定数をそのまま掲載し、DT bit2で符号を反転する。DT=0/4の調整は0。原本の2次元表の各行をkeycode順に一次元化して `keycode*4+(dt&3)` で引く。
- [cache_operator_data / compute_phase_step](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L279-L384)：キーコードとstepの根拠。
- [clock_phase](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L744-L759)、[phase getter](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h#L208)：内部加算はuint32、下位10bitが小数。波形表へはその上位から低10bitを使う。

```text
keycode = (((packed >> 10) & 15) << 1)
        | ((0xfe80 >> ((packed >> 7) & 15)) & 1)
base = (((FNUM * 2) << BLOCK) >> 2)
wrapped = (base + detune_adjustment(DT,keycode)) & 0x1ffff
step = (wrapped * (multiple == 0 ? 1 : multiple * 2)) >> 1
next_phase = (phase + step) & 0xffffffff
wave_index = (phase >> 10) & 1023
```

負DTでbaseを下回った場合も17bit maskを維持する。例えばpacked=8192、DT=6、multiple=1は-5を17bitへ折り返し、step=131067となる。原本にはこの17bit処理がYM2612/3438固有かという疑問コメントが残るが、このタスクは固定ymfmのYM2203結果を基準に同じ処理を採用する。実機仕様の確定とは区別する。

fixtureのblock4/FNUM617,809,1021,379はDT0/multiple1で4936/6472/8168/3032。既存DT比較列のblock4/FNUM617はkeycode16、DT2=+5、DT6=-5で4941/4931。CH3特殊modeの各slot入力は既存レジスタAPIから取得する。OPNAのLFO/PMや追加チャネルは実装しない。

## 検証

PowerShell:

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-phase.fs
python scripts/check-fm-phase.py --sigma ./.work/sigma-fixed/bin/sigma.exe
python scripts/check-fm-phase.py --help
```

検証専用 `tests/audio/reference/phase.cpp` は原本の `opn_registers` を作り、レジスタwriteと `cache_operator_data` を呼んで実際の `cache.phase_step` を取得する。template定義を同じ翻訳単位で利用するため、未改変の `ymfm_opn.cpp` をincludeする。実行版には組み込まない。

| 原本比較の対象 | 件数 |
| --- | ---: |
| DT128定数×正負（全32keycode×8DT） | 256 |
| 全14bit packedのキーコード式 | 16384 |
| 全2048FNUM×8BLOCK×8DT、multiple1 | 131072 |
| 境界・fixtureの17FNUM×8BLOCK×8DT×16multiple | 17408 |
| CH3特殊modeの4slotの実cache step | 4 |
| 5種の開始位相×4096tickのuint32更新 | 20480 |
| 合計 | 185604 |

17FNUMは0,1,2,127,128,255,256,511,512,617,809,1021,1023,1024,1535,2046,2047。全組合せのmultiple sweepではなく、全FNUM/BLOCK/DTはmultiple1、全multipleは境界集合で照合する。キーコード列は原本の式を検証wrapperで計算し、step列は原本の実関数を呼ぶ。uint32更新列は原本から得たstepを検証wrapperのuint32加算へ適用し、Forthの4096回clockと比較する。実fm_operatorのEG/KEYを含むclock呼出しを試したものではない。

checkerは原本10ファイルのhashを確認し、全128定数を原本から抽出してoracleの正負256値とも照合する。DT値・keycode値・step値の内部1要素をそれぞれ変えた3負例を拒否する。全比較の許容整数差0。生成物・cache/tmpは `.work/fm-phase/` のみ。result.jsonは固定参照SHA、compiler/版/command、Sigmaパス/版/実行版hash、入力hashと正規化比較列hashを記録する。

固定ソース `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` から構築したSigma **0.15.3**（SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、Zig **0.17.1**、Windowsで、位相単体 **79 checks, 0 failures**、原本 **185604行exact**、3負例拒否を2回確認。正規化結果SHA-256は `078d90b18c1a8f5652c787e9d25752796a79efa6261459c718af4ff0b075cd2c` で両回一致。既存FM状態 **2380** 項目・変換表 **67343** 項目も回帰成功。原本波形音声・EG・algorithmを接続したForth音声、実機、他OSは未検証。
