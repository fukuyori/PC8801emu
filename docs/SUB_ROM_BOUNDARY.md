# 未改変SUB ROM：初期待ちの診断

2623・2624の結果。手元の標準PC80S31 `disk.rom`を既存の厳密サイズloaderと[標準SUB map](SUB_MEMORY.md)へread-onlyで接続した。初期待ち3条件はFDC未到達。人工MAINのcommand0転送を接続すると、最初の未実装F8 motor書込みへ到達した。commandの最終正常終了、boot、割込み応答は未確認である。

## ローカル専用harness

```powershell
./scripts/test-sub-rom-boundary.ps1
```

`tests/disk/sub-rom-boundary-local.fs`をリポジトリ直下のworking directoryで実行する。runnerはどのdirectoryから起動してもその場所へ移動して戻る。private ROMがない通常環境向けの必須testにはしない。

- `roms/pc80s31/disk.rom`の2048bytesと、固定MAME標準SHA-1 `bb7103a0818850a039c67ff666a31ce49a8d516f`を検査する。別ROMを同じ期待値で判定しない。
- ROMは`ROM-SUB ROM-LOAD-ONE`で読み、SUB-MEMORY-INIT後に実ROM命令を実行する。実MAIN ROMは使わず、MAINはHALTまたは自作のPPI制御設定だけを実行する。
- 各caseは250000 scheduler命令境界まで。SUBの初期命令に続くPC/register状態とPPI read/writeの先頭部分をprivate logへ出す。ROM bytes・逆アセンブリを出力しない。
- SUB F8/FA/FBには専用の診断wrapperを付ける。最初のアクセスがあればport・方向・書込値・handler時PC・CYCLESを記録し、−7795をthrowする。未実装readへ正常statusとしてFFを返さない。
- 読み込んだROM buffer全2048byteと実行前copyを比較し、file SHA256も実行前後で一致することを確認する。ROMの書換え・patch・MAMEのROM_FILLは行わない。
- private詳細は`.work/sub-rom-boundary/initial-waits.log`だけへ保存する。ROMやログをGitへ加えない。ROMと`.work`がignore対象であることも確認した。

runnerは指定SigmaのSHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`とversion0.15.3を検査し、native exit0に加えてForth完了行を必須とする。初期待ち3caseと人工FDC trapのself-testを合わせ68 checksが成功した。リポジトリ直下と`tests`からrunnerを実行し、ROM SHA256不変も確認した。

## 観測値

全caseはROM、SUB map、CPU初期化、scheduler、PPI linkを同じ条件にし、MAINの自作プログラムだけを変更した。MAIN制御値は実OUT FFで設定する。

| MAIN条件 | 配送されたMAIN C上位→SUB下位 | 最終SUB PC | SUB累積T | SUB PPI read/write | F8/FA/FB到達 |
| --- | --- | --- | --- | --- | --- |
| MAIN HALT、PPIはcold9BH | 0FH（送信側未駆動FFの上位） | 00B5H | 698894 | 18876 / 1 | なし |
| MAINが91Hを設定してHALT | 00H | 00D2H | 678053 | 16115 / 1 | なし |
| MAINが83Hを設定してHALT | 00H | 00D2H | 678053 | 16115 / 1 | なし |

SUBは全caseで自らPPI91Hを設定し、以後はPPIを繰り返し読んでいた。IM0、IFF1=0、IFF2=0、HALTED=0、IRQ ACK回数0。FDC IRQ sourceは未接続でINT開始/終了はNEVERだった。CPU/scheduler/originの実行中guardは全case終了後0。

9BH→91Hの比較で、未駆動CのFと駆動Cの0に応じて待機PCと実行数が変わったことは実測である。MAIN91HはPA入力/PB出力、SUB91Hも同じで、A↔Bの交差により送受信方向が整合する。83HはPA出力/PB入力なので、SUB91Hとのdata通信方向は整合しない。83HはC初期値の切分け条件としてだけ使った。

これらのharnessはhost commandを送っていない。観測範囲では「初期PIO条件により待ち位置が変わり、PPIまで実行された」と言えるが、待ちの正確なprotocol意味やcommand受理、FDCを使う処理への進行は未確定。FDC未到達の原因をFDC未実装と断定しない。IRQ ACK0も、実ROM割込み経路の成功または不具合を示す根拠ではない。

## 次のhost command調査の参照元

固定[MAME pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)のport C flag定義とcommand一覧を参照する。加えて次の公開実装を確認した。

- 正式repository：[MinatsuT/RPi_PC-80S31](https://github.com/MinatsuT/RPi_PC-80S31)、固定revision `0751dd0fc5b127bbce6d2a06c5a03a8e4fe969c3`。
- 確認したAPI：[pc80s31.c](https://github.com/MinatsuT/RPi_PC-80S31/blob/0751dd0fc5b127bbce6d2a06c5a03a8e4fe969c3/pc80s31.c)の`send_dat`、`receive_dat`、`read_cmd`、GPIOのDAV/RFD/DAC/ATN対応。作者表記はMinatsu、source headerの日付は7-Apr-2021。
- [LICENSE](https://github.com/MinatsuT/RPi_PC-80S31/blob/0751dd0fc5b127bbce6d2a06c5a03a8e4fe969c3/LICENSE)はApache-2.0。コード・コメントの転載や移植はしていない。今段階は公開protocolの事実参照であり、当該実装のCPU/FDCを取り込むものではない。

公開APIではATNによるcommand開始、RFD/DAV/DACによるdata handshakeを扱うが、これはRaspberry Piによる代替FDD側の実装。手元ROMが同じ細部・解除順で動くと決めず、private I/O traceで実際の受理条件を確認してから人工MAIN senderを構成する。初期tri FFをready/ackとして誤認しない条件も必要となる。

## 2624：人工hostからcommand0転送

```powershell
./scripts/test-sub-rom-boundary.ps1 -CommandProbe
```

`tests/disk/sub-rom-command-local.fs`を実行し、private I/O変更traceを`.work/sub-rom-boundary/command-boundary.log`へ保存する。ROM bytesや逆アセンブリは含めない。初期待ちrunnerと同じROM/Sigma固定値を確認し、ROM buffer全2048byteとfile SHA256不変も検査する。46 checks、0 failuresで、repository直下・`tests`からのrunner実行が成功した。

人工MAIN91Hの手順と根拠は次の通り。

1. peer下位3bitが0になるまで待つ。cold9BHの未駆動FをRFD/DACと誤認せず、実SUBのmode91H出力を観測するための初期barrier。
2. MAIN C7のATNを上げ、peer C1のRFDを待つ。flag対応は固定MAMEと公開RPi API、実際のRFD立上りはprivate I/O traceで確認した。
3. RFD確認後にATNを下げ、PBへcommand0の1byteを出し、C4のDAVを上げる。
4. peer C2のDACを待ってDAVを下げ、DACが下がるまで待つ。これを完了して人工MAINはHALTする。

ATN解除の細かい位置まで公開RPi APIが実ROMとの一致を保証するものではない。ATNを保持した試行では受信後にRFDが再度立ち、終了DAC解除へ進まなかった。RFD確認後にATNを解除する上記条件では、実ROMのPA読出しとRFD/DAC解除、続くF8到達を確認した。これは観測に基づいて採用したsender条件で、ROM内部で分岐した理由を断定しない。

testは全stageをassertし、SUBがPAから0をちょうど1回読み、SUBの制御書込みがmode91H→RFD set→RFD clear→DAC set→DAC clearとなることを確認する。MAIN側もdata writeが1回、DAC解除観測がFDCアクセスより前、HALT完了済みであることを確認した。**F8へ到達するまでの転送は1byteで足りた**という結果であり、その後のcommand0の正常完了・追加parameter不要を検証したという意味ではない。

| 境界の診断項目 | 観測値 |
| --- | --- |
| 最初の未実装I/O | OUT F8H、full port 05F8H |
| 書込値 | 05H |
| handler時SUB PC | 00FBH |
| SUB port開始T | 1037T（SUB 4MHzで259250ns） |
| 成功済みscheduler step | 226 |
| SUB PPI read / write | 7 / 5 |
| SUB IM / IFF1 / IFF2 / HALTED | 0 / 0 / 0 / 0 |
| IRQ ACK | 0。sourceは未接続 |
| CPU / scheduler / source-origin guard | すべて0へ解除 |

固定MAMEのF8 writeはmotor control。診断wrapperはここで−7795をthrowし、その書込みを成功扱いせず、先のFDC readへFFを返すこともない。CPUはhandler時の部分命令状態を保存しているので、そのまま継続する成功手順は提供しない。復旧・再試験はfresh machine resetから行う。

この結果から、未改変ROMの初期化入口以後を確認するには少なくとも未実装のFDC motor/control側の接続が必要と分かる。FA/FBのμPD765アクセスやTC readへ到達したとはしていない。FDC control未実装のまま、親2431のboot通信・IRQ検証を完了にしない。

タスク依存ではFDC実装を、実SUB ROMのFDC境界以後の検証より先に置く必要がある。FDC側が8255親の全完了を待ち、その親が実ROM/FDC通信完了を含む構成は循環するため、PPI人工検証済み部分とFDC依存の実ROM検証を分ける案をメインへ報告した。ここではtqueを変更していない。ROM byte/opcode断片を共有文書へ転載せず、実ROMbootやIRQ成功も主張しない。

## 2834–2836：実FDC接続後のSUB ROM初期化

```powershell
./scripts/test-sub-rom-boundary.ps1 -CommandProbe
```

command0診断harnessでF8をtrapせず、`src/fdc-board.fs`のF8 motor/TC adapter、`src/fdc-sub.fs`のFA/FB adapter、seek・sense初期化済みFDCへ接続した。3000000 scheduler境界まで実SUBを実行し、10,000 stepごとのPC/register/cycle/PPI状態とFA/FBアクセスをprivate logへ記録する。drive0のRECALIBRATE→SEEK 10→RECALIBRATE、drive1のRECALIBRATE→SEEK 10→RECALIBRATEへ順に人工時刻を与え、各completion後に100000 steps実行する。各段階でI/O trace ringをclearして該当区間を個別に検査する。固定Sigma 0.15.3でcommand probeは170 checks、初期待ちrunnerは68 checks、ともに失敗0。ROM SHA256とharness内ROM buffer全byteの不変を確認した。詳細ログは `.work/sub-rom-boundary/command-boundary.log` にのみ置き、Gitには含めない。

人工MAINがcommand0を1byte送り、SUBがPAから1byte読むhandshakeは完了してMAINがHALTした。10,000 stepごとのsampleではSUB PCが699–702を反復し、HLはstep 10,000の64606からstep 2,750,000の8へ減少した。snapshotのPPI pinsはFF/FF/FF、mailbox Cはmask 15/value 0で、追加PPI read/writeは発生しない。これは観測上のregister・I/O変化であり、ROM内処理の目的までは特定していない。

step 2,750,151の初FDCアクセスはSUBのIN、full port 03FAH（FA status alias）、handler PC 02AAH、6,817,175Tだった。最初のMSR readは80H。その後、ROMはSPECIFY (`03 DA 19`) を送り、RECALIBRATE (`07 00`) を開始した。3,000,000 step時点でFDC phase=command、active command=0、drive busy mask=1、pending IRQ=0、MSR=81H、TC low・TC eventなし、motor latch=3、SUB PC=462、HALTED=1、IFF1/2=1。FA/FBの10アクセスはすべてadapterに処理され、ROM bufferとROMファイルのSHA256は不変だった。

この時点を記録した後、harnessがSUBの現在cycleをnsへ換算して`FDC-SEEK-COMPLETE!`を直接呼ぶ。これはIRQ/SIS経路用の人工completion時刻であり、自動timerや物理driveのseek時間ではない。completion直後はIRQ pending=1・line=1となり、SUBのINT rangeが設定された。追加100,000 scheduler stepsのtraceでは、ROMがSENSE INTERRUPT STATUS (`08`) を発行し、result phase (`D0H`) からST0=`20H`、PCN=`00H`を読み、command-readyへ戻った。その後ROMはSEEK (`0F 00 0A`) を開始した。

#2843ではこのcylinder 10 SEEKも人工completionした。ROMは再度SENSE INTERRUPT STATUS (`08`) を発行し、ST0=`20H`・PCN=`0AH`を読み切った後、RECALIBRATE (`07 00`) を始めた。

#2844ではtrack-zero RECALIBRATEも人工completionした。ROMはSIS (`08`) からST0=`20H`・PCN=`00H`を読み切って、RECALIBRATE (`07 01`) をdrive 1へ発行した。

#2845ではdrive 1のRECALIBRATEを人工completionした。ROMはSIS (`08`) からST0=`21H`・PCN=`00H`を読み切り、SEEK (`0F 01 0A`) でdrive 1をcylinder 10へ動かし始めた。

#2846ではdrive 1/cylinder 10のSEEKも人工completionした。ROMはSIS (`08`) からST0=`21H`・PCN=`0AH`を読み切り、再びRECALIBRATE (`07 01`) を発行した。終端はdrive busy mask=2、pending IRQ=0、IRQ line=0、SUB PC=462/HALTED=1/IFF1/2=1。五回のSIS result drainを確認したが、READ/WRITE commandにはまだ到達していない。

以上で実FDC-SUB port、人工completion条件下の五度のIRQ→SIS経路と次動作を確認した。自動seek completion timer、実ディスク動作、実ROM boot完了、実機と同じ時間でのIRQ応答は未確認である。ROM本体、逆アセンブル、private logはGitへ含めない。
