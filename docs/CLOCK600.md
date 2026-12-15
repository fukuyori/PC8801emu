# 本体の600Hz周期割り込み

`src/clock600.fs`の`PC88-CLOCK600`は、本体の600Hzを[イベント列](EVENTS.md)から`IRQ-CLOCK`へ送る。シリアルRTCの時計・TPとは独立している。周波数の根拠は固定[MAME pc8001.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp)の`clock_irq_w`と600Hzのtimer設定。新規の周期管理・結線コードはMIT。

呼出側が`/CLOCK600`（9セル）を確保して`CLOCK600-INIT`する。CPU・IRQ・schedulerを初期化した後、`origin-ns clock CLOCK600-START`で開始する。最初の期限は原点から1/600秒後。原点は現在のSCHED-NOW以降、indexは1から数える。

| API | 契約 |
| --- | --- |
| `CLOCK600-INIT ( clock -- )` | 停止済み状態を初期化。liveなcallbackを残して初期化する操作は拒否 |
| `CLOCK600-START ( origin-ns clock -- )` | 停止済みsourceを開始。開始失敗時はclock contextを変更しない |
| `CLOCK600-STOP ( clock -- )` | 次のeventを取り消し、停止する。既に発生したIRQ pendingは消さない |
| `CLOCK600-TIME ( index origin -- at )` | `origin + floor(index × 10⁹ / 600)`。中間積は128bit、加算overflowも検査 |

contextにはORIGIN、次回INDEX、発生回数COUNT、event ID、ACTIVE、最後の発生時刻LAST-AT、適用時刻LAST-APPLIED、次の期限NEXTを持つ。offsetは`C6>`の定数で取得する。次のeventは最大1件。配信後は丸めた周期を足さず、次indexから絶対期限を計算する。600回目は原点+1秒、長期indexでも丸めが累積しない。

sourceのeventはclass=機器期限、device=2とする。VRTC等と同時刻の場合は他のdevice番号に従って配送する。CPUをcallbackから再帰実行せず、[本体IRQ結線](IRQ_CPU.md)でlineだけを更新する。マスク中の複数edgeはIRQ側のpending1bitへまとまるが、sourceの発生回数は個別に数える。

STARTはschedulerの実行外、STOPは実行外またはevent callback境界で使える。失敗したcallbackは再試行せず、sourceをinactive/event無しの診断可能な状態へ残す。適用済みIRQをロールバックしない。初期化不備は−8970、不正index・過去原点は−8971、時刻overflowはTIME-RANGE-ERROR、queue満杯はE-FULL-ERRORとなる。

マシン全体のSCHED-RESETではqueueが先に消える。initializerでCLOCK600-STOP→CPU/機器初期化→CLOCK600-INITを行い、RESETが戻ってscheduler準備完了となった後にSTARTする。以前のevent IDは再使用しないため、新しいsourceを古いIDで取り消せない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/irq/clock600.fs
```

固定Sigma 0.15.3で53項目が成功した。絶対期限と長期index、masked pending、停止・再開、同時刻の取消し、reset、満杯時context不変を検査する。連番枯渇を人工設定し、発火後の次回登録失敗でinactive/event無し・発生記録とIRQ保持・後続未実行・guard解除となることも確認する。

600回の期限検査はCPU時刻を人工的に1秒へ進めてqueueをcatch-upさせた試験で、各IRQを1秒間実CPUで受理したという意味ではない。最後の発生時刻と適用時刻を別に検査する。別の10.1ms試験では、実CPUのEI/HALTとIM2 ISRが6回の600Hz edgeを受理し、すべてのRETIでstackが戻ることを確認した。実機の発振器精度や実ゲームの同期は未検証。
