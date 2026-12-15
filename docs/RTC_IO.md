# RTC・本体状態ポートの接続

`src/rtc-io.fs`はMAINのOUT10H/OUT40HとIN40Hを、借用した`/RTC-CLOCK`へ接続する新規MITコード。bit割当てとSTB→CLKの順序は、固定MAME `922fe7634458e210f17941c021cf597fa391323e`の[pc8001.cpp port10_w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp#L526)と[pc8801.cpp port40_r/w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L556)から確認した接続上の事実を採用する。原本コードを転載・逐語翻訳せず、既存Forth APIへ接続する。時間デバイス自体のBSD条件は[RTC時間進行](RTC_CLOCK.md)を参照。

| ポート | 接続 |
| --- | --- |
| OUT10H | bits0..2がcommand、bit3がDIN。command確定は後のSTB立上り |
| OUT40H | bit1をSTBへ適用した後、bit2をCLKへ適用。同時立上りでは新commandでshiftする |
| IN40H | bit4が時刻付きDOUT、bit5がVRTC hook、残るbitsは設定した静的入力 |

ポート上位byteは既存dispatcherで保持し、下位8bitでhandlerを選ぶ。IN10Hは登録しないので既定FF。SUBのhandler tableは変更しない。

## APIと所有権

`PC88-RTC-IO` vocabularyを使用する。MAINの実機1組に対応する接続先・入力・latchとhookを持つ。複数の同時board instanceを提供するAPIではない。

| API | 契約 |
| --- | --- |
| `MAIN-RTC-ATTACH` | `( clock -- )` 初期化済clockを借用しMAINの3handlerを登録。seedや位相、出力latch、hookを変えない |
| `MAIN-RTC-CLOCK@` | `( -- clock )` 借用先view |
| `MAIN-SYSTEM-INPUT!` | `( byte -- )` 静的入力をCFHでmaskして保持 |
| `MAIN-RTC-NOW` | `( -- ns )` MAINの現在のport-cycle時刻 |
| `MAIN-RTC-PORTS-RESET` | `( -- )` 借用先を0、静的入力をC2H、OUT40 latchを0、hookを既定へ戻す |
| `MAIN-VRTC?` | DEFER `( now-ns -- flag )`。既定FALSE。非0を1へ正規化してbit5へ反映 |
| `MAIN-PORT40-HOOK` | DEFER `( previous-byte new-byte now-ns -- )`。既定は何もしない |

`MAIN-PORT40-LATCH`は最後にRTC pin操作を完了したOUT40の8bit値。hookは同じ値の再書込みでも呼ぶ。hookで後からBEEPや他の出力を接続できるが、このモジュールだけで音やFLASH、CRT同期制御、プリンタ、マウスを実装したとはしない。

静的入力の既定C2Hは固定MAMEのCTRL既定に合わせる。bits7/6をhigh、15kHz入力bit1をhigh、floppy自動起動bit3をlowとし、未接続のprinter busyとCMT比較入力は0とする採用初期値。実機の全未接続入力の保証ではない。bit2を根拠なくRS-232C DCDとして実装しない。後続のmode/DIP設定が必要に応じ静的入力を設定し、CRTC timingがVRTC hookを接続する。CFH maskは動的bits4/5だけを除き、monitor bit1を残す。

clockは初期化済の有効領域で、借用期間中は破棄・移動しない。null clockは接続層の`MAIN-RTC-STATE-ERROR`（−8990）で安全に拒否。全0の未接続clockは時間層の−8935で拒否し、元の借用先とhandlerを保つ。任意の未初期化pointerの安全性まで保証しない。SAVESYSでは実行中の借用pointerを保存せず、起動時に再構築する。

## port-cycle時刻と失敗時の状態

Z80の`PORT-IN/OUT`はhandlerを呼んだ後で4Tを加算する。handler開始時の`CYCLES @`を`MAIN-HZ T>NS`で切り捨て変換する。待ちなしDB/D3は命令開始から7Tの時刻となる。`IO-CYCLE`はメモリI/O用で、port命令では更新されないため使用しない。

idle時にSUBが選択されていても、MAINを選択してから時刻を読む。SUB実行中からの呼出しは時刻取得・RTC変更・hookより前に−8803で拒否する。通常のSUB port tableからMAINのhandlerへ自動転送する処理はない。

OUT40はSTB→CLKが成功した後にlatchを公開し、旧値・新値・時刻をhookへ渡す。過去時刻やTEST離脱のcalendar上限エラーではRTC/clock/latch/hook回数を保つ。VRTC/output hookの例外は別契約で、既に完了したRTC時間進行・pin変更やlatchを巻き戻さない。hookは有効なcallbackを設定し、別CPUを再帰実行しない。

`IO-RESET`後に同じclockを再ATTACHすればRTC/位相は保持する。`MAIN-RTC-PORTS-RESET`自体も借用済coreのSTB/CLKやclockをresetしない。CPUの`CPU-INIT`でCYCLESを0へ戻すmachine resetでは、RTCも明示seedしてclockを0へ再INITし、port状態と各hook/handlerを再接続する。単に古いclockを再ATTACHするだけでは過去時刻エラーになる。port resetは停止中の再構成用で、借用先が0の間にdeviceを実行しない。

## 600Hzとの統合と試験

本体[600Hz source](CLOCK600.md)はシリアルRTCと別物。600Hz eventはIRQ controllerだけを更新し、RTCの内部時刻・phaseを直接変更しない。RTCはMAINのポートアクセス時に必要な仮想時刻へ進める。ホスト壁時計は参照しない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/rtc/io.fs
.\.work\sigma-fixed\bin\sigma.exe tests/irq/clock600.fs
```

固定Sigma0.15.3で人工RAM/時刻だけを使い、104 checksが成功した。実DB/D3のport開始時刻7T/18Tとtrace marker、IO-CYCLEの非使用、同時STB/CLK、新SHIFTへのDIN、同値/下降edge、32Hz hold再開、CFH静的mask、TRUE VRTC、上位port、validation失敗時全RTC/clock/latch保持、SUB状態・RAM不変を確認する。600Hzの6eventとRTCの独立性、IORESET再接続、machine reset後の再seed/周期再開も検査する。callback例外の伝搬と完了状態保持、glue resetと借用済pinの独立性も確認する。既存600Hz試験53件も成功した。

実ROMのBASIC起動、実ホスト時計、CRTCによるVRTC生成、BEEPと実機のport波形は、この試験の確認範囲に含まない。
