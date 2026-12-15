# SSG・タイマー・BEEPの人工入力ケース

## 位置付け

本書とJSONは**後続の生成器・Forth実装へ与える入力と、ソースから導出した期待値**である。参照波形の生成・音源の実行・波形比較は未実施。音声比較の許容差は後続タスクで確定する。

YM2203は [REFERENCE.md](REFERENCE.md) の固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`、入力クロック3,993,600 Hz、`OPN_FIDELITY_MAX`、初期プリスケーラ6で参照する。BEEPはYM2203とは別のPC-88機器として扱う。ゲーム・ROM・既存曲のデータは使用しない。

- [`ssg-timer-cases.json`](../../tests/audio/ssg-timer-cases.json): SSG5ケース、タイマー3ケース。
- [`beep-cases.json`](../../tests/audio/beep-cases.json): 固定BEEPのON/OFF 1ケース。

## JSONの最小形式と実行順

共通項目は`format_version`、`device`、`reference_revision`、`clock_hz`、`time_unit`、`sample_step_clocks`、`reset_each_case`、`cases`。YM2203には`fidelity`と`initial_prescale`も指定する。各ケースは`id`、終了時刻`duration_clocks`、根拠IDの`sources`、`events`、`expect`を持つ。すべての数値は10進整数である。

時刻`t`は、YM2203では音源入力クロック、BEEPでは本体基準クロックの経過数。秒へは`t / clock_hz`で変換する。各ケースは**新しく構築・リセットした機器**を時刻0から使う。前のケースのカウンタ・位相・IRQ・保留イベントを流用しない。

1. イベントは`t`の昇順。同時刻の明示イベントはJSON配列順で処理する。
2. 時刻`t`では、その時刻までに期限となった機器イベントを先に処理し、その後で明示イベントを実行する。タイマー満了時刻ちょうどの状態読出しは満了後の値を返す。
3. 4クロック刻みの出力標本は、同時刻の機器イベントと明示イベントを処理した後で生成する。最初の標本は時刻0。`duration_clocks`ちょうどの標本は含めない。YM2203ケースの時刻0の設定列を先に適用し、初期設定前に`generate()`しない。
4. `write_register`は同時刻に`write_address(register)`、`write_data(value)`を順に呼ぶ検証用操作。実CPUのI/O命令時間を表すものではなく、BUSY中の連続人工設定も許容する。実機バスの書込み間隔は別試験とする。
5. `read_status`は`(read_status() & mask) == expected`を検査する。タイマー状態とBUSYを混同しないようにマスクを分ける。`write_port`はPC-88のI/Oポートへの書込み。
6. `expect`の期間は`from <= t < until`。`periods`は期間内の定常周期と、指定時は上下値を検査する。絶対初期位相の合否判定は行わず、イベント境界の直後に残るSSG保持値も周期と混同しない。
7. `irq_edges`は指定時刻に変化するIRQの完全な列とし、未記載の余計な変化は不合格。`irq_initial`は時刻0の設定前の状態。

純音の周期とBEEPの検査は絶対初期位相を拘束しない。一方、ノイズ・エンベロープの状態列を比較するときは、新規機器のリセット状態、時刻0の最初の生成、16入力クロックごとのSSG更新と標本保持を参照条件として固定する。このソフトウェア参照の状態列を、実機の電源投入時のアナログ位相と同一だとは扱わない。

プリスケーラ変更、4クロック境界外の操作、同時に満了する複数タイマーは、この最小ケース群ではまだ扱わない。後続の境界試験として独立に追加する。

## ソース根拠と周期

| 根拠ID | 固定ソース・対象 |
| --- | --- |
| `ssg_registers` | [ymfm_ssg.h](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.h): レジスタ0–15、ミキサー、周期、音量、形状 |
| `ssg_clock` | [ymfm_ssg.cpp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_ssg.cpp): `ssg_engine::reset`、`clock`、`write` |
| `ssg_output` | 同ファイルの`ssg_engine::output`: 論理ゲート、32段振幅、エンベロープ。固定音量15の出力値は16382 |
| `ym2203_prescale` | [ymfm_opn.cpp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp): `ym2203::update_prescale`、`ssg_resampler::resample_n_1`、`write_to_output` |
| `opn_registers` | [ymfm_opn.h](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h): タイマー値・モードビット、3 FMチャンネル×4オペレータ、初期分周6 |
| `fm_timers` | [ymfm_fm.ipp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp): `update_timer`、`engine_timer_expired`、`engine_mode_write`、`engine_check_interrupts` |
| `ym2203_busy` | [ymfm_opn.cpp](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp): `write_data`で32×分周クロック、`read_status`でBUSYを合成 |
| `pc88_beep` | [MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp): `port40_w`のbit5、`BEEP`の`MASTER_CLOCK / 16 / 13 / 8` |

既定分周6・MAX出力ではSSGエンジンを16入力クロックごとに進め、4クロック標本で保持する。したがって以下の値となる。

| 対象 | 入力クロック単位の期待値 |
| --- | --- |
| 純音の1周期 | `32 × max(1, tone_period)`。SSGカウンタ満了ごとの反転はその半分 |
| ノイズのLFSR更新間隔 | `32 × max(1, noise_period)`。**音声波形全体の繰返し周期ではない** |
| エンベロープ1段 | `16 × max(1, envelope_period)`。32段の繰返し形状なら1周はその32倍 |
| タイマーA | `(1024 - timer_a_value) × 12 × 6` |
| タイマーBの継続周期 | `16 × (256 - timer_b_value) × 12 × 6` |
| データ書込み後のBUSY | `32 × 6 = 192`。終了時刻ちょうどから解除 |
| 固定BEEP | `16 × 13 × 8 = 1664`クロックで1周期。半周期832、周波数2400 Hz |

タイマーBの**初回**は`engine_mode_write`内で`-(m_total_clocks & 15)`の補正を受ける。JSONでは新規機器の初期設定を時刻0・標本生成前に行うため、その補正を0に固定できる。任意の開始時刻で常に上表の継続周期になるという期待値にはしない。

## 各ケースの意図

| ID | 入力と期待結果 |
| --- | --- |
| `ssg_three_tones` | A/B/Cの周期値32/64/96、固定音量15、ノイズ無効。分離出力の周期1024/2048/3072と値0/16382を比較 |
| `ssg_zero_and_one_tone_period` | 周期値0と1の両方が32クロック周期になることを確認 |
| `ssg_mixer_gate_and_volume_mute` | Aの純音から、トーン・ノイズを両方無効にし、最後に音量0。両方無効はミュートではなく16382のDCとなり、音量0で初めて0になる |
| `ssg_noise_lfsr` | ノイズ周期値5、Aだけで再生。初期状態1の17ビット右シフトLFSR、ビット0/3のXOR、更新間隔160を参照。出力の反転間隔そのものを160固定とはしない |
| `ssg_envelope_repeat_and_hold` | 周期値4、形状0xCの上昇繰返しを2048クロック周期で観測し、4096で0x9の下降・0保持へ変更。SSG保持値の境界を避けた末尾区間で0を検査 |
| `timer_a_busy_irq_clear` | A値1020、モード0x05で開始。BUSYを188/192、A満了を284/288で挟み、400で0x10を書いて停止・状態解除・IRQ解除 |
| `timer_b_irq_clear` | B値255、モード0x0Aで時刻0開始。1152で状態bit1とIRQ、1200で0x20を書いて停止・解除 |
| `timer_a_flag_enable_and_running_clear` | Aを状態更新無効の0x01で開始、400で0x05へ変更。既に走るタイマーは再起動せず576で要求。600の0x15で走行を維持して状態だけ解除し、864で再要求、920の0x10で停止 |
| `beep_fixed_tone_gate` | 40h bit5を832でON、5824でOFF。ON期間の周期1664、OFF期間の無音を検査。アナログ振幅とON時の絶対位相は判定対象外 |

ノイズは、更新前の状態`x`から`(x >> 1) | (((x ^ (x >> 3)) & 1) << 16)`へ進め、その最下位ビットをゲートに使う。JSONの`noise`はこの状態遷移を表す。エンベロープは32段だが、振幅値は線形ではないため`direction`は段階順の上昇/下降を意味する。

BEEPの40h bit7を使う直接波形出力は含めない。固定MAME側にも解釈上のTODOがあるため、bit5の固定BEEPと混ぜず、後続のBEEP実装で資料照合と別ケースを追加する。

## 確認状態と次の作業

JSONは標準Pythonで構文、必須項目、ID重複、バイト範囲、時刻順、4クロック境界、期待区間・IRQ時刻の範囲を検査する。周期は上表から算術確認する。この検査は参照音源の実行試験ではない。

次の比較タスクで、固定SHAの参照生成器、期待条件の検査器、実際のPCM/IRQ記録、波形比較の許容差を実装する。元ソースには既存ライセンスがあるが、このJSONの入力列と期待条件は本プロジェクトで新規作成した人工テストである。
