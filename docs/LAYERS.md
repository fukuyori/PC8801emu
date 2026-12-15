# bitmapとtextの基本合成

`src/layers.fs` は独立MITコード。固定MAME [pc8801.cpp::screen_update](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) のtext優先、mono400のfixed CRTC palette、mono200のgraphic palette、port53 bit0によるtext maskという仕様事実を参照する。原本コードは転載・翻訳しない。

`PC88-LAYERS` vocabularyの `LAYER-MIX ( bitmap text mask height gfx31 raw53 output capacity -- addr bytes )` はcallerの3入力から別領域へ1pixel1byteのtoken画像を作る。高さ200/400、横640固定。bitmapとtextは高さ×640byte、maskは高さ×80byte以上が必要で、その確保と寿命はcallerが保証する。

| token | palette領域 |
| --- | --- |
| 0..7 | graphic palette |
| 8 | mono background / BGPAL |
| 16..23 | fixed CRTC palette0..7 |

bitmap入力は0..8。mono400 (`gfx31 & 0x11 == 0`) の前景0..7だけを16..23へ移す。カラーとmono200の前景はgraphic paletteに残す。text入力は0..7、maskはbit7が左端の不透明指定。raw53 bit0が0でmaskが1の画素はtextが優先し、固定palette領域へ移す。不透明text黒はtoken16、透明画素は下層を保持する。黒い字形をgraphic palette0やBGPALと混同しない。

出力と各使用入力の重なりを拒否し、容量と全使用indexを描画前に検証する。text OFFではtext/maskへアクセスせず、未使用pointerの検証もしない。出力容量tailは変更しない。null/高さ/index/重複不正は−9125、容量不足は−9126。callbackやCPU/scheduler実行、RGB変換、属性map生成は行わない。gfx31/raw53の時刻整合はcallerの責任。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/layers.fs
```

固定Sigma0.15.3で3,200,040 checks成功。両高さ、palette選択の全組合せ、text ON/OFF、mask byte全256値を全pixelの独立式へ比較した。不透明黒、最終pixel不正で全出力保持、容量不足、重複、text OFFで未使用pointerを読まないことを含む。入力は人工画像のみ。実ROM・実機・GUI・RGBパレットとの接続は未検証。
