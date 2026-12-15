# Sigma画面upload adapter

`src/host-window.fs`の`PC88-HOST-WINDOW`は、callerのopaque RGBA8画像を固定Sigmaの画面imageへuploadする独自Forth adapter（MIT）。2625のRAM uploadに加え、2626でnative window寿命とHOST-FRAMEのopt-in接続を用意する。moduleを読み込んだだけではSHOW、window開始、callback変更は行わない。人工表示demoとメイン担当による実Windows GUI確認は2627へ分ける。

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

moduleは既存HOSTがなければ読み込むが、読み込みとHW-SUBMITはHOST-CLOCK/RTC-SEED/INPUT/FRAME/PCMのいずれも書き換えない。既存fakeの値・入力・frame/PCM snapshotを維持する。明示HW-ATTACH時だけHOST-FRAMEを変更する。GRAPHICS読み込みとRAM image操作を、native window表示成功とは区別する。

固定SigmaのUTIMEはUnix epoch microseconds、NTIMEはUnix epoch nanosecondsで、[words_system.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/words_system.zig#L230)からwall clock callbackへ接続される。`host_clock.zig`にはQPC/CLOCK_MONOTONICの内部APIがあるが、調査した公開語一覧では直接読むForth語を確認できなかった。このadapterはUTIME/NTIMEを単調HOST-CLOCKの代用にせず、仮想時計やfakeを変更しない。

## Native windowとcallback binding（2626）

| API | 契約 |
|---|---|
| `HW-OPEN ( context -- )` | capabilityを検査し、明示native表示を選んでwindowを開始。元drawing targetを復元。成功済み同一ownerへの再OPENはno-op |
| `HW-ATTACH ( context -- )` | OPEN済みcontextをHOST-FRAMEへ接続。直前のcallbackだけを保存。同一contextへの再ATTACHは保存値を変えない |
| `HW-DETACH ( -- )` | 現HOST-FRAMEが自wrapperのときだけ保存callbackへ戻し、bindingを解除。別ownerが差替え済みなら保持 |
| `HW-PRESENT ( rgba bytes context -- shown )` | close countを先に確認。閉じられていればFALSEでupload/SHOWを行わず、それ以外はHW-SUBMIT→native SHOWしてTRUE |
| `HW-CLOSED? ( context -- flag )` | OPEN前/正常CLOSE後はTRUE。OPEN中は保存close countとの差を確認して保持。再OPENは新baselineを取る |
| `HW-CLOSE ( context -- )` | 自bindingをDETACHしてnative windowを閉じる。正常終了済みならno-op。他contextのwindowを閉じない |
| `HW-PAINT-COUNTERS ( context -- submitted painted-through )` | native backendの提出位置と描画済み位置を照会 |
| `HW-PAINT-WAIT ( ms context -- flag )` | 0..60000msの描画完了待ち。physical presentationの保証ではない |

同時に1つのHW-OWNERがnative資源を持ち、別にHW-BINDINGがHOST-FRAMEの借用先を持つ。OPENだけではHOST-FRAMEを変えず、DETACHだけではwindowを閉じない。別contextをOPENする前に旧ownerをCLOSEする。active owner/bindingのcontextはHW-INITで消せない。context/stagingと保存callback xtを保持し、破棄やFORGETの前にDETACH/CLOSEする。

HW-OPENはDISPLAY-WINDOWを明示し、サイズ・integer fit・smooth無効・keep-open無効を設定して初期imageをSHOWする。native capabilityがなければ−21。native startup失敗をterminal/Tkへfallbackして成功に見せない。window表示選択とSCREENはadapterの使用中に他用途から変更しない。native showの度にもDISPLAY-WINDOWを明示する。close/count/paint操作はSigmaのnative GFX語を使い、別Tk windowへ誤適用しない。

SHOWは画像を非同期に提出する。`HW-PRESENT`のTRUEは提出までを表す。Sigmaではuser close後の次SHOWがwindowを再openできるため、先にclose countを調べ、closedならSHOWを呼ばない。HOST-FRAME wrapperはPRESENTの返値を捨てるので、application loopがCLOSED?を確認して終了する。adapterがschedulerや仮想時計を自動停止することはない。

OPEN/PRESENTが失敗した場合は元エラーを保存してCLOSE cleanupする。cleanup成功ならownerを解放し、bindingも復元する。cleanup失敗ならownerとOPENを保持しFAILED=TRUEとし、別OPEN・ATTACH・PRESENTを拒否する。明示HW-CLOSEで再試行できる。LAST-ERRORは元の処理エラー、CLEANUP-ERRORはcleanupのエラーで、片方をもう片方で隠さない。再CLOSE成功後はLAST-ERROR=0となり、CLEANUP-ERRORは次OPENまで直前の記録を保持する。

CLOSE単体の失敗もFAILED/owner保持となる。CLOSE時は先にDETACHし、その後別ownerが設定したHOST-FRAMEを復旧時に古いcallbackで上書きしない。通常HOST-CLOCK/RTC-SEED/INPUT/PCMには一切触れず、HEADLESSの値・queue・snapshotも変更しない。元callbackが借用していた領域の寿命はcallerが維持する。

OS境界のDEFERはHW-NATIVE-AVAILABLE?、HW-NATIVE-OPEN、HW-NATIVE-SHOW、HW-NATIVE-CLOSE、HW-NATIVE-CLOSES、HW-NATIVE-FRAMES、HW-NATIVE-WAIT。通常は固定Sigmaのnative語に接続し、試験は全てmockへ差替える。productionで資源利用中にこれらを差替えない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/host/window-upload.fs
.\.work\sigma-fixed\bin\sigma.exe tests/host/window-lifecycle.fs
.\.work\sigma-fixed\bin\sigma.exe tests/time/headless.fs
```

固定Sigma 0.15.3でupload183 checks、既存HEADLESS614 checks成功。8色をGFX-PGETで照合し、B/G/R/0のstaging実byte、640×200/400と画像サイズ変更、別drawing target保持、SCREEN clip解除、prefix/suffix guard、遅い位置のalpha不正・長さ/容量/null/overlap/未初期化・count上限での全保持を確認する。fake時計/RTCの値、固定入力、frame/PCMの内容とcallback同一性も検査する。

native寿命はmock84 checks成功。callback単独保存/復元・他callback保持、idempotent OPEN/ATTACH、単一owner、close count→SHOW抑止、native capability拒否、startup/close query/SHOW/cleanup失敗とowner保持/明示再CLOSE、失敗後に別callback ownerへ変わった際の保護を検査する。mockのpaint counterとwaitも確認するが、OSの描画完了としては扱わない。

upload試験はSHOWを実行せず、寿命試験はnative境界をmockにする。どちらもWINDOW-OPEN?=FALSE。実画面、実paint counter、physical presentation、resize/close/focusの実操作は未確認。Windows GUI確認は後続demoをメイン担当が実行して別に記録する。キーeventを消費したり、機種key matrixへ変換したり、focusによるpause政策を追加することもこの段階では行わない。
