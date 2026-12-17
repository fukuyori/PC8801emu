# ヘッドレス起動と診断

src/cli-run.fs は、引数解析後のヘッドレス起動を受け持つ。利用側はROM・機器・CPU・I/O callbackを初期化するwordと、スケジューラ時系列の期限を渡す。

| API | 内容 |
| --- | --- |
| CLI-EXECUTE ( initializer deadline-ns -- error ) | --headless が指定された状態で初期化wordを実行し、仮想時刻の期限まで走らせる。成功は0、初期化またはCPU/機器callbackの失敗は元のthrow codeを返す |
| CLI-EXECUTE-STARTED ( initializer starter deadline-ns -- error ) | CLI-EXECUTEと同じ。schedulerの準備後・最初の命令の前にstarter（0なら何もしない）を1回実行する。機器の起動（例：`MACHINE-VIDEO-START`）に使う。CLI-EXECUTEはstarter=0と同じ |

期限はホスト時計ではなく、SCHED-RESETで始まる仮想時刻のnsで指定する。自動試験では有限の値を渡し、対話起動を無期限に走らせない。実行前に画面・音声hookをheadless実装へ差し替える。

失敗時は次の形式で診断を標準出力へ出す。

    ERROR code=-4567  CPU=MAIN PC=6  CYCLES=29  TIME_NS=7261
    IO CPU=MAIN PC=2  CYCLES=7  IN PORT=65312  VALUE=165  HANDLED=-1

CPU/PC/cycles/timeは例外伝播時のactive CPU状態。例外がCPU命令ではなくscheduler event内で起きた場合、そのCPUが原因だとは限らず、最後に選択されていたcontextの記録になる。後続のIO行は、直前64件までの完了したIN/OUTで、古い順に出す。portはZ80 callbackが受け取った16bit値。I/O handler自身がthrowした操作は完了記録へ入らないため、その直前の成功アクセスまでを表示する。ROM内容やメモリ内容は出力しない。

このAPIは終了状態をSigmaプロセスの終了コードへ変換しない。起動入口が返されたerrorを扱う。診断形式と人工IN/OUT/失敗経路は次で検証する。

    .\scripts\test-cli.ps1 -Sigma sigma
