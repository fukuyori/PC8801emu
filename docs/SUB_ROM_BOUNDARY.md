# 未改変SUB ROM：初期待ちの診断

2623の結果。手元の標準PC80S31 `disk.rom`を既存の厳密サイズloaderと[標準SUB map](SUB_MEMORY.md)へread-onlyで接続し、MAIN側のPPI初期条件を比較した。ここでFDC到達・boot通信・割込み応答の成功は確認していない。2624の根拠付きhost command検証を後続へ残す。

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

FDCアクセスが実測できた時点では、診断wrapperで停止して未実装境界として報告する。そこで初めてFDC依存がboot通信やIRQ確認を妨げるかを判断する。現時点で親2431やboot/IRQ項目を完了にせず、ROM byte/opcode断片は共有文書へ載せない。
