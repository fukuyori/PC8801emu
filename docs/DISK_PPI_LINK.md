# ディスクPPI接続：参照仕様と初版adapter方針

これは2429の事前設計、2604の成果物。接続runtimeはまだ実装していない。以下の「採用」はメインで決定した方針、「API案」は後続実装の候補を表す。8255 coreのmode0/1/2検証は[PPI.md](PPI.md)、CPU時刻は[TIME.md](TIME.md)、配送は[NOTIFICATIONS.md](NOTIFICATIONS.md)を参照する。

## 調査対象と出典

| 対象 | 固定した版・確認箇所 | 著作権・ライセンス |
| --- | --- | --- |
| MAME | `922fe7634458e210f17941c021cf597fa391323e`、[pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)の`main_io`、[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)の`host_map` / `fdc_io` / `device_add_mconfig` / `latch_r` / `latch_w` | pc8801: Angelo Salese、pc80s31k: Angelo Salese / Olivier Galibert、BSD-3-Clause |
| MAME 8255 | 同版[i8255.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8255.cpp)の`set_mode` / `output_pc`とcallback初期値 | Curt Coder、BSD-3-Clause |
| QUASI88 local | 許可済み`D:/home/source/c/quasi88`、実測HEAD `19898729564def241def40c663c4d78759dad203`、[pio.c](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/pio.c) / `pio.h` / `pc88main.c` / `pc88sub.c` | root LICENSE.txt: ©1998–2018 Showzoh Fukunaga, Raphaël Zumer、BSD-3-Clause |

QUASI88の上記ファイルとLICENSEにlocal変更はなかった。以前の別参照版`b74475c0...`はこのlocal repositoryに存在しないため、同一版として扱わない。この文書は動作・接続関係を比較して記録し、参照コード・コメントの転載や逐語翻訳は行わない。後続コードは事実に基づく独自Forthとして作成する方針で、参照コードを移植する場合はあらためてBSD表示と変更記録を残す。

## 採用する6本のmailbox

初版は固定MAMEの標準PC80S31接続を採用する。MAIN/SUBともI/Oのlow8bit FC〜FFを、それぞれA/B/C/controlへ割り当てる。

| MAME latch番号 | source callback | destination read | 保存・読出し |
| --- | --- | --- | --- |
| 0 | SUB B | MAIN A | 8bit |
| 1 | MAIN A | SUB B | 8bit |
| 2 | SUB A | MAIN B | 8bit |
| 3 | MAIN B | SUB A | 8bit |
| 4 | SUB C上位 | MAIN C下位 | source byteを4bit右shift、読出しは0FH mask |
| 5 | MAIN C上位 | SUB C下位 | source byteを4bit右shift、読出しは0FH mask |

「6本」はA/B/Cの各方向を別々に保持する6個の送信mailboxを意味する。同じ1個のdata latchを両CPUが上書きする構成ではない。C下位→相手C上位は追加しない。Cの受信byte上位は0とする。

QUASI88もA/Bは相手側の逆portを読む。一方Cは上下両nibbleを交換し、C下位→相手上位も扱う。PIOのmode設定処理はmode0を前提としており、mode1/2の一般8255代用にはしない。CPU切替・一定期間のSUB起動などQUASI88の実行制御も、既存の2CPU schedulerへ持ち込まない。

この違いから実回路の逆C配線を断定しない。初版はMAME標準動作との比較範囲を優先する。Cの逆方向・ATN逆伝送・実基板の電気的接続は未確認である。

## 送信値と未駆動・競合

標準mode0のsource値は、出力方向なら出力latch、入力方向ならFFの接続方針とする。これはMAMEのA/B入力方向に対するtri-state callbackの既定FF、およびC入力nibbleに対する既定FFと合う。MAME `output_pc`の作業値が最初0でも、入力nibbleにはその後FFを加える。受信C上位0は`latch_r`のmaskによる別の処理で、送信callbackが常に0という意味ではない。

当方coreのobserver `(value driven-mask port ppi --)` は既に未駆動bitをFFにして返す。標準mode0ではこのvalueを8bitとして保存し、Cだけ右shiftする。maskも診断情報として記録し、`mask=0`を「0を駆動」と混同しない。受信時に最新source latchを直接読むことはせず、配送済みのmailboxだけを読む。

これはMAMEに合わせた方向別mailboxで、物理netの電圧解決ではない。双方がoutputでも、自分のCPU readは自分のlatch、相手のinput readは相手宛てmailboxを使う。異なる値を同時駆動した電気的競合へAND/OR/片側優先などを創作しない。mode/directionと送信maskは診断できるよう保持する。実際のpullup抵抗値・衝突時電圧は未測定。

## core pinを変更しないread adapter

MAMEのこの接続は`in_pa/pb/pc_callback`からmailboxを読む方式で、`pc2_w` / `pc4_w` / `pc6_w`へのhandshake配線はない。したがって配送時に当方の`PPI-INPUT!`を呼んではならない。特に受信C上位0をpinへ書くと、coreではSTB/ACK lowとして入力捕捉・mode2 A駆動が起き、参照元と異なる機能になる。

採用するCPU readの合成は次の通り。

| 読出し | 戻り値・副作用 |
| --- | --- |
| mode0 A/B input | 配送済み受信mailbox |
| mode0 A/B output | coreの出力latch |
| mode1 A/B、mode2 A | `PPI-READ`。入力latchの消費等はcore既存契約 |
| C | core `PPI-READ`のうち、freeかつinputのbitだけ受信mailboxへ置換 |
| control | coreのcontrol readback |

Cの置換maskは`PPI-PC-FREE-MASK AND NOT(PPI-DRIVE-MASK(C)) AND FFH`。それ以外のbitはcore値を保ち、IBF/OBF/INTE/INTRと出力bitをmailboxで上書きしない。coreの`PPI-INPUT@`は診断用の元pin値であり、adapterが返すmailbox入力と区別する。標準接続のSTB/ACK pinはcold INITのFFを保ち、mailbox配送では変えない。

mode1/2 coreの単体機能を、ディスク側へ完全配線したとはしない。MAMEの非標準mode1/2 callback表現と当方`PPI-DRIVE@`の表現にも差があるため、このadapterによる互換性の対象は標準mode0通信。mode1/2でのread/statusは上記core契約で決定的に返すが、実ROMや実機でのmode1/2ディスク通信を保証しない。

## 通知と時刻

source側のwrite/readがcore通知を起こすと、observerはvalue/mask/side/portを**その時点で値として**snapshotし、CPU通知イベントを登録する。後で変わるcore bufferや再利用scratchへのpointerをpayloadへ渡さない。受信mailboxの更新はCPU実行中に即時適用せず、既存schedulerの配送境界まで保留する。

MAINは`CYCLES @ MAIN-HZ T>NS`、SUBは`CYCLES @ SUB-HZ T>NS`。元はCPU port handlerの開始markerで、命令終了Tやmemory-mapped用`IO-CYCLE`へ置き換えない。`SCHED-NOTIFY`ならclass=1、device=MAIN:0/SUB:1を維持できる。両CPUの命令終了時刻の最小値`SCHED-NOW`が発生時刻へ到達すると配送する。同時刻順はclass/device/serial、同じsourceのmode通知はA→B→Cの登録順。

配送callbackは6mailboxの該当値だけを変更し、peer PPIを呼ばない。したがってsource observer実行中のpeer更新、peerからsourceへの同context再入、mailbox配送による循環通知は生じない。mode1/2 readのcore副作用がsource observerを呼ぶ場合は、現在のCPU read wrapperのoriginを使う。

将来配送から派生通知を作る場合、CYCLESや現在選択CPUから発生元を作り直さず、元イベントの時刻・class・deviceを引き継いで同keyの後続serialへ置く。SUB(device1)の配送からMAIN(device0)へ変更すると、同時刻の逆順追加として既存schedulerに拒否される。現設計の配送は派生通知を作らない。

命令単位schedulerの制限は残る。MAINのIN marker7T=1752nsを先に実行し、その後SUBのOUT marker7T=1750nsを実行した場合、MAINのread結果は修正できない。通知は2750nsの共通到達境界で適用される。発生時刻と適用時刻を区別して記録し、厳密な全バス順序・実機タイミング一致としない。

## API案・所有権・失敗

以下は後続実装へ渡すAPI案で、まだ存在しないword。

| 候補API | 契約案 |
| --- | --- |
| `/DISK-PPI-LINK` | caller-owned link領域。借用MAIN/SUB PPI、6mailbox、診断mask、observer origin、ready/世代等 |
| `DISK-PPI-LINK-INIT ( main-ppi sub-ppi link -- )` | CPU・scheduler停止中のcold構築。両PPIは先にINIT済み、異なる有効領域。初期mailboxを現在のmode0 drive値から構築し、core pinは変更しない |
| `DISK-PPI-READ ( reg cycles source-cpu link -- byte )` | sourceがMAIN/SUBか検査し、observer用originを設定して上記read adapterを実行。例外でもorigin guard解除 |
| `DISK-PPI-WRITE ( byte reg cycles source-cpu link -- )` | 同じorigin契約でcore write。D7 mode設定・BSRはcoreへ委譲 |
| `DISK-PPI-ATTACH ( link -- )` | 単一マシンのMAIN/SUB各FC〜FF IN/OUTを登録し、2PPIのobserverをlink専用に設定。chip・CPU時刻・mailboxはresetしない |
| mailbox診断getter | 配送済み値/mask・発生/適用時刻を読み、core pinとは区別する |

MAIN/SUB handlerはそれぞれ`port AND FFH - FCH`でregを得て、呼出し時のCYCLESと正しいsource CPUを渡す。CPU実行中に別CPUを発生元として指定する操作を先に拒否する。readもmode1/2なら通知し得るのでwriteと同じorigin管理を必要とする。core observerはlinkが独占し、直接のcore mutator呼出しでorigin契約を迂回しない。単一のMAIN/SUB I/O登録先を使うため、同時に複数マシンをbindするAPIとはしない。

payloadの具体案は19bitの1cell packとする。bit0=source side（MAIN0/SUB1）、bit2:1=port（A0/B1/C2、3は不正）、bit10:3=value、bit18:11=mask、上位bitは0。callbackが値としてdecodeするので、再利用bufferやmalloc pointerを参照しない。現イベントqueue128件が保留数の上限になる。linkは1台分の現在bindへ固定し、payloadが別linkへ誤適用されない寿命契約を設ける。全byte/mask、side/portと不正reserved bitを人工試験する。

queue満杯やserial枯渇でobserverが失敗した場合、CPU書込やcoreのread消費は既にcommit済みである。同じmode操作から先行通知だけが登録済みの場合もあり、全体rollbackを保証しない。元例外でschedulerを停止させ、通知を捨てて続けたり成功としたりしない。復旧はmachine resetまたは停止中に保留通知を安全に清掃して全mailboxを再同期する手順を後続実装で用意する。coreを二重writeして自動再試行することはしない。

linkと両PPIは保留イベントより長く生存させる。初版は単一bindとし、別linkへのrebindはqueue清掃済みmachine reset内だけに限定する。同一linkへのI/O再attachは許可する。`SCHED-STOP`は保留通知を保持し、CONTINUE後も同じ値と発生順で配送する。machine resetは`SCHED-RESET`で先にqueueを清掃し、両CPU/PPI・link baseline・I/O handlerを再構築する。IO-RESETだけならlink/PPI/mailboxを保持して再attachする。standaloneのSCHED-INITはqueueを消さないため、古いlinkを破棄できる根拠にしない。

## 後続の人工試験

- 両方向A/Bの全byte、C上位各bit→相手下位と逆Cを転送しないこと、標準mode設定・BSR・reset。
- input方向のFF、output latch0/byte、方向変更・未駆動mask、双方outputでも勝手な電気的AND/ORを行わないこと。
- C free inputだけの合成、IBF/OBF/INTE/INTRとcore STB/ACK pinの不変、mode1/2入力latch消費の既存契約。
- real Z80 IN/OUTのMAIN/SUB CYCLES marker、高位port bit、時刻0・同時刻・遅配・WAIT・先行INの限界。
- immutable payload、複数保留、queue満杯・callback例外、停止/続行、reset後の古い通知不在、2CPU context/RAM非混在。

この調査では新runtime・実ROM通信・ディスク起動を実行していない。資料差と標準mode0 adapterの採用方針を確定した段階である。
