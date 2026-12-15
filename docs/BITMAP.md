# GVRAMカラーbitmap

`src/bitmap.fs` は [GVRAM](GVRAM.md) の3planeからpalette indexを生成する独自MITコード。固定MAMEのplane0/1/2をindex bit0/1/2へ対応させる形式事実を使い、原本コードは移植しない。ここでは640×200カラーの純粋な画像生成だけを扱う。

`PC88-BITMAP` vocabulary、`/BITMAP` は6cells。

| API | 契約 |
| --- | --- |
| `BITMAP-INIT ( gvram frame capacity bitmap -- )` | 先にINITしたGVRAMとcaller frameを借用。最低128000byte、データは消さない |
| `BITMAP-COLOR200 ( bitmap -- addr bytes )` | 3planeの可視16000byteを色番号へ展開し、128000byteを返す |
| `BITMAP-RESULT@ ( bitmap -- addr bytes )` | 最後に成功した結果。未描画は−9122 |

出力は1pixel1byteのindex0..7、row stride640。画像をRGBへ変換したりhostへ呈示したりしない。3bppカラーは3planeすべてを使用し、モノクロ用のplane maskを適用しない。表示enable、400行mode、背景palette、CRTC attribute色、text合成、port時刻との接続は後続。

256要素のlookupは、入力byteの各bitを8個のbyte laneへ分散する。3つのlookupをbit0/1/2でORし、8pixelを1cellで保存する。固定Sigmaの8byte CELL・little-endian storageをロード時に確認し、違う配置で黙って描かない。全alphaを含むRGBA画像とは別の中間形式である。

描画前に容量と領域の重複を検査する。出力とcontext・GVRAM context・plane、bitmap contextと借用GVRAM領域を重ねない。sourceの確保領域・寿命はcallerが管理する。失敗前に結果やdescriptorを更新せず、描画中にcallbackを呼ばない。成功後の結果は次の描画で上書きされる。CPUやschedulerをこのmoduleから実行しない。

context不正は−9122、容量不足は−9123、不正heightや領域重複は−9124。借用GVRAMの不正は同moduleの−9120を伝える。追加容量のtailは今回の200行描画では書き換えない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/bitmap.fs
```

固定Sigma0.15.3で258,067 checks成功。全128000pixelを独立した画素APIへ照合し、256byteパターンの展開、容量tail128000byteと前後guard、NULL source/容量/未描画結果/出力・descriptor重複の失敗時保持を確認した。GVRAM planeの末尾384byteを可視画像へ含めない。実ROM、host画面、palette切替、走査中のメモリ時刻、実機は未確認。
