# YM2203参照音源

## 採用する参照実装

Forthで実装するYM2203の検証用参照には、Aaron Giles氏の **ymfm** を使用する。実行版のエミュレーションにC++コードを組み込まない。固定した同じ参照実装へ人工レジスタ列を与え、Forth側の波形・状態・タイマー・I/Oを比較する。

| 項目 | 固定値・根拠 |
| --- | --- |
| リポジトリ | [aaronsgiles/ymfm](https://github.com/aaronsgiles/ymfm) |
| Gitリビジョン | [`7c14828549bcfc0fde5347aa32518eb25386d68b`](https://github.com/aaronsgiles/ymfm/commit/7c14828549bcfc0fde5347aa32518eb25386d68b) |
| コミット日時 | 2026-12-10 03:17:54 UTC。GitHubのコミットAPIで確認 |
| 対象クラス | `ymfm::ym2203`。SSGを外部実装へ置換せず、付属の`ssg_engine`を使う |
| ライセンス | [BSD-3-Clause、Copyright (c) 2021, Aaron Giles](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/LICENSE) |
| 言語 | C++14。検証用のオフライン生成器にのみ使用 |

採用理由は、YM2203とSSGを同じコードベースで参照でき、状態・タイマー・IRQをホスト側から駆動でき、固定リビジョンの再現可能な検証に使えるため。QUASI88内の旧MAME/XMAME・fmgen音源を一括で流用しない。

ymfmの[README](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/README.md)は、100%のデジタル精度を目標としていないことを説明している。したがって、ymfmとの一致はソフトウェア参照との一致であり、実機の回路・アナログ音声との完全一致の証明ではない。

## 必要なファイルと依存関係

下表の9ソースファイルすべての冒頭に、BSD-3-Clauseと`Copyright (c) 2021, Aaron Giles`の表示があることを固定リビジョンで確認した。取得時は原本のライセンス全文・著作権表示・免責を保持し、リポジトリの`LICENSE`も取得する。後続タスクで参照コードや表・アルゴリズムを移植する場合も、該当する出典と条件を別途記録する。

| ファイル | ライセンス・著作権 | 役割・依存 |
| --- | --- | --- |
| [`src/ymfm.h`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm.h) | BSD-3-Clause / Aaron Giles, 2021 | 共通型、出力、保存状態、ホストインターフェイス。C++標準ライブラリを使用 |
| [`src/ymfm_fm.h`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h) | 同上 | FMエンジンの宣言。`ymfm_opn.h`から読み込まれる |
| [`src/ymfm_fm.ipp`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp) | 同上 | FMエンジン・オペレータ・タイマーの実装。`ymfm_opn.cpp`から読み込まれる |
| [`src/ymfm_opn.h`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h) | 同上 | `ym2203`、OPNレジスタ、SSGリサンプラー。共通・FM・SSG・ADPCMのヘッダーを参照 |
| [`src/ymfm_opn.cpp`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp) | 同上 | OPN系各チップの実装。YM2203以外も同じ翻訳単位に含む |
| [`src/ymfm_ssg.h`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.h) | 同上 | SSGのレジスタ・3出力・エンジン宣言。`ymfm.h`に依存 |
| [`src/ymfm_ssg.cpp`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.cpp) | 同上 | SSGのトーン・ノイズ・エンベロープ・外部I/O。`ymfm_ssg.h`に依存 |
| [`src/ymfm_adpcm.h`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_adpcm.h) | 同上 | 同じOPNヘッダー内の他チップが必要とするADPCM宣言。`ymfm.h`に依存 |
| [`src/ymfm_adpcm.cpp`](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_adpcm.cpp) | 同上 | 未改変の`ymfm_opn.cpp`を通常リンクするための他OPNチップ向け実装依存 |

検証生成器は、上表のヘッダー群を参照し、`ymfm_opn.cpp`、`ymfm_ssg.cpp`、`ymfm_adpcm.cpp`をコンパイルする構成とする。`ymfm_fm.ipp`は単独コンパイルしない。`ymfm_pcm.cpp`、OPL/OPM等の他音源、MAME本体、SDLはこの参照生成器の対象に含めない。

ADPCMはリンク上の依存であり、YM2203が持つ機能として扱わない。参照原本から他チップを切り落とす独自パッチを作らず、生成器では`ym2203`だけを生成する。これにより上流との差分と検証条件を増やさない。

## 対象機能と除外

| 対象 | 比較する内容 |
| --- | --- |
| FM | 3チャンネル、各4オペレータ、8アルゴリズム、フィードバック、周波数・ブロック、デチューン・倍率、レベル・キー・エンベロープ、SSG-EG |
| 特殊FM動作 | チャンネル3の複数周波数、CSM。内部配列のチャンネル番号2と実機のチャンネル3を区別する |
| SSG | 3トーン、ノイズ、ミキサー、固定音量・エンベロープ、2つの外部I/Oポート |
| 状態・時刻 | アドレス/データ、タイマーA/B、状態ビット、IRQ、BUSY、プリスケーラ選択、リセット |

対象機能の根拠は`ymfm_opn.h`のレジスタ定義と`ym2203`、`ymfm_opn.cpp`の同クラスの処理、`ymfm_ssg.cpp`で確認した。

YM2608/OPNA、ADPCM・リズム音源、OPNA用LFO・ステレオパンは初版対象外。PC-88のBEEP、出力回路のアナログ特性、スピーカーやホストデバイスはYM2203参照の対象外とし、それぞれ別の試験で扱う。音源波形の試験にゲームや音楽のデータを取り込まず、自作の人工レジスタ列を使用する。

## 後続の基準データ生成で固定する方法

以下はソースから決定した実施方法であり、生成器の実装・コンパイル・波形生成はこのタスクでは行っていない。

1. 原本は固定SHAから取得する。取得元、SHA、使用ファイル、原本のハッシュ、コンパイラとビルドオプションを生成結果のメタデータに記録する。上流追従は自動で行わず、参照を更新するときは基準データを再生成して差分を調べる。
2. C++14の小さなオフライン生成器で`ymfm_interface`を実装し、`ym2203`を生成、リセットする。実行版のForthプログラムとは別の検証用プログラムとする。
3. 忠実度は既定値に依存せず、`OPN_FIDELITY_MAX`を明示する。この設定の出力刻みは入力クロック4周期。基準入力クロックを`3,993,600 Hz`とし、出力は`998,400`標本/秒で生成する。このクロックは[固定MAMEのPC-8801設定](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)の値に基づく参照条件で、実機発振周波数の実測結果とは区別する。
4. テスト入力はYM2203入力クロック単位の時刻付きアドレス/データ書込みと状態/I/O読出しとする。同時刻の操作順も固定し、標本境界にない書込みを暗黙に丸めない。最初の試験は4周期境界に揃え、境界外の比較はイベントの処理順と標本対応を後続タスクで定義してから追加する。
5. `generate()`の結果は、`output_data.data[0]`のFM合計と、`data[1..3]`のSSG各チャンネルを分けて符号付き整数列へ保存する。4出力を勝手にステレオやモノラルへ混ぜず、PCMデバイス用48 kHz変換も基準比較の後段へ分離する。
6. `ymfm_set_timer()`の通知から入力クロック単位のタイマー期限を設定し、負の期間は取消しとする。期限到達時に`m_engine->engine_timer_expired()`を呼ぶ。標本を生成するだけでタイマーが進むと仮定しない。`ymfm_update_irq()`の変化と状態読出しを別ログへ残す。
7. `ymfm_set_busy_end()`と`ymfm_is_busy()`でBUSY終了を同じ仮想時刻から計算する。既定の空実装のままBUSY試験を実施しない。モード書込み・IRQ同期も、現在時刻まで進めてからエンジンへ反映する。
8. SSGのI/Oは`ACCESS_IO`のアドレス0/1に対する固定入力と出力ログで検証する。実際のジョイスティック入力やホスト時計を参照生成器へ接続しない。
9. 比較器、固定レジスタ列、時間対応、量子化・丸め、合格許容差は後続の基準データ/比較タスクで実測して記録し、Forth実装の合否判定前に固定する。ここでは許容差の数値を未測定で決めない。

`sample_rate()`、出力の構成、忠実度指定は`ymfm_opn.h`、タイマー/BUSY/IRQ/I/Oの責務は`ymfm.h`、タイマー期限と再登録は`ymfm_fm.ipp`を根拠とする。これらのコールバックの既定実装は最小動作向けであり、正しいタイマー試験を保証するものではない。

## 確認状態

- 固定SHAの存在とコミット情報、9ソースの冒頭ライセンス、ローカルinclude依存、YM2203とSSGのクラス・出力・コールバックをGitHubのソース/APIで確認した。
- 参照原本の取り込み、コンパイル、基準波形生成、Forthとの比較、実機の音声確認は未実施。後続タスクで結果を記録する。
- 本タスクで利用者判断が必要な未決事項はない。参照リビジョンと検証器構成は上記のとおり決定した。後続測定で対象変更や実機でしか確かめられない選択が必要になった場合は、証拠を添えてメインへ報告する。
