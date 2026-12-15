# Sigma画面upload adapter

`src/host-window.fs`の`PC88-HOST-WINDOW`は、callerのopaque RGBA8画像を固定Sigmaの画面imageへuploadする独自Forth adapter（MIT）。今回2625はRAM上の変換とuploadのみで、SHOW、native window開始、HOST-FRAMEへの結線は行わない。window寿命とopt-in接続は2626、人工表示demoとメイン担当による実Windows GUI確認は2627へ分ける。

## 固定SigmaのAPIと形式

参照はSigma Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`のarchiveで、展開先は`.work/sigma-fixed-source`。実行は`.work/sigma-fixed/bin/sigma.exe`、`--version`は0.15.3、SHA256は`46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。[実行版の記録](VALIDATION.md)も参照。

固定[graphics_images.zigのGFX-RGB](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/graphics_images.zig#L514)は`( addr w h stride x y key -- )`。1pixelはlittle-endianの32bit `$00RRGGBB`であり、メモリ順はB/G/R/unused。上位byteを使わず、upload先をopaqueにする。RGBA8のR/G/B/A順をそのまま渡すとR/Bが入れ替わり、alphaも反映されない。

adapterの入力は明示的に**R/G/B/Aの4 byte、Aは全pixel255**とする。半透明を黙って落とさず、1pixelでもA!=255なら拒否する。palette/maskの合成は呼出し側が先に行う。特に黒文字と透明背景の違いをcolor key=0へ潰さず、不透明な最終RGBAへ合成して渡す。GVRAMやTEXT属性の解釈はこのhost部品へ持ち込まない。

`REQUIRE-GRAPHICS`でGRAPHICS語彙を読み、`SCREEN DRAW-TO`→必要時`GFX-INIT`→`NO-CLIP`→`GFX-RGB`（key=-1）を使う。`GFX-INIT`はimageを確保するが、SHOWしなければwindowは開かない。showする対象は常にSCREENであり、描画targetとは別という[固定API契約](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/docs/GRAPHICS_AND_SOUND.md)に従う。

## APIと所有権

| API | 契約 |
|---|---|
| `HW-INIT ( width height staging capacity context -- )` | callerが`/HOST-WINDOW` bytesと変換先bufferを確保。context/寸法/容量/重なりを検査して初期化。image・window・callbackを作らない |
| `HW-SUBMIT ( rgba bytes context -- )` | 入力を全検査後、stagingをB/G/R/0へ変換してSCREENへupload。成功時だけUPLOADSを増やす |
| `HW-STAGING@ ( context -- addr bytes )` | 変換先の借用addrと有効byte数。成功uploadまでは内容未定義 |

寸法はwidth1..640、height1..400を受ける。これは本adapterの最大資源方針であり、CRTCが任意の小geometryを描けるという保証ではない。標準640×200は512000byte、640×400は1024000byteを使う。小さい人工fixtureも検証に使える。bytesはwidth×height×4との完全一致を要求する。

入力/context/stagingは有効なSigma論理メモリ領域としてcallerが維持する。inputは呼出し中だけ借用し、返却後に保持しない。stagingはcontext使用中に有効なまま保持し、input/contextと重ねない。INITはcontextとstagingの重なりも拒否する。buffer内容の保持が必要ならcallerがコピーする。

adapterはSCREENの内容・寸法とSCREENのclip解除を所有する。別用途と同時にSCREENを共有しない。呼出し前のDRAWING targetは成功・例外とも復元し、pool内の別imageを変更しない。SCREEN自身の以前のpixel/clip/寸法を復元する機能ではない。Sigmaがimageを所有し、次のGFX-INITまたはprocess終了まで保持する。adapterからSCREENをFREE-IMAGEしない。

## 検証と失敗

null、寸法、容量、入力長、重なり、UPLOADS上限を確認し、さらに全pixelのAを読んでから画面/変換先へ書き込む。入力不正ではcontext、入力、staging、旧SCREENを保持する。最後のpixelだけalphaが不正な場合も、先頭から部分変換しない。

エラーは−9130 `HW-STATE-ERROR`、−9131 `HW-ARGUMENT-ERROR`、−9132 `HW-CAPACITY-ERROR`。UPLOADSのsigned64上限はTIME-RANGE-ERROR。Sigmaのimage確保・uploadエラーは元の値を伝え、元のdrawing targetを復元する。実hostエラーの際にstagingやSCREENを全て巻き戻す保証はなく、UPLOADSは増やさない。任意の無効なprocess pointerを安全に参照できる契約ではない。

## HEADLESSと時計

moduleは既存HOSTがなければ読み込むが、HOST-CLOCK/RTC-SEED/INPUT/FRAME/PCMのいずれも書き換えない。既存fakeの値・入力・frame/PCM snapshotを維持する。GRAPHICS読み込みとRAM image操作を、native window表示成功とは区別する。

固定SigmaのUTIMEはUnix epoch microseconds、NTIMEはUnix epoch nanosecondsで、[words_system.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/words_system.zig#L230)からwall clock callbackへ接続される。`host_clock.zig`にはQPC/CLOCK_MONOTONICの内部APIがあるが、調査した公開語一覧では直接読むForth語を確認できなかった。このadapterはUTIME/NTIMEを単調HOST-CLOCKの代用にせず、仮想時計やfakeを変更しない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/host/window-upload.fs
.\.work\sigma-fixed\bin\sigma.exe tests/time/headless.fs
```

固定Sigma 0.15.3でupload183 checks、既存HEADLESS614 checks成功。8色をGFX-PGETで照合し、B/G/R/0のstaging実byte、640×200/400と画像サイズ変更、別drawing target保持、SCREEN clip解除、prefix/suffix guard、遅い位置のalpha不正・長さ/容量/null/overlap/未初期化・count上限での全保持を確認する。fake時計/RTCの値、固定入力、frame/PCMの内容とcallback同一性も検査する。

全試験でWINDOW-OPEN?=FALSEを確認し、SHOWを実行していない。OSの実画面、描画完了counter、physical presentation、resize/close/focusの実操作は未確認。Windows GUI確認は後続demoをメイン担当が実行して別に記録する。
