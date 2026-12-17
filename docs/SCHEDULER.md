# 2 CPUの命令境界スケジューラ

`src/scheduler.fs`の`PC88-SCHED`は、CPUごとの累積CYCLESを[整数ns](TIME.md)へ換算し、遅れているCPUを命令単位で実行する。両CPUのCPU-INITとメモリ・I/O接続を終えてからSCHED-INITする。SCHED-INIT自身はCPUやRAMを初期化しない。

| API | 動作 |
| --- | --- |
| `SCHED-INIT ( -- )` | CPU実状態から両終了時刻を取り込み、時刻原点の再設定を許可。成功数と停止要求を初期化。queueは保持 |
| `SCHED-STEP ( -- )` | 現在までのイベントを配送し、終了時刻が小さいCPUをCPU-RUNの現在CYCLES+1まで動かし、新しい現在まで配送。同時刻はMAINを先にする |
| `SCHED-RUN ( deadline-ns -- )` | 両CPUの終了時刻が期限以上になるまで実行し、期限以下の到達済みイベントを配送。過去の期限はCPU追加実行も巻戻しもしない。CPUはまとめて実行するが、命令・イベント・停止の順序はSCHED-STEPの繰返しと同一（下記） |
| `SCHED-REFRESH ( -- )` | CPU実状態から時刻を更新。SCHED-INIT以外でのCPU巻戻しを拒否 |
| `SCHED-MAIN-NS @` / `SCHED-SUB-NS @` | それぞれの実際の命令終了時刻をfloorで表したns |
| `SCHED-NOW @` | 上記2値の小さい方。両CPUが到達した時刻 |
| `SCHED-STEPS @` | 成功したCPU実行の回数。SCHED-STEPでは1回が命令・割込応答・HALT進行の1単位、SCHED-RUNでは1回が下記のまとめ実行1回 |
| `SCHED-STOP ( -- )` | 停止要求を立てる。CPU callback・イベントcallbackからも呼べる |
| `SCHED-STOPPED @` | 停止要求があればTRUE |
| `SCHED-CONTINUE ( -- )` | 実行外かつreadyの状態で停止要求を明示解除 |
| `SCHED-RESET ( initializer-xt -- )` | 実行外でqueueを清掃し、初期化処理を実行して新しい時系列を開始 |

CPU-RUNは命令を途中で切らない。1nsだけ要求してもMAINがCALLを完了すれば17Tまで進み、その超過分を保持する。HALT中もCPUの既存契約に従って時刻が進む。割込応答もCPU-RUNが実行する単位であり、追加の通常命令を強制しない。DD/FD prefixの連続や機器WAITがあるため、超過時間を固定の最大命令時間に制限できるとはしない。

SCHED-RUN/STEP/INITの再入やCPU callbackからの呼出しは`SCHED-STATE-ERROR`（−8841）で拒否する。CPUの未設定割込を表すNEVERへ期限が達する実行も拒否する。時刻の負数・範囲超過はTIME-RANGE-ERROR。CPU callbackの例外は元のコードで伝播し、その場で以後のCPU実行を止め、CPUとschedulerの実行中フラグを解除する。CPU失敗状態はCPU-RUN側で保存されるが、schedulerの時刻は最後の成功した更新のままの場合がある。診断時にSCHED-REFRESHできる。命令の途中から安全に再開できるという保証ではない。

## まとめ実行

SCHED-RUNは、選んだCPUを1単位ずつではなく、1回のCPU-RUNで次の時刻のうち最も早いものに達するまで実行する：相手CPUの終了時刻（MAINは同時刻優先のため+1ns）、次のイベント時刻、期限。1単位ずつ実行しても、この時刻まではCPU選択もイベント配送も変わらないため、命令の実行順はSCHED-STEPの繰返しと同一になる。実行中のCPU callbackがイベントを追加した場合（`E-ADD-HOOK`経由）とSCHED-STOPを要求した場合は、現在の単位を完了したところでまとめ実行を終える。`tests/time/scheduler-batch.fs`で、SCHED-STEPの繰返しとレジスタ・CYCLES・RAM・イベントと停止の記録が一致することを検査する。

MAINとSUBのクロックはほぼ等しいため、互いに追い越すまでの区間は短く、この方式だけでは実行回数はあまり減らない。`SCHED-QUANTUM-NS`（既定0）を正にすると、相手CPUの時刻をその値だけ越えて実行する。実行回数は大きく減るが、MAINとSUBのI/Oの前後関係が最大でその幅だけ変わり、SCHED-STEPの繰返しとの同一性はなくなる。製品の `HEADLESS-RUN`（`src/headless-run.fs`）は実行中だけ16 µs（`HEADLESS-QUANTUM-NS`）を使い、終了時に元の値へ戻す。理由と測定値は[PERFORMANCE_PLAN.md](PERFORMANCE_PLAN.md) 3.3節。

## 停止・続行・リセット

SCHED-STOPは正常な停止要求で、例外ではない。CPU callback内で要求した場合は現在の命令・割込応答・HALT進行単位を完了し、実際の終了時刻と成功数を保存して戻る。その後はイベントも他CPUも追加実行しない。イベントcallback内で要求した場合はそのcallbackを完了して成功数に含め、次のイベントやCPUを実行せず戻る。既に停止要求があればRUN/STEPはCPUやイベントを進めない。

停止中もCPUコンテキスト、RAM、保留イベントを保持する。SCHED-CONTINUE後のRUN/STEPで再開する。CPU命令の期限超過分を捨てず、停止前のI/O発生時刻も変更しない。SCHED-INITと成功したSCHED-RESETも、新しい時系列の初期化として停止要求を解除する。callback内からCONTINUEで停止を取り消すことはできない。

SCHED-RESETは`E-RESET → initializer-xt EXECUTE → 内部SCHED-INIT`の順で実行する。initializerは`( -- )`で、呼出し側が両CPU・機器・RAM・I/O接続の初期化をまとめたwordを渡す。初期化中はschedulerをnot readyかつ実行中とし、schedulerへの再入を拒否する。機器イベントをSCHED-EVENTで登録するのはRESETが成功してから行う。null xtは状態変更前に−8841で拒否する。

initializerが失敗した場合は、その途中にraw E-ADDで追加されたイベントも含めてqueueを空にし、ready=FALSE、実行中guardを解除して元の例外を返す。CPU・機器の部分的な初期化を巻き戻すものではなく、以後のRUN/STEP/CONTINUEは拒否する。初期化を修正して再度SCHED-RESETする。成功まで古いcallbackは実行しない。イベント連番はRESETでも巻き戻さない。

headlessの入口（`src/headless-run.fs`）はこの順序に合わせて2つの処理を受け取る。`HEADLESS-RUN-STARTED ( initializer starter deadline -- error )` は、initializerをSCHED-RESETの中で実行し、RESET成功後（ready）、最初の命令の前にstarter `( -- )` を1回実行してから期限まで実行する。`VC-START` のようにSCHED-READYを必要とする機器の起動・イベント登録はstarterで行う。starterに0を渡すと何もしない。従来の `HEADLESS-RUN ( initializer deadline -- error )` はstarter=0と同じ。starterの例外も他の失敗と同様に結果へ記録し、元のQへ戻す。

これはRESET失敗に対するready制御であり、一般のCPU/callback例外へ新しいfault latchを追加したものではない。通常例外後の部分命令からの安全な続行は保証しない。

## 精度の範囲

これは命令単位の決定的な実行順であり、両CPUの全バスアクセスを厳密な発生順に並べる機構ではない。例えば一方が時刻7相当の読出しを含む命令を実行済みになり、その後に他方の時刻6相当の書込みを実行すると、読出し結果を遡って変更できない。将来の通知キューだけではこの制約を解消できず、必要ならCPUをバス境界で中断可能にする等の別設計が必要になる。

CPU callbackのCYCLESは[IO.md](IO.md)の呼出し時点に対応する。命令終了時刻をI/Oの発生時刻へ置き換えない。[保留通知](NOTIFICATIONS.md)はこの値を共通時刻へ換算する。互換性は実ROM・PIO・FDCと代表作の試験で確認する。現段階でゲーム互換性や実機タイミング一致を主張しない。

## 検証

```powershell
sigma tests/time/scheduler.fs
sigma tests/time/control.fs
sigma tests/time/scheduler-batch.fs
```

人工RAM上のNOP、CALL、HALT、IM1/NMI応答、人工WAITを使用する。MAIN同時刻優先、異なる初期時刻、両CPUの期限到達、超過分保持、過去期限、明示リセット後の再初期化、callback例外と再入拒否を検査する。実ROM・デスクトップ・ホスト時計を必要としない。

control試験では、callback停止後の後続イベント保持、CPU callback停止時の命令完了、RUN/STEPの続行、両HALT CPUへの時刻付きIRQ/NMIでの復帰を確認する。RESET前の清掃、古いidの無効化、initializer失敗時の実行拒否と再初期化、callbackからのRESET/CONTINUE再入拒否も検査する。HALT復帰は人工IM1/NMIの試験であり、8255/FDCや実機ディスク起動の確認ではない。
