# MAINのYM2203 I/O接続

`src/audio/opn-main.fs` は標準PC-8801mkIISRの44/45 portを既存OPN busへ接続する独自MIT glue。配線の事実は固定MAME `922fe7634458e210f17941c021cf597fa391323e` の[pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L1432)と[ctrl.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/msx/ctrl/ctrl.h#L48)、[joystick.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/msx/ctrl/joystick.cpp#L13)を参照した。対象はBSD-3-Clause、copyright-holderは本体Angelo Salese、controller側Wilbert Pol。外部コード/コメントは取り込まず、新しい借用・登録・guard APIを構成した。

| port | OUT | IN |
| --- | --- | --- |
| 44 | address選択、2D/2E/2F prescale metadata | BUSYと明示注入status flags |
| 45 | 選択registerのdata | 選択SSG register。FM領域は0 |

MAINの下位8bit decodeだけを登録し、SUB側や他のMAIN portは変更しない。timer進行/IRQ、SSG音声、native FM周期の駆動は後続。status flagsの初期0は実timer完成を意味せず、IRQをINT4へ接続したものでもない。

## APIと時刻

`PC88-OPN-MAIN` vocabularyを使用する。

| API | スタックと契約 |
| --- | --- |
| `MAIN-OPN-ATTACH` | `( opn -- )` callerが初期化済みのOPNを借用し、MAIN44/45へ接続 |
| `MAIN-OPN@` | `( -- opn )` 現在の借用ctxを検査して返す |
| `MAIN-OPN-NOW` | `( -- chipclock )` MAINを選択してI/O開始時点のCYCLESを返す |
| `MAIN-OPN-WARM-RESET` | `( -- )` 現在のborrowed ctxへ表現済warm resetを行う |
| `MAIN-OPN-PORTS-RESET` | `( -- )` glueのborrow/input provider/pin observerを初期化。chip自体は初期化しない |

標準mkIISRのMAINとYM2203は同じ3,993,600Hzなので、MAIN CYCLESをそのままchipclockとする。prescale切替は入力clockを変えず、BUSY長とnative divider metadataを変える。別CPU clockの機種へこの1:1変換をそのまま適用しない。

CPUのPORT-IN/OUTはI/O cycle開始時にhandlerを呼び、その後4Tを加算する。DB/D3では待ち無しで命令先頭から7Tの時点になる。IO-CYCLEはmemory-mapped I/O用なので使わない。SUB実行中のMAIN port操作・attach・glue reset・warm resetは変更前に-8803で拒否する。idleでSUBが選択されていた場合はMAINを選択してから時刻を取得する。

ATTACHはOPNをcold初期化しない。PA/PB callbackを標準MAIN配線へ再bindするが、address、prescale、NOW、BUSY、SSG/FM状態や外部pinを初期化しない。IO-RESET後に再attachしてもchip時刻とphaseを保持する。MAIN-IO-ATTACHによるCPU dispatcherの接続も別途必要。

```forth
FM-A FM-RESET
FM-A OPN-A OPN-INIT
MAIN-IO-ATTACH
OPN-A MAIN-OPN-ATTACH
```

FM-A/OPN-Aはcallerが `/FM` / `/OPN` bytesを確保した領域。global callbackはMAINの1device用で、複数の同時MAIN deviceを独立に配線するAPIではない。別OPN/FMへの低水準bus APIは独立して使用できる。

## controller入力とPB出力

`MAIN-OPN-EXTERNAL-IN ( chipclock -- rawbyte )` はhostが置換できるDEFER。初期値FFで、実deviceを接続していない。MAME ctrl.hもdevice無しではFFを返し、標準joystickの上下左右・buttonsはactive-low入力である。PAは `(raw AND 0FH) OR F0H`、PBは `((raw >> 4) AND 03H) OR FCH` に分割する。readはOPNのreg7がinput方向のときだけproviderへ到達し、output方向ではraw latchを読む。

PBのoutput-mode書込みはbits0/1をpin6/pin7として `MAIN-OPN-PINS-OUT ( pin6 pin7 chipclock -- )` へ0/1で渡す。初期observerは無操作。PA outputは未接続で無操作。pairとして通知し、実mouse/joystickの内部状態や個々のpin edgeはこのglueで作らない。後続backendで個別pinを扱う場合、MAMEのpin6→pin7順と同じ時刻を踏まえる。

pin6/7の架空の初期software latchは持たない。外部device未接続ならinput providerはFFで、cold/warm resetや方向変更、ATTACHだけではpin output callbackを呼ばない。診断observerが最後に記録した値はそのまま残り、それを電気的な駆動/Hi-Zのモデルとみなさない。MAIN-OPN-PORTS-RESETもglueだけをresetし、既存chipのaddress/direction/pinをresetする操作ではない。

## 失敗・resetの扱い

nullやzero未初期化OPNはOPN-CHECKでattach前に拒否する。過去chipclockは4種類のbus経路すべてで拒否し、OPN/FMは変更しない。providerはread-onlyで、input callbackがthrowした場合NOWはcommitしない。PB output observerがthrowした場合は、latch/BUSY/NOWは既にcommitされておりrollbackしない。例外はCPU-RUNへ伝わり、CPU側の進行状態は既存CPU契約で保存する。

warm resetは [OPN_IO.md](OPN_IO.md) の表現済範囲であり、address/prescale/NOW/host BUSY/callback/binding/EG counterを保持してregs/direction/history等をresetする。CPU-INIT等でCYCLESを0に戻すmachine resetは別で、callerがFM/OPNをcold初期化しcallbackとportを再attachする。ここで自動的にchip時刻を巻き戻さない。SAVESYS起動時もborrowed ctxとcallbacksを再構築する。

## 検証

```text
<Sigma実行ファイル> tests/audio/opn-main.fs
<Sigma実行ファイル> tests/audio/opn-io.fs
python scripts/check-opn-bus.py --sigma <Sigma実行ファイル>
```

固定Sigma 0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` でMAIN864件が成功。全raw controller byteとhigh port byte、PB pin分割、PA無出力、実DB/D3の7/18/29T、BUSY192/64 clocksの境界、実IN45のprovider時刻、warm/reattach、4経路のpast拒否、callback例外commit、SUB全context/RAM、他OPN/FM不変、machine resetを含む。音声波形、実timer/IRQ、実controller deviceを検証したものではない。
