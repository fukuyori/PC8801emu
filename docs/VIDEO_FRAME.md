# backend TEXT・DMAとframe末尾

`src/video-frame.fs`の`PC88-VIDEO-FRAME`は、[VIDEO control](VIDEO_CONTROL.md)の分離backendへ結んだTEXT/DMAを、[VIDEO clock](VIDEO_CLOCK.md)のframe末尾で描画する。独自Forth接続コード（MIT）。描画アルゴリズムとそのライセンスは既存[TEXT](TEXT.md)に従う。

CPUが使うfrontへ描画のための書戻しは行わない。frameはVBKのbackend CRTC/DMAだけを参照・進行し、後の実CPUアクセスが安全なpre-sync条件を満たすとcount/status等がfrontへ届く。RAMの内容自体は現在のphysical MAIN/TEXT RAMを使い、走査時点の全メモリ履歴は保存しない。既存の命令粒度によるRAMアクセス順と、機器設定のraw replayによる分離を区別する。

## API・所有権

callerは`/VIDEO-FRAME` bytesを確保し、VCTLのbackend bindingとclock STARTが完了した後に接続する。

| API | 契約 |
|---|---|
| `VF-INIT ( control frame -- )` | 実行外でclock/TEXT/VBKを借用し、両世代を保存。clock/TEXT/row-DMAの借用先一致を変更前に検査。現在attach中のframeを消す再INITは禁止 |
| `VF-ATTACH ( frame -- )` | 実行外で既存VC frame sinkへ接続。世代と借用先を再検査 |
| `VF-DETACH ( -- )` | 実行外で単一bindingを解除。旧clockのsinkが自分のVF wrapperなら解除し、別ownerのsinkは保持。clock/通知/機器状態は止めない |
| `VF-SINK! ( xt frame -- )` | 実行外でobserver `( occurrence-ns frame -- )`を指定。0はno-op |
| `VF-RESULT@ ( frame -- palette bytes mask bytes complete )` | observer内も利用できる純粋getter。palette=0..7のbyte planeとbit7-leftのopaque planeを返す。まだ結果がなければエラー |

VCの既存sink署名 `( occurrence-ns clock -- )`は変えず、MAIN-VIDEO-FRAMEの単一bindingからframeを解決する。別clockへattachするときは旧owned wrapperを解除してから新clockへ結ぶ。同時に複数clockへこのwrapperを結ぶregistryではない。別のobserverを自動chainしない。

借用control/clock/VBK/TEXT/font/row/frame領域は接続とqueueの利用中に有効なまま保持する。破棄前にはVF-DETACHとVCTLの停止・通知取消しを行う。結果planeはTEXTのcaller-owned bufferであり、次のDRAW/INITで上書きされる。保持が必要ならcallerがコピーする。私有ROM由来glyph/frameを含む実行中辞書をそのままSAVESYSして配布しない。

## 描画と未対応geometry

frame末尾ではclockがphaseをTEXTへ反映した後にVFを呼ぶ。snapshotのVT-HZが14318181ならheight200、21052600なら400を選び、backend OUT30 bit0から40/80桁を選ぶ。CRTCのencoded raw columnsは80であり、40桁時の奇数slot破棄と横倍化はTEXTが行う。OUT30 bit1はラッチとして保持するが、ここで既存TEXTのencoded属性modeを上書きしない。GVRAM合成やRGBA変換は行わない。

VE有効時は既存TEXTの標準8組合せに限定する。raw80桁、20/25行、heightに対応する8/10/16/20scanline、skipline無効、対応属性modeとrowbytesを検査する。未知のactive geometryを補正して描かず、TEXT-GEOMETRY-ERRORをclear前に伝える。geometry/capacity検査後にMODE!とDRAWを呼ぶ。font/DMA等の追加検査と途中転送契約はTEXTに従う。

VE無効時は不完全なRESETや未対応encoded geometryからrowbytesを推測せず、既知height・columns・row80と実buffer capacityを先に検査してから黒く消去する。fontやDMA転送を使わずcomplete=TRUE、mask=0となり、DMA count/addressを進めない。START後に標準geometryがまだ揃わなければ通常のunsupportedを伝える。

描画は現在のbackend DMA address/countを使う。TCSTOPで止まった次frameは既存underflow契約でFALSEとなり、CRTC Uが立つ。callerの実OUTによる再programがmarker順に届くと、その次frameは新設定から転送する。毎frameの暗黙DMA reloadやcount snapshot復元は加えない。

## 時刻・reset・失敗

LAST-ATはcallbackの発生時刻、LAST-APPLIEDはscheduler min NOW。clockはraw通知より先の旧class0 frameを保持するため、CPUだけが先行して将来cursorを書いても過去frameはbackendの旧cursorで描く。既に完了したCPU IN返値を後から直す機能は加えない。

FRAMESはTEXT-DRAWが通常returnした回数で、complete=FALSEのunderflowも含む。observer呼出し前に増やす。COMPLETEとRESULT-READYは結果bufferの状態、LAST-ERRORは直近callbackの元エラー。正常callbackはLAST-ERROR=0となる。

observer例外では完成済みframeとDMA進行を保持する。DRAWが途中の不正reload等で例外を出すと、既完了行・prefix DMA進行・残りのclear済み領域を巻き戻さず、描画済み行があればpartial resultを取得できる。geometry等のclear前失敗では旧planeを保持する。LAST-ERRORが非0の際は、bufferが新しいcomplete frameだと仮定しない。observerはDRAW成功時だけ呼ぶ。

元エラーはclockへ伝わり、VF BUSYとVC BUSYが解除され、clockはinactive/event0に残る。自動retryや部分命令の安全resumeを保証しない。新しいclock/VBK世代へresetしたらVFもDETACH→INIT/ATTACHし直す。machine resetでは先にVF-DETACH→VCTL-STOP、front/backend/clockを初期化し、SCHED-RESET成功後にclock START→VCTL再bind→VF-INIT/ATTACHを行う。

VF固有エラーは−9114 `VF-STATE-ERROR`、−9115 `VF-BINDING-ERROR`。TEXT/DMA/clock等は元の値を伝える。自分のcallback中にattach/detach/sink交換を行わず、observerからCPUを再帰実行しない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/frame.fs
```

固定Sigma 0.15.3で188 checks成功。8標準geometryのglyph倍化とmask、backend DMAのTCとfront未同期count、実CPU INによるTC/count同期、実OUT再program、underflow、全4cursor形状、color/secret/blink/reverse/lowerline/黒opaqueの代表境界を検証する。cursor/attribute counterの一部は閾値直前へ人工seedし、そこから実CPUのframe境界でphaseが進むことを確認している。16/32 frameを全て実CPUで経過させた測定とは区別する。

人工CRTC format/START/DMA設定の全port列を実CPUで実行してP3のmarker原点から描く。別試験はMAINを実NOPで先行させ、過去frameより後のcursorを実OUTした状態でSUBとschedulerを追い付かせ、旧frameへ混ざらないことをpaletteの実byteで確認する。VEoffの未完成RESET・DMA不進行、rate変更/rebase/reset、observer例外、二行目の不正autoloadによるprefix保持、未知geometry時の全palette/mask保持、別clock交換・別ownerのsink保持も検査する。

既存TEXT 3,152,794、属性135,996、mask318,420、cursor629,667 checksも回帰成功。これらの既存試験が全pixel/装飾組合せを担い、新規frame試験は結線と時刻・所有権の境界を担う。人工fontと人工DRAMのみを使い、実ROM、実機波形、DMA WAIT、走査中の厳密なメモリ時系列、GVRAMとの合成画像は未検証。
