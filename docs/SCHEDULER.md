# 2 CPUの命令境界スケジューラ

`src/scheduler.fs`の`PC88-SCHED`は、CPUごとの累積CYCLESを[整数ns](TIME.md)へ換算し、遅れているCPUを命令単位で実行する。両CPUのCPU-INITとメモリ・I/O接続を終えてからSCHED-INITする。SCHED-INIT自身はCPUやRAMを初期化しない。

| API | 動作 |
| --- | --- |
| `SCHED-INIT ( -- )` | CPU実状態から両終了時刻を取り込み、時刻原点の再設定を許可。ステップ数を0へ戻す |
| `SCHED-STEP ( -- )` | 現在までのイベントを配送し、終了時刻が小さいCPUをCPU-RUNの現在CYCLES+1まで動かし、新しい現在まで配送。同時刻はMAINを先にする |
| `SCHED-RUN ( deadline-ns -- )` | 両CPUの終了時刻が期限以上になるまでステップし、期限以下の到達済みイベントを配送。過去の期限はCPU追加実行も巻戻しもしない |
| `SCHED-REFRESH ( -- )` | CPU実状態から時刻を更新。SCHED-INIT以外でのCPU巻戻しを拒否 |
| `SCHED-MAIN-NS @` / `SCHED-SUB-NS @` | それぞれの実際の命令終了時刻をfloorで表したns |
| `SCHED-NOW @` | 上記2値の小さい方。両CPUが到達した時刻 |
| `SCHED-STEPS @` | 成功した命令・割込応答・HALT進行単位の総数 |

CPU-RUNは命令を途中で切らない。1nsだけ要求してもMAINがCALLを完了すれば17Tまで進み、その超過分を保持する。HALT中もCPUの既存契約に従って時刻が進む。割込応答もCPU-RUNが実行する単位であり、追加の通常命令を強制しない。DD/FD prefixの連続や機器WAITがあるため、超過時間を固定の最大命令時間に制限できるとはしない。

SCHED-RUN/STEP/INITの再入やCPU callbackからの呼出しは`SCHED-STATE-ERROR`（−8841）で拒否する。CPUの未設定割込を表すNEVERへ期限が達する実行も拒否する。時刻の負数・範囲超過はTIME-RANGE-ERROR。CPU callbackの例外は元のコードで伝播し、その場で以後のCPU実行を止め、CPUとschedulerの実行中フラグを解除する。CPU失敗状態はCPU-RUN側で保存されるが、schedulerの時刻は最後の成功した更新のままの場合がある。診断時にSCHED-REFRESHできる。命令の途中から安全に再開できるという保証ではない。

## 精度の範囲

これは命令単位の決定的な実行順であり、両CPUの全バスアクセスを厳密な発生順に並べる機構ではない。例えば一方が時刻7相当の読出しを含む命令を実行済みになり、その後に他方の時刻6相当の書込みを実行すると、読出し結果を遡って変更できない。将来の通知キューだけではこの制約を解消できず、必要ならCPUをバス境界で中断可能にする等の別設計が必要になる。

CPU callbackのCYCLESは[IO.md](IO.md)の呼出し時点に対応する。命令終了時刻をI/Oの発生時刻へ置き換えない。[保留通知](NOTIFICATIONS.md)はこの値を共通時刻へ換算する。互換性は実ROM・PIO・FDCと代表作の試験で確認する。現段階でゲーム互換性や実機タイミング一致を主張しない。

## 検証

```powershell
sigma tests/time/scheduler.fs
```

人工RAM上のNOP、CALL、HALT、IM1/NMI応答、人工WAITを使用する。MAIN同時刻優先、異なる初期時刻、両CPUの期限到達、超過分保持、過去期限、明示リセット後の再初期化、callback例外と再入拒否を検査する。実ROM・デスクトップ・ホスト時計を必要としない。
