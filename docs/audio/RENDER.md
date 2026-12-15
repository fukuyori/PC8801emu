# 時刻付きYM2203参照生成器

## 目的と実装範囲

`scripts/render-ymfm.py`は人工JSONケースをPython標準ライブラリで読み、検証専用C++14プログラム`tests/audio/reference/render.cpp`へ渡す。固定版ymfmからFM+SSG3チャンネルの整数列と状態/IRQ等のログを生成する。Forth実行版へC++をリンクせず、ROM・ゲーム・音声デバイスを使用しない。

固定原本とライセンスは[REFERENCE.md](REFERENCE.md)、取得・Zig環境は[BUILD.md](BUILD.md)、入力と時刻規則は[CASES.md](CASES.md)と[FM_CASES.md](FM_CASES.md)による。プリスケーラ初期値6、クロック3,993,600 Hz、MAX fidelity、4入力クロック刻みを使用する。

このタスクの合格範囲は、入力解析、時刻付きイベント実行、ホストコールバック、出力形状、来歴・ハッシュの記録。`expect`全体の厳密な検査器と音声比較許容差は後続タスクで実装する。生成成功を、Forth音源や全期待値の検証成功とは扱わない。

## 使い方

```powershell
python scripts/render-ymfm.py --help
python scripts/render-ymfm.py --suite tests/audio/ssg-timer-cases.json --list
python scripts/render-ymfm.py --suite tests/audio/ssg-timer-cases.json --case timer_a_busy_irq_clear
python scripts/render-ymfm.py --suite tests/audio/ssg-timer-cases.json --suite tests/audio/fm-cases.json
```

`--suite`は複数指定でき、`--case`の複数指定で対象を絞れる。ケースIDの重複・未登録IDは拒否する。`--list`は入力を検査して表示するだけで、コンパイルも書込みも行わない。

Zigの場所は`--zig PATH`で指定する。既定の生成先は`.work/audio-reference/`で、`--output-dir .work/別名`へ変更できる。解決後のパスを確認し、リポジトリの`.work/`配下以外へは書き込まない。

YM2203以外の機器は拒否する。`beep-cases.json`のBEEPは別機器であり、この生成器へ渡さず後続のBEEP検査で扱う。入力の4クロック境界外イベントも拒否する。

## C++との受け渡しと処理順

PythonはJSONを解析後、次のASCII形式をC++の標準入力へ渡す。

```text
YMFM_RENDER_V1 CLOCK_HZ DURATION_CLOCKS SAMPLE_STEP EVENT_COUNT
TIME W REGISTER VALUE
TIME R STATUS_MASK EXPECTED_MASKED_STATUS
```

すべて10進整数。`W`はアドレス→データ書込み、`R`は状態読出し。`R`の期待値はログに残すだけで、この生成器自体では合否を決めない。明示イベントは時刻順、同時刻は入力配列順とする。

各ケースを別プロセスで実行し、音源を新規構築・リセットする。初期設定前に標本を生成しない。時刻`t`の処理は次の順序。

1. `t`までのタイマー期限を実際の期限時刻で処理する。
2. `t`の明示レジスタ書込み・状態読出しを入力順に処理する。
3. `t`のFM+SSG標本を1個生成する。

生成区間は`0 <= t < duration_clocks`。標本は0から4クロック刻みで、終了時刻ちょうどは含めない。期限が標本間にあれば、その期限の時刻でログ・コールバックを処理し、丸めない。タイマーA/Bが同時期限なら検証器の規則としてA→Bの順に処理するが、現在の入力群は同時満了の実機動作を検証するものではない。

`ymfm_set_timer`の正の期間を入力クロック数として期限へ変換し、負の期間で取り消す。満了時には古い期限を外してから`engine_timer_expired`を呼び、コールバックによる次周期の再登録を保持する。期間0は無限ループを避けるためエラーにする。

BUSYの終了時刻を`ymfm_set_busy_end`から保持し、`now < busy_until`のときだけBUSYを返す。モード書込みとIRQ同期は、期限処理済みの現在時刻でエンジンへ反映する。外部I/Oは人工固定入力0とし、読書きの要求を記録する。コールバックを空のまま試験しない。

## 生成物

各ケースのディレクトリに次を保存する。

| ファイル | 内容 |
| --- | --- |
| `input.txt` | C++へ渡した正確なテキスト入力 |
| `samples.s32le` | 符号付き32ビットlittle-endian、1標本につき`fm, ssg_a, ssg_b, ssg_c`の順で4値 |
| `events.jsonl` | レジスタ書込み、状態読出し、タイマー登録/取消し/満了、BUSY期限、IRQ、外部I/Oの時刻付きログ |
| `metadata.json` | 入出力ハッシュ、固定参照、clock/fidelity、コンパイラ、生成条件と状態 |

PCMの期待サイズは`duration_clocks / 4 × 4出力 × 4バイト`。WindowsでもCRTの標準出力をバイナリモードへ切り替え、改行変換による破損を防ぐ。符号付き値は明示的にlittle-endianへ直す。標本0の時刻は0であり、以後`index × 4`。

ログは`type`と`t`を必ず持つ。状態読出しは生の`value`、`mask`、入力の`expected`を保存する。たとえばタイマー状態解除直後でも、書込みによりBUSYが立って生の値が128になる場合があるため、状態bit0/1の確認とBUSYを区別する。

メタデータには入力JSON全体・C++テキスト入力・PCM・ログのSHA-256、参照リビジョン、vendorマニフェスト、wrapper/Pythonのソースと実行ファイルのSHA-256、コンパイラ実パス・バージョン・コマンド、OS/CPUを記録する。成功したケース一覧と各メタデータのハッシュを`render-manifest.json`へ保存する。

再生成開始時は以前の成功マニフェストを外す。各ケースのPCM/ログは`.tmp`へ書き、正常終了・サイズ/ログ形状検査後に置き換える。失敗時の`.tmp`は調査用に残し、成功メタデータを作らない。

原本はビルド前に既存の`snapshot-ymfm.py --verify`で照合する。実行ファイル・Zigキャッシュ・一時ファイルは`.work/ymfm-reference/`へ保存し、コンパイル240秒、各ケース実行60秒で上限を設ける。入力は1ケース100,000イベント、10,000,000標本まで。これは検証器の資源上限であり、実機仕様ではない。

## 実行確認

2026-12-15、Windows、Python 3.14.3、Zig 0.17.1で、SSG/タイマー8件とFM18件の合計26件・1,639,500標本を実際に生成した。全件でPCMサイズとJSONLログの時刻順を確認した。別の出力先へ再生成し、26件のPCM・ログ・テキスト入力がバイト単位で一致することと、マニフェストから各生成物までのハッシュを確認した。

コールバック接続の確認として、20件の状態読出しと4ケースのIRQエッジ列を確認した。Timer Aの188でBUSY、192でBUSY解除、288でIRQ発生・400で解除、Timer Bの1152で発生・1200で解除、CSMケースの3200で発生・16384で解除を実ログで確認した。タイマーの満了後の再登録と停止時の取消しもログへ記録される。

不正な時刻境界・順序・バイト値、パスを含むID、不正型のヘッダー、未登録ケース、BEEP入力、`.work/`外への出力を拒否することも確認した。

これらの確認と、全PCM波形・周期・全期待条件の合格判定は別である。Linux/macOSでの実行、BEEPの生成、音声許容差の確定、Forthとの一致は未実施。
