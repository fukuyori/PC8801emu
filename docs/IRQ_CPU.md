# 本体IRQとZ80の結線

`src/irq-cpu.fs`の`PC88-IRQ-CPU`は[IRQ状態](IRQ.md)をメインCPUとE4/E6へ接続する。新しい結線コードはMIT。IRQモデルのMAME由来部分の条件は元モジュールに保持する。

| API | 契約 |
| --- | --- |
| `MAIN-IRQ` | 本体用のIRQ context |
| `MAIN-IRQ-INIT ( -- )` | IRQ状態を初期化し、CPU hook・ポートを接続。CPU/RAMは初期化しない |
| `MAIN-IRQ-ATTACH ( -- )` | controller状態を保持して再接続 |
| `MAIN-IRQ-EVENT ( source -- )` | 低3sourceのedgeを発生させ、CPUのINT線を再評価 |
| `MAIN-IRQ-RAW! ( asserted source -- )` | 正規化したPIC入力を更新しINT線を再評価 |
| `MAIN-IRQ-SYNC ( -- )` | MAINを選択し、controllerのline状態をINT-SETへ反映 |
| `MAIN-IRQ-ACK ( -- byte )` | CPU hook用。controller ACK後にlineを再評価してvectorを返す |

起動・マシンリセット時は、ROM/メインメモリ・サブCPU初期化、IO-RESET、MAIN/SUB-IO-ATTACH、MAIN-IRQ-INITの順にする。CPU-INIT/POWER-ONはhookを解除するため、その後に再接続が必要。IO-RESETは登録表を消すので、その後にもMAIN-IRQ-ATTACHが必要になる。

E4/E6はMAINのOUTへ登録する。INを実装したことにはせず、現在の既定値FFHを維持する。SUBのポート表やINT応答hookは変更しない。E4は閾値・ラッチ解除、E6は低3sourceのenableとmasked pendingの反映であり、実際の処理はIRQモジュールに委ねる。

## 応答と時刻

controllerのlineが有効なら、メインCPUの現在CYCLESからNEVERまでINTを有効にする。無効ならfrom/untilともNEVERとする。機器のイベントはschedulerが配送した境界で更新し、既に実行済みのCPUを巻き戻さない。発生時刻と適用時刻の差は[通知の契約](NOTIFICATIONS.md)に従う。

CPUが実際にINTを受理したとき、INT-ACK-XTからcontrollerの選択vectorを読み、選択requestだけを解除する。返値はCPUがBUS-BYTEへ保存し、IM2のtable読出しへ使う。controller lineの再評価も同じcallbackで行う。IFFはCPUが既に解除済みで、追加のCPU実行や手動のHALT解除を行わない。EI後の1命令抑止・HALT解除・stack・RETIはZ80自身の動作を使う。

controllerに別requestが残れば、固定MAME方針のheld line/旧選択が残る。ISRがE4を書いてラッチを解除すると次のsourceを選択し、その後EI/RETIを経て次のINTを受理できる。CPU受理前にRAWを解除してlineが消えた場合は、IRQを受けずHALTを継続する。

これらの更新APIはMAIN実行中またはCPU実行外の境界で呼ぶ。SUBの実行中から直接更新すると−8803で拒否し、controllerを変更しない。SUB由来の通知はschedulerへ保留して境界から呼ぶ。CPUのINTをこの結線で管理する場合、別経路からINT-SETを直接上書きしない。

600Hz、VRTC、YM2203のイベント生成やport32のOPN maskとの接続は後続。現段階は人工イベントでの本体IRQ受理であり、BASICや実ゲームの割込動作を確認した結果ではない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/irq/controller.fs
.\.work\sigma-fixed\bin\sigma.exe tests/irq/cpu.fs
```

固定Sigma 0.15.3でcontroller565項目、結線79項目が成功した。人工RAM上でEI→HALT→IM2の19T応答、戻りPCとstack、masked pendingの有効化、競合する2つのISRによる実OUT E4・EI・RETIを確認する。RAW受理前解除、全8更新経路のcross-CPU拒否、実ACK/ISR後のSUB全context・RAM不変、hook再接続も含む。人工RAMではWAITを付けておらず、実機のバス遅延を検証したものではない。
