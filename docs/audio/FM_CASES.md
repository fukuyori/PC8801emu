# FMの人工参照入力

## このタスクで定義するもの

[`fm-cases.json`](../../tests/audio/fm-cases.json)は、[固定ymfm](REFERENCE.md)のYM2203へ与える18件の人工入力である。レジスタ配置と入力を検査し、参照音源の実行・数値波形生成・再生成一致と、[FM_EXPECTATIONS.md](FM_EXPECTATIONS.md)の補助判定を確認した。その後、[単一operator](FM_OPERATOR.md)・[FMチャネル](FM_CHANNEL.md)の限定caseでForth採取とexact比較を実施した。**全18caseの全goal、CSM、実機の確認が完了したという意味ではない**。`comparison_goals`は比較目的の説明であり、記載だけで全項目を自動検査済みとは扱わない。

共通形式、時刻、同時刻の処理順、状態読出し、BUSY中の人工設定は[SSG・タイマーの定義](CASES.md#jsonの最小形式と実行順)と同じ。入力クロック3,993,600 Hz、出力刻み4クロック、MAX fidelity、初期分周6、ケースごとに新規構築・リセットする。SSGの音量レジスタはリセット値0のままとし、FMとの混同を避ける。

今回の範囲は基本の発音経路と設定変更の比較入力に限定する。ネイティブ整数列の数値波形とexact比較条件は確定した。envelope段階は有限区間の信号挙動で確認し、内部EG状態の直接計測とは区別する。ホスト音声への変換とその比較条件は別途扱う。

## オペレータ・レジスタの対応

以下のO1–O4は`fm_channel`のアルゴリズム接続順を意味する。レジスタをアドレス順に並べてO1/O2/O3/O4と解釈しない。

| 論理オペレータ | 各レジスタ群へのオフセット | 28hのKEY ONビット | チャンネル3の複数周波数モード |
| --- | --- | --- | --- |
| O1 | 0 | bit4（10h） | A9h / ADh（下位 / 上位） |
| O2 | 8 | bit5（20h） | AAh / AEh |
| O3 | 4 | bit6（40h） | A8h / ACh |
| O4 | 12 | bit7（80h） | 通常のA2h / A6h |

根拠は`opn_registers_base<false>::operator_map`のチャンネル1に対する内部番号`0,6,3,9`と、`operator_offset`によるアドレス変換、`fm_channel::keyonoff`、`cache_operator_data`のチャンネル3用分岐である。

| レジスタ群 | 設定内容 |
| --- | --- |
| `30h + offset + channel` | デチューンと倍率。倍率0は0倍ではなく0.5倍 |
| `40h + offset + channel` | Total Level（0–127） |
| `50h + offset + channel` | Key Scale RateとAttack Rate |
| `60h + offset + channel` | Decay Rate。OPNA用AM機能は本ケースの対象外 |
| `70h + offset + channel` | Sustain Rate |
| `80h + offset + channel` | Sustain LevelとRelease Rate |
| `90h + offset + channel` | SSG-EG。今回の基本ケースでは0に固定 |
| `A4h + channel` → `A0h + channel` | Block/FNUM上位を書いてからFNUM下位を書き、ラッチを適用する |
| `B0h + channel` | FeedbackとAlgorithm |
| `28h` | 上位4ビットがオペレータKEY ON、下位がチャンネル番号0/1/2 |

`channel`は実機のチャンネル1/2/3に対し0/1/2。FNUMの上位書込みはラッチだけを更新し、下位書込みで適用されるため、JSONは通常周波数と特殊周波数の両方で上位→下位の順にする。

## 入力ケース

| ケース | 入力と比較目的 |
| --- | --- |
| `fm_single_operator_1`～`4`（4件） | Algorithm 7、対象オペレータだけTL0・KEY ON。他はTL127かつKEY OFF。4通りのアドレスとKEY ONビットを独立に検証する |
| `fm_algorithm_0`～`7`（8件） | 同じ周波数、O1–O4のTLを32/24/16/0、倍率を1/2/3/1として全KEY ON。Algorithmだけを変え、接続の数値波形を別々に参照生成する |
| `fm_envelope_attack_decay_sustain_release` | O1単独、AR20、D1R20、D2R0、SL4、RR12。1024でKEY ON、1572864でKEY OFF、2097152まで採取。attack/decay/一定sustain/releaseを有限区間の信号として確認し、内部状態の証明とは区別する |
| `fm_feedback_0_3_7` | O1単独、Algorithm 7でfeedbackを0→3→7に変更。B0h書込み時に位相や履歴を誤ってリセットしないことを比較する |
| `fm_frequency_block_multiple` | FNUM/Block/倍率を順に変更し、周波数ラッチ、Blockの効果、倍率2、倍率0の0.5倍動作を比較する |
| `fm_detune_zero_positive_negative` | 倍率1でDTの符号化0→2→6を比較。デチューンはkeycode依存であり、一定Hzの増減として期待値を決めない |
| `fm_channel3_multi_frequency` | チャンネル3、Algorithm 7、4つの周波数設定、27h=40hで全KEY ON。途中で通常モードへ戻し、特殊レジスタの対応と設定変更を比較する |
| `fm_channel3_csm_timer_a` | ソフトウェアから28hへKEY ONを送らず、Timer AとCSMでチャンネル3を発音させる。Timer A値1008、2048に27h=85hで開始、16384に10hで停止・解除する |

各アルゴリズムの接続は固定`fm_channel::output_4op`を根拠とする。

| Algorithm | 音声出力へ加算されるオペレータ |
| --- | --- |
| 0–3 | O4 |
| 4 | O2 + O4 |
| 5–6 | O2 + O3 + O4 |
| 7 | O1 + O2 + O3 + O4 |

同じ出力オペレータの組でも変調の接続は異なる。Algorithm番号に従って音量が増える、または任意の短い窓のFFTが必ずすべて異なる、という条件は置かない。完全な入力履歴に対する参照FM整数列を生成済みで、候補出力はその列へexact比較する。本パッチでの8列の違いは確認したが、任意のパッチの識別可能性とは区別する。

## 理論上の最低条件

`expect`は既存の`silent_outputs`、`constant_windows`、`irq_initial`、`irq_edges`に加え、以下を使用する。

- `nonzero_windows`: 指定した区間に少なくとも1標本の非0があること。全標本が非0という意味ではない。KEY ON直後の遅延を避け、基本発音は4096～65536の区間を使う。
- `comparison_goals`: 人間が比較項目を追跡するための文字列。機械的な合格判定として数えない。

KEY ON前のFMと全ケースのSSG3出力は0。基本発音と各Algorithmは明示KEY ON後にFM出力が存在することを最低条件とする。生成後のrelease・envelope・feedback・デチューンの判定範囲と測定条件は[FM_EXPECTATIONS.md](FM_EXPECTATIONS.md)へ記録した。未測定の内部状態や実機の音質を断定しない。

FNUM/Block/倍率のケースはDT0であり、ソースの位相増分計算から次の関係を導出できる。これはFM内部の位相増分であり、ホストの1標本ごとの位相やHz値ではない。

| 開始クロック | FNUM | Block | 倍率レジスタ | 内部位相増分 |
| --- | --- | --- | --- | --- |
| 初期設定 | 617 | 4 | 1 | 4936 |
| 65536 | 1234 | 4 | 1 | 9872 |
| 131072 | 617 | 5 | 1 | 9872 |
| 196608 | 617 | 5 | 2 | 19744 |
| 262144 | 617 | 5 | 0（0.5倍） | 4936 |

式は`phase_step = ((FNUM × 2) << Block) >> 2`、DTを加えて17ビット化した後、倍率を適用する。今回のDT0の値では17ビット境界をまたがない。後続比較ではこの関係と参照波形を照合する。

CSMケースはTimer Aの周期が`(1024 - 1008) × 12 × 6 = 1152`クロック。2048開始なので初回満了は3200。3196/3200の状態読出しで満了を挟み、IRQは3200にON、16384の停止・状態解除でOFFとする。状態が既に立っている間の繰返し満了を余計なIRQエッジにしない。このIRQ列と、ソフトウェアKEY ONなしの非0音声・停止後の末尾無音を参照生成で確認した。Forth実装のCSM対応が確認できたことにはならない。

envelopeケースではD2R0を使って、sustain中の減衰とKEY OFF後のreleaseを分ける。今回の参照出力で長いsustain区間のピーク範囲とrelease後の0を確認した。内部状態まで検証する追加ケースでは、所定の段階へ到達しなかった場合に試験済みとせず、採取時間かケースを調整する。

## 固定ソースと確認状態

以下はすべてymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。

| 根拠ID | ソースと確認箇所 |
| --- | --- |
| `opn_registers` | [ymfm_opn.h](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h): OPNレジスタ表、`operator_offset`、倍率・分周・CSM設定 |
| `operator_mapping` | [ymfm_opn.cpp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp): `operator_map`、KEY ONレジスタ処理、FNUM上位ラッチと下位適用 |
| `channel3_frequency` | 同ファイルの`cache_operator_data`と`compute_phase_step`: 特殊周波数の対応、Block、倍率、DT |
| `fm_engine` | [ymfm_fm.ipp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp): `keyonoff`、envelope処理、`output_4op`、feedback |
| `csm_timer` | 同ファイルの`engine_timer_expired`と`engine_mode_write`: Timer A満了によるCSMとモード/タイマー解除 |

標準PythonでJSON構文、18ケースのID重複、必須項目、イベント時刻順・範囲・4クロック境界、バイト範囲、使用するレジスタ範囲、O1–O4の配置、Algorithm値、FNUM上位→下位の順序、期待区間・IRQエッジの時刻を検査済み。参照生成・exact再生成一致・補助判定の結果は[FM_EXPECTATIONS.md](FM_EXPECTATIONS.md)に記録する。

残る試験範囲は、チャンネル3の各Oと特殊周波数の対応を分離する単独発音、SSG-EG各形状、全Key Scale Rate/各envelope rate境界、全DT/倍率組み合わせ、極端なFNUM/Block、CSMと通常KEY ONの重なり、同時刻のリセット、4クロック境界外の書込みなど。必要な実装単位へ追加し、初版の全FM機能を18入力だけで網羅したとは扱わない。
