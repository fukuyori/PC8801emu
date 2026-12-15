# FM対数波形・振幅・DAC変換（2478）

`src/audio/fm-tables.fs` は固定ymfmの整数テーブルと変換をForthへ移植する。波形を生成するoperator、EG、algorithmの接続は後続。実行時にPython/C++/浮動小数点は使用しない。

## API

`PC88-FM-TABLES` vocabularyに定義。引数・結果は整数。

| word | スタック・契約 |
| --- | --- |
| `FM-SIN-ATTEN` | `( phase -- attenuation )` 全周期1024段階の絶対sinを4.8対数減衰へ変換。結果0..2137 |
| `FM-WAVE@` | `( phase -- attenuation-sign )` 上記にphase bit9の符号をbit15として付加 |
| `FM-ATTEN>VOLUME` | `( attenuation -- volume )` 5.8減衰値0..8191を13ビット線形振幅へ（結果0..8168）。負数/8192以上は-8901 |
| `FM-DAC-ENCODE` | `( value -- encoded )` signed入力を3.10形式の13bit符号付きmantissa/指数形式へ。出力0..8191 |
| `FM-DAC-DECODE` | `( encoded -- signed16 )` code=0..8191をsigned16へ。範囲外は-8901 |
| `FM-DAC-ROUNDTRIP` | `( value -- signed16 )` 原本の直接roundtrip処理。signed16内ではencode→decodeと一致 |

phaseは低10bitのみが意味を持ち、範囲外を拒否せず1024周期で折り返す。負数も低10bitに従う。bit8でquarter反転、bit9で半周期符号反転。FM-SIN-TABLE/POWER-TABLEは各256 CELLの読出し専用の約束で保持する。呼出側は表を書き換えない。内部補助 `FM-DAC-SHIFT` はsigned16、`FM-FLOOR-SHIFT` は今回の0..7のshiftで用いる。

DACのsigned16範囲内の低bit切捨ては負数も負方向（例: -513→-514、513→512）。入力範囲外では原本どおり飽和する。**32768に対する直接roundtripは32767だがencode→decodeは32704**となるため、範囲外で両者を置換しない。int32の両端も試験する。ForthはCELL整数を扱うが、原本との主張範囲はint32入力。

## 原本と再現方法

固定参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。

- [ymfm_fm.ipp: abs_sin_attenuation / attenuation_to_volume](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L39-L135)：quarter log sine256、power256。元の16進リテラルを整数へ変換して掲載した。powerのX(a)は原本どおり `((a | 0x400) << 2)` をあらかじめ計算した値。sin/log/expの近似計算で置き換えない。
- [ymfm.h: encode_fp / decode_fp / roundtrip_fp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm.h#L176-L250)：指数選択、mantissa、符号、overflow分岐の根拠。Forthは非負scanの反復除算で指数を求め、負数のshiftは低bit消去後の厳密除算で再現する。
- [fm_operator::compute_volume](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L472-L494)、[envelope_attenuation](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L763-L785)：実入力はsin減衰+(effective EG<<2)。OPNのEG_MAX=0x3ff（[ymfm_fm.h](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h#L169-L179)）にclampするため最大2137+1023*4=6229でAPI域8191以下。後続のoperator接続でもこのclampを保つこと。現時点では実operatorのForth接続は未検証。

`check-fm-tables.py` の `extract_tables()` は固定原本の `s_sin_table[256]` / `s_power_table[256]` ブロックから全16進値を正規表現で抽出し、要素数を256ずつ確認する。powerのみ上記Xを適用する。この512値と検証用原本実行の結果、さらにForth上の表512値を全て比較する。Forth表の再作成時もこの順序・整数変換をそのまま使えば再現できる。表本文は `CREATE` に続く十進値と `,` であり、外部の生成物を実行時に読む必要はない。

移植部分はBSD-3-Clause、Copyright (c) 2021, Aaron Giles。条件・免責全文をForth先頭とvendorのLICENSEに保持。独自API/検証wrapperはMIT。原本は未変更。

## 確認手順と結果

PowerShell:

```powershell
& <Sigma実行ファイル> tests/audio/fm-tables.fs
python scripts/check-fm-tables.py --sigma <Sigma実行ファイル>
python scripts/check-fm-tables.py --help
```

検証専用C++ `tests/audio/reference/tables.cpp` は固定原本の関数を直接呼ぶ。checkerはZig C++14でビルドし、`.work/fm-tables/` だけに実行ファイル・cache/tmp・原本/Forth出力・結果JSONを保存する。表が一致していてもlookup/丸めが誤っている場合を検出するため、次の全範囲を原本実行と照合する。

| 対象 | 全数 |
| --- | ---: |
| 元のsin/power表 | 512 |
| 全周期phase（符号を含む） | 1024 |
| 5.8 attenuation | 8192 |
| signed16 encode | 65536 |
| signed16直接roundtrip | 65536 |
| 13bit code decode | 8192 |
| int32端点・overflowのencode/roundtrip | 12 |
| 合計 | 149004 |

整数誤差の許容は0。missing/duplicate/reorderを含め各行の種類・入力・結果を比較する。別途、sin表中間値、power表中間値、負半周期の値を1変えた3負例をすべて拒否する。結果JSONには参照SHA、原本manifest/入力ソースのhash、実compiler/版/command、Sigma実行パス/版、原本/Forth出力hashと正規化比較列hashを記録する。両実行のテキスト空白は異なるため、raw hash自体の一致は要求せず整数列をexact比較する。

現在の実測はWindows、Zig **0.17.1**、既存Sigma実行ファイルの `--version` **0.15.2** による。単体試験 **67343 checks, 0 failures**、原本比較 **149004行exact**、3負例拒否。正規化結果SHA-256は `791106a4a547bed87867ad23f029feb7ac8cb7b73da14e3b6a9e6aa96bddb65e`。その後、固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` から新ビルドした `.work/sigma-fixed/bin/sigma.exe`（`--version` **0.15.3**、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）で再実行した。構築はZig 0.17.1、`zig build -Doptimize=fast`、標準の全機能有効・native-code無効。単体 **67343 checks, 0 failures**、FM状態回帰 **2380 checks, 0 failures**、原本比較 **149004行exact**、3負例拒否を再確認した。正規化結果SHA-256は初回0.15.2と同じ上記値。`.work/fm-tables/result.json` はこの0.15.3再検証の実行パス・版・結果を保持する。実機DACやForth FMの合成音声、Linux/macOSはまだ未検証。
