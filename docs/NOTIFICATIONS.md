# 保留イベントとCPU間通知

`PC88-SCHED`は[イベント列](EVENTS.md)を共通の仮想時刻で配送する。callbackのスタックは`( occurrence-ns payload -- )`。機器のlatchやIRQ状態を変更する処理を渡し、callback自身はCPUを実行しない。

| API | 契約 |
| --- | --- |
| `SCHED-EVENT` | `( ns class device xt payload -- id )`。イベント登録。同時刻順はclass、device、連番 |
| `SCHED-NOTIFY` | `( cycles source-context xt payload -- id )`。MAIN/SUBのレートで発生時刻を換算し、CPU通知class、device=MAIN:0/SUB:1として登録 |
| `SCHED-EVENTS @` | 成功したcallback数。CPUの成功実行回数SCHED-STEPSとは別 |
| `SCHED-LAST-AT @` | 最後に実行を試みたcallbackの発生時刻 |
| `SCHED-LAST-APPLIED @` | そのcallbackを適用したSCHED-NOW。差が配送の遅れ |
| `SCHED-LAST-ID @` | そのイベントID。callback失敗時にも診断用に保持 |

SCHED-INITの後に登録する。SCHED-NOTIFYはCPU callback内で呼べるが、別CPUを発生元に偽って渡すと−8841を返す。CPU contextの不正はCPU-CHECKの−8802、時刻・queue容量等は各モジュールのエラーとなる。

実行ループは各CPU命令終了後の小さい方の時刻を「両CPUが到達した時刻」として使う。その時刻以下のイベントだけを取り出し、CPUを実行していない境界でcallbackへ渡す。MAINを先に実行しても、SUBの通知発生時刻が早ければ、queueがSUB通知を先に並べる。

SCHED-RUNでは要求期限も配送の上限とする。命令超過により両CPUが1000nsへ到達していても、99nsまでの要求で100nsのイベントを配送しない。次に100nsまで要求した時点で配送し、そのための余計なCPU命令は実行しない。時刻0・期限ちょうどのイベントも同じ規則で処理する。SCHED-STEPは1 CPU単位の前後でSCHED-NOW以下のイベントを配送する。

## 同時刻順と失敗

classは機器期限0、CPU通知1、標本取得2。同じ時刻・classならdevice、さらに登録連番の順となる。callbackから同じkeyへ追加することはできるが、既に配送を試みたkeyより過去の時刻や、同時刻の下位class/deviceへの追加はSCHED-ORDER-ERROR（−8842）で拒否する。raw E-ADDでこの規則を迂回しても配送前に拒否し、対象をqueueに残す。

callbackを呼ぶ前にPOP recordの全フィールドをlocalsへ取り込み、最後のkey・発生時刻・適用時刻・IDを保存する。callback中のqueue操作がPOP scratchを再利用しても、今回の引数は変わらない。callbackがTHROWした場合はそのイベントは取出し済みであり、自動再試行しない。成功数は増やさず、元のエラーを伝え、後続イベントとCPU実行を止める。変更した機器状態のロールバックは行わない。

SCHED-RUN/STEP/INITの再入はguardで拒否する。機器callbackがCPUを選択して割込状態を更新することは可能だが、そこからCPU-RUNを直接呼ばない。後者はcallbackの契約であり、CPU-RUN自身がschedulerの実行フラグを検査する仕組みはまだない。

SCHED-INITは配送履歴と成功数・停止要求を初期化して時刻を取り直すが、queueを自動消去しない低水準API。マシン全体のリセットには[SCHED-RESET](SCHEDULER.md#停止続行リセット)を使い、両CPU・機器・I/O接続を初期化する`( -- )`のxtを渡す。queue清掃後に初期化処理を実行し、成功した場合だけreadyへ戻す。新しい機器期限は成功後に登録する。initializer失敗時にもqueueを空にして古いcallbackや部分的な登録を残さず、連番は保持する。

CPU/event callbackからSCHED-STOPを呼ぶと、現在のCPU実行単位またはcallbackを完了して戻り、以後の通知配送を止める。保留通知は消去せず、実行外でSCHED-CONTINUEしてからRUN/STEPすると配送を続ける。停止中も発生時刻・payload・並び順を保持する。STOPは正常な中断で、callback例外の自動再試行や機器状態のロールバックを行う機能ではない。

## 検証範囲

```powershell
sigma tests/time/notifications.fs
```

人工OUT/INを両方向に接続し、queue保留、時刻順への並替え、次のINへの反映、CPU WAITと発生時刻の分離を確認する。時刻0、期限境界、class順、callbackによる追加、順序違反とcallback例外も検査する。これは8255自体の実装ではない。

命令単位の限界も試験する。MAINのINはmarker7T=1752ns、SUBのOUTはmarker7T=1750nsとなるが、MAINのIN命令を先に実行した場合、その読出し結果は古い値のまま。SUBの書込みは2750nsの到達境界で配送される。通知列を並べ直せても、実行済みの読出しを遡って修正することはできない。PIOと実ROMの互換性確認は後続で行う。
