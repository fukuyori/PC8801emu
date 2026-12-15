# FM参照波形・量子化・比較条件

## 主比較の条件

固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`の[18入力](FM_CASES.md)を生成・照合し、ネイティブ整数列を主比較の基準とする。

| 項目 | 条件 |
| --- | --- |
| 音源入力クロック | 3,993,600 Hz |
| 出力標本 | MAX fidelity、4入力クロック刻み、最初は時刻0 |
| FM内部更新 | 初期分周6の本ケース群では72入力クロックごと。間の18標本は保持 |
| データ | s32le、`fm, ssg_a, ssg_b, ssg_c`の4値を別々に保存 |
| 量子化地点 | ymfmのDAC用10.3形式roundtripを通した後の整数値 |
| 波形差の許容値 | 整数差0、相違標本数0 |
| 時刻合わせ | オフセット0。遅延探索・位相回転・自動トリム・末尾0埋めをしない |
| 比較前の変換 | 音量正規化、float化、16bit縮小、48 kHz変換、チャンネル混合をしない |

これは**固定ソフトウェア参照との一致条件**であり、実機との音声誤差の許容値ではない。ホストPCMのリサンプリング・ミキシング・デバイス出力は別の段階で検証する。その後、[単一operator](FM_OPERATOR.md)と[FMチャネル](FM_CHANNEL.md)で限定caseのForth出力をこの形式へ採取し、固定参照とのexact比較を実施した。対象case・native時刻・未検証の範囲は各文書に記録する。

`scripts/check-fm-reference.py`の`compare_pcm`はこのexact比較を実装する。1整数の最下位ビットだけの差、1標本の遅れ、チャンネル交換、短い出力も失敗となり、最初の相違標本・時刻・チャンネルを報告する。

## 実行方法と来歴

```powershell
python scripts/check-fm-reference.py --help
python scripts/render-ymfm.py --suite tests/audio/fm-cases.json --output-dir .work/fm-repeat
python scripts/check-fm-reference.py --reference-dir .work/audio-main-check --repeat-dir .work/fm-repeat
python -m unittest discover -s tests -p test_fm_reference.py -v
```

`--reference-dir`の既定値は`.work/audio-reference`。`--repeat-dir`を指定した場合は、別生成結果のメタデータも検査して、4出力の全バイト一致を必須にする。指定しない場合は再生成一致を確認済みとはしない。`--suite`で固定FM入力、`--output-dir`で`.work/`配下の報告先を指定する。

原本照合、ヘッダー、入出力、生成器、実行ファイルと入力JSONのハッシュ検査は[SSG検査器](EXPECTATIONS.md)の共通処理を使う。報告`fm-expectations.json`には主データと再生成データのマニフェストSHA-256、入力と検査器のSHA-256、各ケースのPCM SHA-256、比較条件、実施した補助判定、未確認事項を保存する。

## 量子化と標本保持

根拠は固定原本の[`ym2203::clock_fm`と`update_prescale`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp)、[`roundtrip_fp`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm.h)。FM合計はDAC変換を経てから保持される。

値の範囲、飽和端点、振幅の大きさに応じて失われる下位ビットを検査する。固定幅の整数へ保存することと、全整数値がそのままDACから出ることは同じではない。負側の丸めも符号付きの規則で扱うため、正負の最大値を対称と仮定しない。

実際の全18ケースで、FMの値がこの整数集合に属し、18標本の保持期間内に変化しないことを確認した。レジスタ書込みのたびにFM位相・保持の起点をリセットしてはならない。

## 各比較目的の判定

各ケースの`comparison_goals`は説明文として報告へ残し、それ自体を自動検査済みと数えない。18ケースすべてで、入力定義の初期無音・非0区間、SSG出力への漏れ、末尾8192クロックの無音、状態/IRQ/BUSY/タイマーのログを照合する。以下の補助判定を追加する。

| 対象 | 実施した判定と限界 |
| --- | --- |
| 単独O1–O4 | 4件の全FM列が完全一致。同じ設定の4つのアドレス/KEY ON経路を独立に動かした結果を比較 |
| Algorithm 0–7 | 本人工パッチの8列がすべて非0で、FM全列のハッシュが8種類に分かれることを確認。番号順の音量や任意パッチの識別可能性は保証しない |
| envelope | 初期よりattack区間の平均二乗が大きく、その後sustainへ減衰。D2R0の2つの長い区間でピーク範囲が安定し、KEY OFF後に非0のreleaseがあり、末尾で0になることを確認。内部EG状態は計測していない |
| Feedback 0/3/7 | Feedback0の初期列が単独O1対照とexact一致。3への変更後は同時刻の対照と異なる。選択したパッチの差分エネルギー/信号エネルギーが0/3/7の窓で増えることを確認 |
| FNUM/Block/倍率 | 入力から位相増分4936→9872→9872→19744→4936を導出し、各区間の正方向ゼロ交差から周期を照合。倍率0は0.5倍であり無音ではない |
| DT | 本ケースのkeycode16・DT符号化2/6は位相増分の+5/-5。4936/4941/4931に対する周期を照合。DT0の前半は対照とexact一致し、DT2の後半は異なる。全keycodeのDT表を検証したとはしない |
| チャンネル3複数周波数 | mode有効時の非0出力、通常mode復帰後の基本周期、各切り替えを含むexact参照列を確認。特殊周波数と各Oの個別対応の証明は未完了 |
| CSM | ソフトウェアKEY ONがない入力で、Timer A動作中の非0出力、指定IRQ列、停止後のreleaseと末尾無音を確認 |

envelopeの区間・feedbackの指標は、この固定人工パッチに対する有限区間の挙動検査である。全envelope率や全feedbackパッチに共通する音質規則にはしない。参照列の再生成一致とは別に、意味のある対照・位相計算・無音条件を使い、同じ列を自分自身と比較しただけで機能を検証済みとしない。

## 周期測定の境界誤差

単独キャリアは、[`phase()`の10ビット小数部と1024要素の波形](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h)、[`compute_phase_step`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp)から、理想周期を`72 × 2^20 / phase_step`入力クロックと計算する。

ゼロの標本は符号遷移の二重計数に使わず、負→正の交差を3回以上観測する。N区間の両端が72クロックの更新へ量子化されるため、平均周期の端点誤差上限を`72/N`とする。これはネイティブ更新による測定境界であり、**波形のずれや整数値差を許す閾値ではない**。全列比較の許容値は0のまま。

## 個別対応を検証できないチャンネル3ケース

現在の複数周波数ケースはAlgorithm7、TL全0で4つの独立出力を加算する。O1/O2/O3間の特殊周波数を入れ替えても和が同じになる場合があり、この18件だけでは各Oと特殊レジスタの対応を数値波形で証明できない。

この限界は入力を黙って変更して隠さず、別の子タスクで各Oを単独KEY ONする4ケースを追加して検証する。現在の報告は`channel3_individual_special_mapping_checked: false`とする。元の18ケースの入力は変更していない。

追加4ケースの単独生成・独立周期・入替え負例・exact再生成の結果は[CH3_EXPECTATIONS.md](CH3_EXPECTATIONS.md)へ記録した。追加suiteの証拠付き報告では個別対応を確認済みとし、元の18ケースだけの報告のfalseは、その確認範囲を表すものとして保持する。

## 実施結果

2026-12-15、Windows/Python 3.14.3/Zig 0.17.1で18ケースを新しい`.work/fm-reference-repeat-2541`へ再生成し、`.work/audio-main-check`との全4出力バイト一致と補助判定を確認した。回帰試験17件が成功し、最下位ビット差・遅延・チャンネル順・切断・量子化違反・保持違反・誤周期・無信号指標を拒否した。

本書の原本参照検査の履歴reportはForth比較を実施するものではなく、既存のfalse値を維持する。追加の限定Forth照合は [FM_OPERATOR.md](FM_OPERATOR.md)・[FM_CHANNEL.md](FM_CHANNEL.md) に分けて記録し、CH3の追加4caseも同じnative条件で一致を確認した。実機音声、ホストの48 kHz変換、全FM機能の網羅、CSM対応は未確認。
