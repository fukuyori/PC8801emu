# GVRAM bitmap

`src/bitmap.fs` は [GVRAM](GVRAM.md) の3planeからpalette indexを生成する独自MITコード。固定MAMEのplane0/1/2をindex bit0/1/2へ対応させる形式事実を使い、原本コードは移植しない。カラー・モノクロの200/400行を純粋な画像生成APIとして提供する。

`PC88-BITMAP` vocabulary、`/BITMAP` は6cells。

| API | 契約 |
| --- | --- |
| `BITMAP-INIT ( gvram frame capacity bitmap -- )` | 先にINITしたGVRAMとcaller frameを借用。最低128000byte、データは消さない |
| `BITMAP-COLOR200 ( bitmap -- addr bytes )` | 3planeの可視16000byteを色番号へ展開し、128000byteを返す |
| `BITMAP-RESULT@ ( bitmap -- addr bytes )` | 最後に成功した結果。未描画は−9122 |

出力は1pixel1byte、row stride640。カラーはindex0..7、モノクロは前景0..7と背景8を区別する。画像をRGBへ変換したりhostへ呈示したりしない。3bppカラーは3planeすべてを使用し、モノクロ用のplane maskを適用しない。背景palette、CRTC attribute色の生成、text合成、port時刻との接続は後続。

256要素のlookupは、入力byteの各bitを8個のbyte laneへ分散する。3つのlookupをbit0/1/2でORし、8pixelを1cellで保存する。固定Sigmaの8byte CELL・little-endian storageをロード時に確認し、違う配置で黙って描かない。全alphaを含むRGBA画像とは別の中間形式である。

描画前に容量と領域の重複を検査する。出力とcontext・GVRAM context・plane、bitmap contextと借用GVRAM領域を重ねない。sourceの確保領域・寿命はcallerが管理する。失敗前に結果やdescriptorを更新せず、描画中にcallbackを呼ばない。成功後の結果は次の描画で上書きされる。CPUやschedulerをこのmoduleから実行しない。

context不正は−9122、容量不足は−9123、不正heightや領域重複は−9124。借用GVRAMの不正は同moduleの−9120を伝える。追加容量のtailは今回の200行描画では書き換えない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/bitmap.fs
```

固定Sigma0.15.3で258,067 checks成功。全128000pixelを独立した画素APIへ照合し、256byteパターンの展開、容量tail128000byteと前後guard、NULL source/容量/未描画結果/出力・descriptor重複の失敗時保持を確認した。GVRAM planeの末尾384byteを可視画像へ含めない。実ROM、host画面、palette切替、走査中のメモリ時刻、実機は未確認。

## モノクロと属性色入力

追加APIは固定MAME [draw_bitmap/screen_update](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) の形式事実を参照した独立MIT実装。モノクロの背景をindex8 (`BITMAP-BACKGROUND`) として区別する。0..7は前景色の番号で、ここではRGBへ変換しない。mono200ではprogrammable graphic palette、mono400ではfixed CRTC palette、背景ではBGPALを使うため、この区別を後段へ渡す。属性色0の点はMAME同様に背景へ戻す。TEXTの不透明黒とは異なる契約である。

| API | 契約 |
| --- | --- |
| `BITMAP-MONO200 ( planes colors bytes height bitmap -- addr length )` | 論理plane mask0..7で3planeをOR。height200/400、400は各行を2行へ複製 |
| `BITMAP-MONO400 ( colors bytes height bitmap -- addr length )` | height400では上200行がBlue、下200行がRed。Greenと各plane末尾384byteを使用しない。height200ではBlueだけ |

`colors=0, bytes=0` は白7固定。色mapを渡す場合は物理高さ×80byte以上、各byte0..7、左から8pixel単位。mono200の倍化では物理偶数行の色を2行ともに用いる。描画前に使用範囲の全色を検証し、出力やbitmap contextと重なるmapを拒否する。mapとGVRAMは読み取り専用として共有できる。色mapの生成・CRTC属性の取得時刻は後続の合成処理で接続する。空白字形のpixel値から属性色を復元してはいけない。

高さ200でのmono400呼出しは参照実装の上半分描画に対応する。実機15kHz時の走査との一致を確認したものではない。これらのAPIは表示enableやraw port53を扱わず、選択済みの論理mask・高さを受け取る。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/bitmap-mono.fs
```

固定Sigma0.15.3で6,912,085 checks成功。全plane mask×高さ×属性有無を全pixelで別の除算・bit抽出式と比較し、Blue/Red境界、FG0..6と白fallback、複製行の属性、前後guard、不正map末尾/容量/重複時の画像・descriptor保持を確認した。既存カラー258,067 checksも成功。人工データのみで、実ROM・GUI・実機による検証は未実施。

## 表示モード入力

`BITMAP-COLOR400 ( bitmap -- addr length )` はカラー200行の各行を2行へ複製する。容量256000byteを先に検証し、同じcaller bufferの後ろから展開する。

`BITMAP-DRAW ( gfx31 raw53 colors bytes height bitmap -- addr length )` は選択済みのraw制御値と物理高さ200/400を受け取る。gfx31のbit3が表示enable、bit4がカラー、bit0がモノクロ200行選択。カラーではbit0とraw53を無視する。モノクロ200行の有効planeは `7 XOR ((raw53 >> 1) AND 7)`。モノクロ400行ではplane maskを適用しない。raw53 bit0のtext非表示は後段の合成処理の担当である。

表示OFFでは全pixelをカラー0またはモノクロ背景8へ置き換える。色mapを使用しないモードではmapにアクセスせず、不正値の検査も行わない。出力・GVRAM descriptorと容量は常に検証する。raw制御値をCPUから取得・時刻順に転送する機能ではなく、過去frameで未来のCPU latchを参照しないための接続は別途必要である。

`tests/graphics/bitmap-modes.fs` は固定Sigma0.15.3で49,152,518 checks成功。gfx31の3bit全組合せ×raw53下位4bit全組合せ×両高さを全pixelの独立式と比較した。カラーのplane mask無視、bit0無視、mono400のmask無視、text mask bit0非適用、カラー倍化、表示OFF、使用しない色mapの非参照、400行容量不足時の画像・context保持を含む。実GUI・実機は未検証。
