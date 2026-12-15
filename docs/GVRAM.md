# GVRAMの物理プレーンと画素

`src/gvram.fs` は3×16KiBの物理GVRAMを借用する独自MITコード。固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc8801.cpp::draw_bitmap/screen_update](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) にあるplane stride、行80byte、bit7左端という仕様事実を参照した。原本はBSD-3-Clause、Angelo Salese。コード・コメントの転載や逐語翻訳は行わない。

`PC88-GVRAM` vocabulary、`/GVRAM` は3cells。`GVRAM-INIT ( address bytes gvram -- )` は49152byte以上の領域を借用し、先頭49152byteを3つのplaneとして使う。INITでデータを消さない。contextがこの使用領域へ重なる場合は拒否する。実際の確保領域・寿命はcallerの責任。

| API | 契約 |
| --- | --- |
| `GVRAM-BYTE@ ( offset plane gvram -- byte )` | plane0..2、offset0..16383 |
| `GVRAM-BYTE! ( value offset plane gvram -- )` | value下位8bitを保存 |
| `GVRAM-BIT@ ( x y plane gvram -- bit )` | 各planeの論理640×200内の0/1 |
| `GVRAM-BIT! ( flag x y plane gvram -- )` | 非ゼロset、0clear。他の7bitは保持 |
| `GVRAM-COLOR@ ( x y gvram -- index )` | plane0/1/2のbitをbit0/1/2へ合成した0..7 |

論理pixelのbyte offsetは `y×80 + floor(x/8)`、maskはbit`7−(x mod8)`。最大可視offsetは15999で、plane末尾384byteはraw APIから読み書きできるが、640×200のpixel座標からは参照しない。RGBへの色変換、400行のplane切替、表示enable/mask、frame生成、テキスト合成は後続2453〜2455で扱う。

既存CPUのbank選択とは独立した物理view。`GRAPHICS-RAM GVRAM-BYTES ctx GVRAM-INIT` とすればMAINが選択する各bankと同じbackingを参照する。getterがCPU bankを切り替えたり、ROM mappingを書き換えることはない。callerが別領域を借用すれば独立した機器として試験できる。bitmap自体はROMを必要としない。

null/未初期化contextは−9120、不正plane/offset/座標・不足容量・contextとの重複は−9121。失敗前に検証し、byte書込やcontext構築を途中まで行わない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/gvram.fs
```

固定Sigma0.15.3で241,678 checks成功。全49152物理byte、全256byte×3plane×可視両端のbit向きとbit変更、全128000可視pixelを独立除算式で比較した。別contextの非混在、末尾paddingのrawアクセス、MAINのC000/FFFFと各GVRAM bankの双方向共有、失敗時のcontext保持を含む。人工メモリのみを使い、実ROM・frame表示・palette・実機は未確認。
