# bitmapとtextのフレーム接続

`src/scene.fs` は独立MITの基本coordinator。callerが今回の `TEXT-DRAW` を済ませた後、制御値をsnapshotとして渡して合成する。固定MAME [screen_update/attr_fetch](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) のDMA取得時に属性cacheを更新し、画面合成時にそのcacheを参照する構成を採用する。`upd3301.cpp::dack_w` → `draw_scanline` → `attr_fetch` が更新元で、`upd3301::screen_update` は既描画bitmapをcopyする。cache初期0は [pc8801.hのm_attr_info初期化](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.h) で確認した。原本の実装コードは移植しない。実機での属性取得時刻を確認した仕様ではない。

`PC88-SCENE` vocabulary、`/SCENE` は8cells+64000byte（保存cacheと作業cache各32000byte）。次のAPIを持つ。

| API | 契約 |
| --- | --- |
| `SCENE-INIT ( bitmap text output capacity scene -- )` | 初期化済みdescriptorとcaller出力を借用し、属性cacheを0へ初期化。出力最低128000byte |
| `SCENE-COMPOSE ( gfx31 raw53 scene -- addr bytes complete )` | 設定済みTEXTの高さでbitmapを描き、現在のtext/maskを合成。条件に合う今回の属性取得分を先にcacheへ更新 |
| `SCENE-RESULT@ ( scene -- addr bytes complete )` | 最後に成功した結果。未合成は−9127 |

出力tokenと優先順位は [LAYERS.md](LAYERS.md)、bitmap方式は [BITMAP.md](BITMAP.md) に従う。CRTC attribute mode2のモノクロだけ保存cacheをbitmapへ渡し、それ以外は白7を用いる。bitmap描画前、gfx31のbit4=0かつbit3=1かつattribute mode2なら、今回TEXTで完全取得した行の属性だけcacheへcopyする。text非表示のraw53 bit0は取得を止めない。途中DMA不足で未取得の行は以前のcacheを残す。VEoffで取得0行なら更新しない。カラー表示では保存cacheを更新しない。高さや40/80桁切替でcacheを自動clearしない。

callerは対応するframeで `TEXT-DRAW` を1回実行し、その結果に `SCENE-COMPOSE` を1回呼ぶ。同じtext結果にCOMPOSEを再度呼んでも属性の反映範囲は同じである。TEXTのDMA取得はCOMPOSEから追加実行しない。`complete` はTEXTの完了状態を引き継ぐ。部分DMAも画像は生成できるが完了へ改変しない。

INIT/COMPOSEは出力とscene、bitmap、TEXT、GVRAM領域の重なりを拒否し、bitmap描画前に出力容量と使用text indexを検査する。borrowed bufferの実確保・寿命やraw内部fieldをcallerが不正変更しないことはcaller責任。context不正は−9127、領域重複等は−9128。他moduleの容量/状態エラーは元の番号を伝える。callbackは呼ばず、描画前の検証後に作業cacheの取得分を更新し、合成成功後に保存cacheと結果をcommitする。保存cacheを途中更新しない。事前にcallerが実行したTEXTのDMA進行をCOMPOSE失敗で巻き戻す処理はない。

`video-frame.fs` のframe sink observerから使う場合、TEXTは既に描画済みである。observerではそのframeに対応したgfx31/raw53 snapshotを渡す必要がある。このmoduleはfront CPUのglobal latchを参照せず、port31/53/paletteの時刻journalもまだ接続しない。走査中のVRAM変更、正確なline-by-lineの色変更、RGB化・hostへの送信は後続2354/2352の担当である。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/scene.fs
```

固定Sigma0.15.3で1,696,027 checks成功。人工font/DRAM/GVRAMで、初期cache0、領域aliasの拒否、今回取得分の属性色反映と未取得行の旧cache保持、200行mono200/400行mono400/カラー、text不透明黒とtext非表示、部分DMA行だけのcache更新、出力容量不足時の画像/cache保持を確認した。ROM、実機、GUIは使っていない。