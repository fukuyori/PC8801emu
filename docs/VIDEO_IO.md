# CRTC・DMAと本体I/Oの接続

`src/video-io.fs`の`PC88-VIDEO-IO`は、初期化済みのcaller-owned [CRTC](CRTC.md)と[DMA](DMA.md)を借用し、MAINのport tableへ接続する独自Forth実装（MIT）。font、text surface、描画、scan timing、DMA転送そのものはここでは実行しない。

固定[MAME pc8801.cppのmain_io](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)の50/51、60〜68と、継承する[pc8001.cppのport30_w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp)のbit割当てを根拠とする。コードの転載・翻訳ではなく、既存の独立した機器APIへ振り分ける。

| MAIN port | IN | OUT |
|---|---|---|
| 30 | 既存SYSTEM DIP読出しを保持 | 表示制御byteをラッチ。bit0: 0=40桁、1=80桁。bit1: 0=color、1=monochrome |
| 31 | 既存SYSTEM DIP読出しを保持 | 既存memory制御を保持 |
| 50 | CRTC-DATA@（現在lightpen未実装で0） | CRTC-DATA! |
| 51 | CRTC-STATUS@（読出し後に下位4bit clear） | CRTC-COMMAND! |
| 60〜67 | DMA-READ、offset=port−60 | DMA-WRITE、offset=port−60 |
| 68 | DMA status、TC下位4bitを読出し後clear | DMA mode。共有byte phaseをlowへ戻す |

port decodeは[既存I/O dispatcher](IO.md)の低8bitを使う。DMAは全8個のaddress/countレジスタでread/writeのbyte phaseを共有し、別portへ移ってもhigh/lowの順序を引き継ぐ。詳細はDMA自身の契約に従う。SUB側のtableを登録・変更しない。

## 初期値と表示設定の範囲

OUT30の初期ラッチは0、すなわち40桁・color選択とする。固定[MAME pc8001.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.h#L110)の`m_width80=0`、`m_color=0`という生成時初期値に合わせるsoftware policyで、実機power-on値やMAME machine_resetの全動作を保証する値ではない。

bit2〜7はラッチに保持してhookへ渡すが、CMT/USART、motor、baud等の動作は未実装。IN30はOUT30のreadbackではなくDIP入力のまま。color選択はCRTCの属性modeやGVRAM paletteとも別の設定で、この段階ではtext modeを自動変更しない。`MAIN-VIDEO-COLUMNS@`と`MAIN-VIDEO-MONO?`から後続の機器統合が読み取る。

## APIと所有権

| API | スタック／契約 |
|---|---|
| `MAIN-VIDEO-ATTACH` | `( crtc dma -- )`。実行停止中のみ。両方のcontextをすべて検査してから借用先・担当MAIN table entriesを登録。機器、latch、hookをresetしない |
| `MAIN-VIDEO-RESET` | `( -- )`。実行停止中のみ。借用先を両方検査してからCRTC-INIT、DMA-INIT、OUT30 latch=0。hookとtable登録は保持 |
| `MAIN-VIDEO-PORTS-RESET` | `( -- )`。実行停止中のみ。借用先を解除、latch=0、hookをno-opへ戻す。借用機器とtable entriesは変更しない |
| `MAIN-VIDEO-CONTEXTS` | `( -- crtc dma )`。現在の借用先を検査して返す |
| `MAIN-VIDEO-COLUMNS@` | `( -- columns )`。ラッチから40/80を返す |
| `MAIN-VIDEO-MONO?` | `( -- flag )`。ラッチbit1をTRUE/FALSEで返す |
| `MAIN-VIDEO-NOW` | `( -- ns )`。MAINの現在のCYCLESを整数nsへ変換。I/O callback中はport cycle開始marker |
| `MAIN-VIDEO-WRITE-HOOK` | `DEFER ( value port now-ns -- )`。成功したOUTの後に呼ぶobserver。初期no-op |

contextは借用中、呼出し側が有効な領域・初期化状態を維持する。ATTACHで一方だけの関連付けを公開せず、第二のcontext検査が失敗した場合も以前の関連付けとtable登録を保持する。nullの借用先で登録済みhandlerを使った場合は`MAIN-VIDEO-STATE-ERROR`（−9030）、不正な初期化状態ならCRTC/DMAの元エラーを返す。

MAIN/SUBのCPU-INIT後にMAIN-IO-ATTACH/SUB-IO-ATTACHでCPU callbackを接続する。機器をINITしてからMAIN-VIDEO-ATTACHする。IO-RESETはdispatcher tableを消すため、その後にSYSTEM-ATTACHや他の担当機器と共に再ATTACHする。再ATTACHは既存機器のformat、DMA address/count/phase、latch、hookを保持する。PORTS-RESET直後の登録済みhandlerは未束縛エラーとなり、未実装IN=FFへ自動的に切り替わるものではない。

## Marker時刻、observer、再設定

各handlerは先にMAIN境界と借用先を検査し、`floor(CYCLES × 10^9 / 3993600)`を求めてから機器を読み書きする。CPUのport命令callbackではCYCLESがport cycle開始markerを表す既存契約を使い、メモリアクセス用のIO-CYCLEや命令終了時刻へ置き換えない。停止中の直接MAIN port呼出しではMAINを選択してからそのCYCLESを読む。実行中のSUB callbackからMAIN handlerを呼ぶと、変更前に−8803で拒否する。

observerには8bit化済みの書込value、低8bitのport、marker nsを渡す。対象はOUT30/50/51/60〜68の全書込みで、同じ値の再書込みも通知する。observer呼出し時には新しい機器状態・latchを参照できる。後続のtiming実装はこの時刻で世代・originを更新し、古い予定を取消すために利用できるが、このmodule自体はイベント登録・取消しや時刻生成をしない。INにobserverは呼ばない。

SUB境界違反、未束縛、不正context、負CYCLESやns換算overflowは、status clear・byte phase変更・latch更新より前に拒否する。observerがTHROWした場合は元エラーを伝えるが、成功済みの機器書込みとlatchは保持し、巻き戻さない。observerはCPUの再帰実行や実行中のATTACH/RESETをしてはならない。

MAIN-VIDEO-RESETは借用CRTC/DMAのsoftware resetだけで、後続timingイベントの停止・再登録やscheduler時刻の巻戻しを保証しない。machine reset側でtiming停止→機器RESET→origin再設定を行う必要がある。RESET/ATTACH自体はwrite observerを呼ばない。

## 検証

### アクセス前・読出しobserver

`MAIN-VIDEO-ACCESS-HOOK ( port direction now-ns -- )`は、機器context検査とmarker取得後、実read/writeの直前に呼ぶ。direction=0はIN、1はOUT。`MAIN-VIDEO-READ-HOOK ( value port now-ns -- )`はread完了後に呼び、CPUへ返すbyteは保持する。両hookは初期値no-opで、PORTS-RESETで解除する。既存WRITE-HOOKのpostwrite契約は維持する。

[VIDEO control](VIDEO_CONTROL.md)の分離bindingではprehookが配送済みbackendからfrontへの安全な同期を検査し、readhookがIN51/60..68のclear/F-L副作用を通知する。prehookの例外は機器アクセス前、readhookの例外はreadの副作用後であり、その状態を巻き戻さない。MAIN出所・低8bit port・CYCLES markerの扱いは既存handlerと共通。別のMAIN-PORT40-HOOKには触れない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/io.fs
```

固定Sigma 0.15.3で人工ROM/CPU/機器を使い976 checks成功。実ROMは使用しない。OUT30全256値、SYSTEM IN30/31・memory OUT31の保持、CRTC command/parameter/cursor/status clear、DMA全レジスタと共有phase、status/mode、再ATTACH・RESET・再bindingを確認する。

実CPUのOUT/INで50/51、60〜68、30/31を通し、高port byteをdispatcher traceに保持しながら低8bitで振り分けること、OUT observerの7T/183T marker、IO-CYCLE非使用を確認する。SUB実行中の拒否とcontext/RAM不変、通常のSUB IN/OUTがMAINへ届かないこと、第二binding・時刻の事前失敗とobserver事後失敗の違いも検査する。描画pixel、CRTC走査周期、DMA WAIT、underline形状の検証はこの試験の対象外。
