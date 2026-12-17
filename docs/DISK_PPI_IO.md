# ディスクPPI：MAIN/SUBのFC〜FF接続

`src/disk-ppi-main.fs`は[mailbox adapter](DISK_PPI_LINK.md)を既存の[2CPU I/O dispatch](IO.md)へ接続する独自Forth/MITコード。固定MAMEの標準PC80S31に合わせ、両CPUともlow8bitのFC〜FFをA/B/C/controlへ割り当てる。配線・未駆動・mode1/2の範囲はmailbox文書の採用契約を維持する。

## APIと初期化

`PC88-DISK-PPI-IO` vocabulary。

| API | スタック・契約 |
| --- | --- |
| `DISK-PPI-ATTACH` | `( link -- )`、既存`DISK-PPI-BIND`の所有権・寿命検査後、MAIN/SUBそれぞれFC〜FFのIN/OUT handlerを登録 |
| `MAIN-DISK-PPI-IN` / `SUB-DISK-PPI-IN` | `( full-port -- byte )`、対応CPUのCYCLESを既存READへ渡す |
| `MAIN-DISK-PPI-OUT` / `SUB-DISK-PPI-OUT` | `( byte full-port -- )`、対応CPUのCYCLESを既存WRITEへ渡す |

CPU・PPI・linkのcold構築とI/O table登録はmachine initializerへまとめ、`SCHED-RESET`で古いqueueを清掃してから行う。CPU側dispatch用の`MAIN-IO-ATTACH` / `SUB-IO-ATTACH`はcallerが行う。PPI ATTACH自体はCPU hookを置換せず、両PPI・mailbox・CPU RAM・counterをresetしない。I/O tableのFC〜FF以外も変更しない。

headless実行用の組立ては `src/machine-disk.fs` の `MACHINE-DISK-RESET ( -- )` で行う。2つのPPIとlinkを1組確保し、`PPI-INIT`→`DISK-PPI-LINK-INIT`→`DISK-PPI-ATTACH` をinitializer（SCHED-RESET内、eventが空でschedulerが未準備の間）で実行する。FDC・ドライブは接続しない。

同じlinkへの再attachはobserverを再確認してhandlerを登録し直すだけで、pending通知を保持する。IO-RESETでtableだけが消えた場合は同じlinkを再attachする。別linkへの変更はmailbox基盤のcold-windowと寿命契約に従う。cold CPU reset後に古いmailbox時系列をそのまま継続せず、machine resetでlinkも再構築する。

handlerはbound linkとregを検査してから、実行中CPUが対応sourceと一致することを確認する。MAIN実行中にSUB handler、またはその逆を呼ぶと−8803で拒否し、peer contextへ切り替えない。CPU非実行時の診断呼出しは対応CPUを選択してCYCLESを読む。unbound/nullは−9090、直接handlerへFC〜FF以外を渡すとcoreの−9041。attachは実行中CPUがあればlinkの寿命エラーで拒否する。

## 発生時刻と通知

`PORT-IN` / `PORT-OUT`がhandlerを呼ぶ開始時点の`CYCLES @`を使う。MAINは3993600Hz、SUBは4000000Hzで既存origin wrapperが整数nsへ換算し、CPU通知class1/device0または1として登録する。memory-mapped用の`IO-CYCLE`、命令完了T、ホスト時計へ置き換えない。

人工プログラム`OUT (FD),A; IN A,(FC)`では、両CPUともOUT marker7T、IN marker18T。MAIN OUTは1752ns、SUB OUTは1750nsで、両OUTが完了した共通到達境界2750nsで配送される。MAINを先に実行してもSUBの早い発生時刻が先に並ぶ。次のINは届いた相手Bを読む。`OUT (FC),A; IN A,(FD)`の逆方向も同じ規則。

handler内で追加WAITを加えても発生markerは変わらず、実際の命令終了Tが延びる。source callbackからSCHED-STOPするとOUT全体を完了して停止し、通知はqueueへ残る。CONTINUE後に元の発生時刻で配送する。

命令単位の限界は解消していない。MAINのINを先に実行し、その後にSUBのOUTを実行した場合、SUBの1750ns OUTがMAINの1752ns INより早くても、実行済みINの結果を修正できない。通知は2750ns境界で届き、その後のreadに反映する。全バスアクセスの厳密な同時実行とはしない。

queue満杯で実OUTのsource通知がthrowした場合、PPI出力latchはcommit済み。handler後の4Tが加わる前なので、CPUはmarker7Tの部分命令状態を保存して戻る。CPU/scheduler/origin/PPI通知のguardは解除されるが、安全な命令再開を保証しない。queueを黙って捨てず、machine reset等の既存失敗復旧契約を使う。

## 人工CPU試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-ports.fs
```

固定Sigma0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）で1139 checksが成功。実D3/DB命令による双方向FC/FD通信、7T/18T marker、full16bit port alias、FF mode/BSRとFE読出し、隣接FB handler保持を検査した。IN tableの全high byte alias、IO-CYCLE poison、MAIN/SUB counterと全peer context/RAMの非混在、両方向のactive CPU guardも確認した。

WAIT、STOP/CONTINUE、命令粒度による先行IN、実CPUのfullqueue failure、unbound/null/不正port、IO-RESET再attach、machine resetで古い通知を消す境界を検査する。試験はリポジトリ直下と`tests`から実行する。

実ROM通信、FDCコマンドとの連携、ディスク起動はこの試験に含めない。標準mode0 mailbox通信の人工Z80検証であり、実機の全タイミングやmode1/2ディスク配線の確認ではない。
