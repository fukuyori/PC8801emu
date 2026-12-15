# パレットと表示レイヤーの状態

`src/palette.fs` は独立MITコード。固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc8801.cpp::palette_reset/bgpal_w/palram_w/layer_masking_w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) にある形式事実を参照し、原本コードは転載・翻訳しない。原本はBSD-3-Clause、Angelo Salese。

`PC88-PALETTE` vocabulary、`/PALETTE` は24cells。callerが確保する。native成分9bit（Blue bits0..2、Red bits3..5、Green bits6..8）と表示RGB24を別々に10色分保持する。port52の背景・外周書込は表示色だけを変え、native成分を変えないという参照実装の区別を維持する。

| API | 契約 |
| --- | --- |
| `PAL-INIT ( palette -- )` | cold構築、全stateを消去してRESET |
| `PAL-RESET ( palette -- )` | graphic0..7を標準8色へ、表示背景/外周を黒、text有効・logical plane mask0へ。native8/9は保持 |
| `PAL-DIGITAL! ( value index palette -- )` | index0..7、value bit0Blue/bit1Red/bit2Green。高位bit無視、各成分0/7を保存 |
| `PAL-BACKGROUND! ( value palette -- )` | port52形式。bits6/5/4が背景R/G/B、bits2/1/0が外周R/G/B、bits7/3無視 |
| `PAL-LAYERS! ( value palette -- )` | raw53下位byteを保持 |
| `PAL-LAYERS@ ( palette -- raw53 )` | 合成callerへ渡すraw mask |
| `PAL-PLANES@ ( palette -- mask )` | `7 XOR ((raw53 >> 1) AND 7)` |
| `PAL-TEXT-ENABLED? ( palette -- flag )` | raw53 bit0が0ならTRUE |
| `PAL-COLOR@ ( index palette -- rgb )` | 表示色0..9、packed RRGGBB |
| `PAL-NATIVE@ ( index palette -- packed-brg9 )` | native成分0..9の非消費getter |
| `PAL-TEXT-COLOR ( index -- rgb )` | index0..7の固定8色。graphic palette変更から独立 |
| `PAL-TOKEN@ ( token palette -- rgb )` | graphic0..7、背景8、外周9、fixed text/CRTC16..23の色を解決 |

黒/青/赤/紫/緑/水色/黄/白はindex0..7。RGB値は各成分0または255であり、輝度やmonitor調整は行わない。モノクロ400行の前景はfixed CRTC領域、200行はgraphic領域を使う。[LAYERS.md](LAYERS.md) のtoken契約に従い、graphic0を書き換えても不透明text黒16は黒を保つ。

RESETのplane mask0は参照実装の `m_bitmap_layer_mask=0` に合わせたもの。raw53を借用するcallerへ渡せるよう、内部raw値は0E（text有効、3plane無効）で表現する。実機のreadback可能なport53が0Eへresetされることを主張しない。カラー描画はこのplane maskを無視する。[BITMAP.md](BITMAP.md) に適用範囲を記載した。

不正index/tokenは−9180、null/不正contextは−9181。値を保存する前に引数を検査する。getter/不正setterは状態を変えない。borrowed contextの実確保と寿命はcallerが保証する。アナログRGB更新は2457、token画像からRGBA8への変換と合成試験は2458、MAINのport52/53/54..5Bの時刻付き接続は後続のvideo timing作業で扱う。今回のAPIはCPU global latchを参照しない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/palette.fs
```

固定Sigma0.15.3で8,242 checks成功。8slot×全256digital値、全256背景値、全256raw53、native/表示色分離、fixed text/graphic0/背景の独立、2context、reset、前後guard、不正setterの全state保持を確認。人工データのみで、ROM/実機/host表示は使用していない。
