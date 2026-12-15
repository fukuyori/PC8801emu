# チャンネル3特殊周波数の単独照合

## 追加する証拠

従来の[FM18ケース](FM_EXPECTATIONS.md)にあるチャンネル3のAlgorithm7/TL全0の加算だけでは、O1/O2/O3間の周波数入替えを識別できない。そこで、既存18件は変更せず、[`fm-ch3-cases.json`](../../tests/audio/fm-ch3-cases.json)に**追加の4ケース**を定義した。既存18ケースと追加4ケースを、同じsuiteや同じ確認範囲として扱わない。

固定参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。根拠は[`cache_operator_data`の特殊周波数分岐](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp)と、同原本の`operator_map`・`operator_offset`・KEY ON処理。クロック・標本・量子化・exact比較条件は[FM_EXPECTATIONS.md](FM_EXPECTATIONS.md)と同じ。

| ケース | 単独でKEY ONする論理O | 30h群へのオフセット | 周波数下位/上位 | FNUM | Block | 倍率 | 位相増分 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `fm_ch3_single_operator_1` | O1 | 0 | A9h / ADh | 617 | 4 | 1 | 4936 |
| `fm_ch3_single_operator_2` | O2 | 8 | AAh / AEh | 809 | 4 | 1 | 6472 |
| `fm_ch3_single_operator_3` | O3 | 4 | A8h / ACh | 1021 | 4 | 1 | 8168 |
| `fm_ch3_single_operator_4` | O4 | 12 | 通常のA2h / A6h | 379 | 4 | 1 | 3032 |

各ケースで4つの周波数入力をすべて設定し、対象OだけTL0かつKEY ON、ほかはTL127かつKEY OFFにする。チャンネル3、Algorithm7、27h=40hの複数周波数モード、DT0、AR31、D1R/D2R0、RR15、SSG-EG無効を固定する。

周波数は上位→下位の順に書く。1024クロックに対象ビットとチャンネル番号2でKEY ONし、131072にKEY OFF、262144まで採取する。O4では特殊3ペアではなく通常ペアを使うことも、この4件で確認する。

## 独立した周期判定

入力から位相増分を`((2 × FNUM) << 4) >> 2 = 8 × FNUM`と求め、理想周期を`72 × 2^20 / phase_step`入力クロックと計算する。生成した波形から期待周波数を逆算して、それを同じ波形の期待値にはしない。

測定区間は8192～122880入力クロック。正方向のゼロ交差を3回以上測定し、平均周期を独立式へ照合する。許容するのは[ネイティブ更新に由来する端点測定境界`72/N`](FM_EXPECTATIONS.md#周期測定の境界誤差)だけで、整数波形の差や任意の時刻ずれは許容しない。

さらに既存の`verify_case`と`verify_fm_case`を再利用し、来歴・ハッシュ・入力との対応、4出力形式、SSG無音、初期無音、非0区間、DAC整数化、72クロックの保持、KEY OFF後の末尾無音、状態/IRQ/BUSYログも検査する。

## 入替えを検出する負例

参照生成した実際の単独波形を、O1/O2、O1/O3、O2/O3で取り違えた入力として周期判定へ渡す。メタデータの名前だけを壊してハッシュ検査に失敗させる試験ではなく、**異なるOの波形そのものが期待周期と一致しない**ことを検査する。3つの組すべてが不合格になることを必須にする。

回帰試験には、位相増分から別に作った標本保持付きの人工パルス列も使う。正しい4割当ては受け入れ、O1/O2/O3の非恒等置換5通りとO1/O4の入替えを拒否する。これらの人工列はC++参照音源やForthが生成した音声として扱わない。

## 実行方法

```powershell
python scripts/render-ymfm.py --suite tests/audio/fm-ch3-cases.json --output-dir .work/ch3-reference
python scripts/render-ymfm.py --suite tests/audio/fm-ch3-cases.json --output-dir .work/ch3-reference-repeat
python scripts/check-ch3-reference.py --help
python scripts/check-ch3-reference.py --repeat-dir .work/ch3-reference-repeat
python -m unittest discover -s tests -p test_ch3_reference.py -v
```

検査器は`--reference-dir`、`--repeat-dir`、`--suite`、`--output-dir`を受け取る。二度の独立生成を必須にするため`--repeat-dir`は必須。2つのデータは全4出力の全バイトをexact比較し、遅延補正・振幅正規化を行わない。

入力のレジスタ群・全周波数・モード・TL・KEY ONビット・ラッチ順も検査する。予期しない初期レジスタや重複書込みを受け入れず、単独発音の前提が崩れた列を通常のmapping証拠として使わない。

## 結果と適用範囲

2026-12-15、Windows/Python 3.14.3/Zig 0.17.1で追加4件をそれぞれ2回生成し、exact一致、4つの独立周期、実波形の3入替え負例を確認した。回帰試験10件も成功した。既存のFM18件のexact再生成比較、SSG/タイマー8件と別BEEP算術モデル1件の検査も成功した。

報告は`.work/ch3-expectations/ch3-expectations.json`。固定参照、追加suiteの実パスとSHA-256、主/再生成マニフェスト、各PCMのSHA-256、各Oの周波数・位相増分・実測周期、検出した入替え負例を記録し、この**追加suiteの証拠に限って**`channel3_individual_special_mapping_checked: true`とする。既存18件だけの報告のfalseを、証拠なしにtrueへ変えない。

本書の報告は固定ソフトウェア参照における4割当ての検査であり、その履歴metadataの`forth_checked`と`hardware_checked`はfalseのまま保持する。その後、[単一operator](FM_OPERATOR.md)・[FMチャネルの2588検証](FM_CHANNEL.md)で、限定入力のForth採取と、この追加4case各65536frameのnative波形・独立周期の一致を確認した。normal/40/C0切替の追加列も同文書に記録する。全FNUM/Block/倍率の直積、CSMとの同時操作、実機との一致を確認したとは扱わない。
