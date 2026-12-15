# PPI人工protocol：通信イベント・待ち・停止・reset

2430の検証記録。`tests/disk/ppi-protocol.fs`は自作Z80プログラムを両CPUの人工RAMへ置き、[PPI port接続](DISK_PPI_IO.md)と既存schedulerを通して1024回の往復通信を実行する。runtimeの追加・変更は不要だった。実ディスクROMのコマンドprotocolや実機のREADY/ACK信号定義を移植したものではない。

## 4相handshake

両側ともmode91H：A入力、B出力、C上位出力、下位入力。以下のREADY/ACKはこの試験だけのsoftware上の名称。

| 段階 | MAIN | SUB |
| --- | --- | --- |
| request | PBへ1byte、BSRで自C4を1 | 相手C4→自C0が1になるまでIN FEでspin |
| response | 相手C5→自C1が1になるまでspin | PAをRAMへ保存、XOR A5Hした値をPBへ出力、BSRで自C5を1 |
| consume | PAの応答をRAMへ保存、自C4を0 | 自C0が0になるまでspin |
| release | 自C1が0になるまでspin | 自C5を0、次のrequestへ |

MAINの送信は4round×256byte。byteは`(index AND FFH) XOR (4 - (index >> 8))`とし、各roundが異なる並びになる。SUBの受信全1024byteとMAINのXOR応答全1024byteを独立の期待式と比較する。単に最終counterだけを確認せず、欠落・古い応答・順序違いを検出する。各CPUの保存先は別RAMの8000H〜83FFHで、前後guardも確認する。このfixtureはCPU-INITのflat64KiB RAMを使い、標準SUBのROM/RAM map検証は別範囲とする。

CPUはLD/OUT/IN/AND/JR/DJNZ等の実命令を実行する。成功時は両CPUがHALTし、SUB reply回数1024、最後のREADY/ACKが0、queueが空であることを確認する。完了まで最大300000 scheduler stepに制限し、進捗のないspinを成功扱いしない。

## 配送ログと非干渉確認

検証時だけ、OUT handlerの後でpending PPIイベントのxtを薄い計測callbackへ置き換える。元の配送callbackを同じoccurrence/payloadで実行し、time/class/device/serial/payloadのqueue keyやCPU Tを変更しない。これはtest側の計測であり、新しいruntime scheduler機能ではない。

ログは固定8192件、各4cells：発生ns、適用ns、immutable payload、event ID。各完走runで6150件となる。内訳は両CPUのmode設定3件ずつと、1024往復×6通知。全件の発生時刻順、同時刻source順とserial順、適用時刻が発生より前でないことを確認する。最低3件の複数保留と実際の遅配が生じたこともassertする。

計測なし・計測ありのrunを同じ条件で実行し、両CPUの全context（累積時刻を含む）と両1024byte結果が完全一致することを確認した。計測で命令の待ちや実行順を変えて結果を合わせることはしない。

## 実行結果

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-protocol.fs
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`で76084 checks、0 failures。リポジトリ直下と`tests`から実行した。

| 条件 | 完走runごとの通知数 | Cのpoll数 | 最大保留 | 最大配送遅れ |
| --- | --- | --- | --- | --- |
| 通常 | 6150 | 16021 | 6 | 1002ns |
| 全OUTにMAIN17T/SUB11Tの追加WAIT | 6150 | 15053 | 6 | 3750ns |
| 同WAIT＋37回目replyで停止・続行 | 6150 | 15053 | 6 | 3750ns |
| 同WAIT＋中途reset後の最初から再実行 | 6150 | 15053 | 6 | 3750ns |
| 同WAIT＋配送例外後resetして再実行 | 6150 | 15053 | 6 | 3750ns |

WAITは明示した追加TとしてOUT handlerでCPU CYCLESへ加える。spinはゲストIN/JR命令の反復であり、ホストsleepではない。poll数や遅れはこの人工プログラム・指定WAIT・命令単位schedulerの実測で、一般的な最大値や実機の通信速度保証ではない。

停止試験はSUBの37回目PB writeの直後にSCHED-STOPを要求する。現在のOUTを完了し、response通知がqueueに残り、MAINの37byte目が未読のCCのまま停止する。停止中のSCHED-RUNで追加CPU stepやqueue変化がないことを確認し、CONTINUE後の完走結果とCPU時刻は停止なしrunと一致する。

中途resetも同じ位置で止め、pendingがある状態からSCHED-RESETで両CPU/PPI/link/RAMを再構築する。古い通知を清掃し、event IDを再利用せず、保存領域を初期CCへ戻して最初から完走する。reset後の全配送IDが旧runより新しいことも確認する。

例外試験は初期mode通知batchの3件目の配送前にtest callbackから−7796をthrowする。取出し済み失敗イベントを成功countへ含めず、後続3件が保留され、CPU/scheduler/origin guardが解除される。その場で続きを実行して失敗を隠さず、machine resetで古いbatchを消し、改めて完走する。

## 精度と次の実ROM境界

命令単位schedulerのため、実行済みINを後から先行timestampのOUTに合わせて修正しない。4相protocolは必要な状態が届くまで実INでpollすることで進むが、これを全バス順序の厳密再現や実ROM通信の互換性証明とはしない。人工protocolはFDC、割込み、disk timing、実ディスクを使わない。

2430調査時点のsourceにはFDC chip runtimeとSUB F8/FA/FB handlerがない。固定MAMEの標準[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)ではF8がTC読出し/motor書込み、FA/FBがμPD765、FC〜FFがPPIに対応する。コンテナ解析・PPI人工通信が成功しても、このFDC境界を越えてROM bootできたとはしない。

後続2431は、既存の私有ROM読込とSUB memoryを使う前に範囲を「FDC等の未実装I/Oへ到達した記録」に限定する案。test側のSUB wrapperが最初のF8/FA/FBアクセスでport・方向・書込byte・handler時PC・CYCLESを保存し、専用診断例外で停止する。未実装readへFFを返して正常statusと扱わない。CPU callback時の部分命令状態は保存して診断し、続行はfresh resetから行う。

この段階では実ROMを読まず、ROMの最初のFDCアクセス順も未確認。ROMがその前にPPI待ち等へ入る可能性を残し、上限付き実行・待ち状態のログを用意してから確認する。実ROMの改変やハックを先に加えない。
