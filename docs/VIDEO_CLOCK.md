# VRTC・frame・点滅phaseのイベントclock

`src/video-clock.fs`の`PC88-VIDEO-CLOCK`は、[走査時刻snapshot](VIDEO_TIME.md)と[仮想イベント](NOTIFICATIONS.md)を接続する独自Forth実装（MIT）。最大1件の次回eventでVRTC立上りとframe末尾を交互に処理し、[本体IRQ](IRQ_CPU.md)のsource1と[TEXTの明示phase](TEXT.md)へ反映する。pixel描画、DMA転送、WAITは実装しない。

clock本体は設定snapshotを保持し、[再設定APIと通知pool](VIDEO_CONTROL.md)で保存VE/mask/Bの更新と走査原点の置換を行える。[VIDEO I/O](VIDEO_IO.md)のwrite observerとfuture MAIN queryはVCTL-MAIN-ATTACHで接続する。接続せずCRTCだけを書き換えた場合はclockの設定を変更しない。

## 採用した動作と根拠

固定[MAME upd3301.cpp::vrtc_update/reset_fifo_vrtc](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L214)では、外部VRTC通知はVE検査より前に出し、VE有効時だけframe末尾のcursor/属性counterを進める。VRTC立上りでstatus Eを立てる条件はVEかつME=0。固定[pc8001.cpp::vrtc_irq_w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp)はVRTC立上りを本体IRQ source1へ送る。

- VRTCの立上りIRQはVE無効時にも継続する。CRTC MEと本体IRQ E6 maskは別で、ME=1でも本体側のVRTC edgeは失わない。
- cursorのtoggle間隔BはRESET parameter1上位2bitから16/32/48/64 frame。属性のtoggleは2B frame。
- 初期phaseはcursor=FALSE、attr-hidden=FALSE。VE有効で配送したframe末尾だけblink frame数を増やし、TEXT-PHASE!へ渡す。mode2の非点滅blockがcursor phaseを無視する処理はTEXT側にある。
- VE無効でも物理frame数とVRTC edge数は増えるが、点滅counterは凍結する。

初期phase、保存VE/mask、BはSTART時に設定する。数学上の走査原点と、機器設定をいつ有効にするかは別である。実機の初期phase・波形を測定した結果とは扱わない。

## APIと所有権

| API | スタック／契約 |
|---|---|
| `VC-INIT` | `( crtc text clock -- )`。`/VIDEO-CLOCK` bytesをcallerが確保し、初期化済みCRTC/TEXTを借用。TEXTのCRTC関連先が同じであることを検査。live eventや実行中callbackが残るclockの再INITは禁止 |
| `VC-START` | `( timing clock -- )`。scheduler実行外、準備済みのVT snapshotをコピーして開始。原点は現在SCHED-NOW以降。最初のeventはframe0のVblank開始 |
| `VC-STOP` | `( clock -- )`。次eventを取消し、inactive・入力level低にする。既存IRQ pending、phase、発生記録は保持。CPU callback内は禁止、event/frame sink内は許可 |
| `VC-VRTC?` | `( now-ns clock -- flag )`。保存snapshotからその時刻の数学的VRTCを返す。queryだけでevent/IRQ/phaseを配送しない |
| `VC-MAIN-ATTACH` | `( clock -- )`。scheduler実行外でMAIN-VRTC?へ接続。既存RTC IN40がbit5へ使う。RTC自体の接続は別途必要 |
| `VC-FRAME-SINK!` | `( xt clock -- )`。frame末尾のobserver `( occurrence-ns clock -- )`を設定。0で解除。CPU callback内や自分のcallback中の差替えは禁止 |
| `VC-SHADOW!` | `( ve mask B clock -- )`。保存VE/mask/Bだけを更新。maskは0..3、Bは16/32/48/64。counter、phase、走査原点、eventを保持 |
| `VC-REBASE` | `( timing ve mask B clock -- )`。active clockの走査snapshotと保存設定を置換。frame合計、独立counter、phase、sink、世代を保持。詳細は[再設定契約](VIDEO_CONTROL.md) |

borrowed CRTC/TEXTはclock使用中に有効なまま保持する。TIMINGはSTART時にコピーするため、元VT contextを後で変更してもclockへ自動反映しない。TEXTはfont/DMA/frameを初期化済みであることが前提だが、clock自身はglyphを読まず、MODE!やDRAWも呼ばない。初期化後のSTOP→INITは可能で、INITはframe sinkも0へ戻す。

offsetは`VC>`定数で公開する。主要なものはCRTC/TEXT/TIMING、ACTIVE/EVENT/NEXT、INDEX/EDGE、LEVEL、FRAMES/VBLANKS/BLINK-FRAMES、BLINK-RATE、CURSOR-PHASE/ATTR-PHASE、CURSOR-COUNT/ATTR-COUNT、GENERATION、保存VE/MASK、LAST-AT/LAST-APPLIED、FRAME-SINK、STOP-REQUEST/BUSY。TIMINGは埋込VT context。FRAMESは配送したframe末尾数、BLINK-FRAMESはそのうちVE有効で数えた診断用合計。phaseはこの合計を新しいBで割って再計算せず、独立counterの一致判定で更新する。

## Event順序と入力query

eventはclass0（機器期限）、device3。device2の[600Hz source](CLOCK600.md)とは別で、同時刻なら2→3の順となる。frame0 Vblank→frame1先頭→frame1 Vblank→frame2先頭の順に、毎回VTの累積indexから絶対期限を求める。丸め済み周期を足さない。NEXTは次eventの発生ns、EVENTはそのIDで、active sourceのqueue予約は常に最大1件。

Vblank eventはLEVEL=TRUE、edge数を増やしてMAIN-IRQ-EVENTへIRQ-VRTCを送る。保存VEかつME=0ならCRTC status Eも付与する。frame末尾はLEVEL=FALSE、frame数と必要なphaseを更新してからframe sinkを呼ぶ。sinkは描画等の後続接続口で、今は人工observerだけを試験する。sinkからVC-STOPを呼んだ場合はSTOP-REQUESTにより次eventを登録せず戻り、勝手に再開しない。

LAST-ATは発生時刻、LAST-APPLIEDは適用時のSCHED-NOWで、命令粒度による遅れを分けて記録する。callbackからCPUを再帰実行してはならない。

VC-VRTC?は非負nowを受け付ける。inactive clockや、将来原点より前の時刻ではFALSE。activeな場合、整数nsへfloorされたevent境界と一致させるため、経過nsから次を求める。

```text
pixel = floor(((elapsed-ns + 1) × pixel-clock − 1) / 10^9)
VRTC = (pixel mod framepixels) / Htotal >= Vvisible
```

実装はelapsed+1を直接加えず、128bit積の商と剰余から必要な繰上がりを計算し、signed最大nsでもwrapさせない。採用pixel-clockは10^9未満で、1ns内に複数pixelが入るレートをこのAPIへ追加していない。

MAINのIN markerが両CPUの共通SCHED-NOWより先にあるときも、IN40はそのmarkerに対する数学的VRTCを読める。一方、IRQ・status E・frame/phaseの副作用はqueue配送まで保留される。queryを理由にIRQを先に適用したり、global min時刻を進めたりはしない。LEVELは配送済みの値なので、その瞬間のquery結果と異なる場合がある。

後続の時刻付き再設定では、MAINのOUT marker時点で旧eventをすぐ取消すと、markerより前に発生するはずの旧VRTCまで消える。このため設定snapshotを時刻順に適用し、future MAIN queryにはquery時刻以前のpending設定も参照する設計が必要。既存の[命令単位の制約](NOTIFICATIONS.md)により、既に実行されたstatus読出しを遡って変更することはできない。

## 失敗・停止・reset

STARTはcontext、scheduler、原点、次期限を検査してからeventを登録し、成功して初めてclock stateとTEXT phaseを公開する。queue満杯・過去原点・順序違反・期限overflowではclock/TEXTを保持する。既にactiveなsourceへのSTARTや、callback実行中のINITは拒否する。

callbackは先にinactive/event0/NEXT−1として発生/適用時刻を記録し、処理と次event登録が成功した場合だけactiveへ戻す。sink、counter/index、次期限、queue登録が失敗した場合は元エラーを伝え、BUSYを解除し、inactive/event無しに残す。完了したIRQ、status、frame数、phase、sinkの副作用は巻き戻さない。失敗eventを自動再試行しない。

STATE系は`VC-STATE-ERROR`（−9060）、CRTC/TEXT関連先不一致や過去原点は`VC-ARGUMENT-ERROR`（−9061）。時刻・queue・scheduler・CRTC/TEXTのエラーは元の値を伝える。負queryもTIME-RANGE-ERROR。clock内部offsetを壊して通常APIでは起こらない逆行・overflowを作る試験は、失敗経路の人工検証として区別する。

machine resetはSCHED-RESETのinitializerでVC-STOP→CPU/機器初期化→VC-INIT/VT-CONFIGを行い、scheduler reset成功後にVC-STARTする。MAIN-VRTC?をRTC glueのresetでno-opへ戻した場合はVC-MAIN-ATTACHもやり直す。イベントIDはreset後も再使用されず、古いIDで新eventを取消せない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/clock.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control.fs
```

固定Sigma 0.15.3でclock 4209 checks、control 90 checks成功。人工の最小geometryでVB/frameの±1ns境界、32frame分の全pixel境界を15/24両rateで確認し、全4種類のblink周期、VEoff、MEと本体IRQ maskの分離、同時刻device順、future originを検証する。controlの再設定・独立counter試験の範囲は[VIDEO_CONTROL](VIDEO_CONTROL.md)を参照。

counterの長期試験はCPU時刻を人工的に前へ進めたcatch-upで、各frameを実CPUで走らせたという意味ではない。別試験は24kHzの人工標準geometryで20msを実CPUへ実行し、HALT→IM2 ISR→RETIがVRTC edgeを1回受け、stackとHALTへ戻ることを確認する。実IN40がglobal minより先のmarkerでVRTCを読み、IRQを配送しないことも確認する。

queue満杯、callback後の登録失敗、serial枯渇、backdate、index/frame counter overflow、sink例外、sinkからのSTOPと再INIT拒否、SCHED-RESETとstale IDを検査する。実ROM、画面pixel、DMA転送、実機の点滅周期・波形・画像互換性は未検証。
