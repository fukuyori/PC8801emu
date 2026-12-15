# CRTC geometryと整数走査時刻

`src/video-time.fs`の`PC88-VIDEO-TIME`は、[CRTC](CRTC.md)のencoded geometryをcaller-owned snapshotへ変換し、[整数ns](TIME.md)でframe・scanline・帰線開始を求める独自Forth実装（MIT）。CPU、scheduler、I/O table、CRTC/DMA状態を変更せず、IRQ、イベント、描画、DMA転送、WAITは生成しない。

## 採用rateと参照差異

固定[MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)はOSC1=28636363Hz、OSC2=42105200Hzを各2分周し、CRTCへ渡す。`set_character_width(8)`により1raw character=8pixelsとする。

`XTAL`は[operator/でdoubleを保持](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/xtal.h#L43)するが、[device_t::set_unscaled_clock(const XTAL &)](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/device.h#L687)は`xtal.value()`を呼ぶ。valueは`u32(current_clock + 1e-3)`で、15kHz側の14318181.5は14318181へ丸められる。本実装はこのMAME整数rateに合わせる初版方針で、発振器の厳密な1/2の比や実測周波数を採用したものではない。

| monitor選択 | 元の比 | 採用pixel clock |
|---|---|---|
| 15 | 28636363/2 | 14318181Hz |
| 24 | 42105200/2 | 21052600Hz |

固定[QUASI88 initval.h](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/initval.h)は既定VSYNC=55.4Hz、[intr.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/intr.c)はCPU_CLOCK/VSYNC_FREQ_HZの整数state周期とVRTC_TOP=48/448を使う。この固定比方式は、本moduleのCRTC geometryから決まる周期と異なり採用しない。固定60Hzにも置き換えない。

## Geometryと境界

固定[MAME upd3301.cpp::recompute_parameters](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L770)の総量・visible areaの式を用いる。

```text
H = CRTC-COLUMNS          Z = CRTC-HBLANK-COLUMNS
L = CRTC-ROWS             V = CRTC-VBLANK-ROWS
R = CRTC-SCANLINES
Hvisible = H × 8         Htotal = (H + Z) × 8
Vvisible = L × R         Vtotal = (L + V) × R
framepixels = Htotal × Vtotal
```

原点はframeの表示先頭（line0/pixel0）。各lineのHvisibleからHtotalまでを水平blank、VvisibleからVtotalまでを垂直blankとする。Vblank開始はline Vvisibleのpixel0。pixel offsetはframe内0〜framepixels−1で、ちょうどframepixelsは次のframe indexのoffset0として扱う。

skipline bitはsnapshotへ保持するが、総量には二重乗算しない。固定MAMEのrecompute_parametersも総量にskipbitを使わず、描画行の進行で`R << skip`を使う。[update_hrtc_timer](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L740)はnext_xにm_hを使いcharacter widthを掛けない。本moduleはvisible areaのH×8をHblank境界として採用し、そのtimer実コードの全挙動と一致するとは主張しない。HRTCを実機で測定した結果でもない。

数学APIはencodedの全範囲、H=2〜129、L=1〜64、R=1〜32、Z=2〜33、V=1〜8を受理する。最大Htotal=1296、Vtotal=2304、framepixels=2985984で中間multiplierの上限が定まる。H>80等を受理するのは安全に式を計算できるという意味で、実機の有効設定や[描画module](TEXT.md)の許容geometryを広げるものではない。40/80桁のglyph表示設定はraw Hと別で、raw H=80なら両方ともHvisible=640。

## APIとsnapshot

| API | スタック／契約 |
|---|---|
| `VT-INIT` | `( context -- )`。`/VIDEO-TIME` bytesを初期化。未設定状態 |
| `VT-CONFIG` | `( crtc khz origin-ns context -- )`。CRTC geometryと15/24選択、非負originを検査してsnapshot。失敗では以前のcontext全bytesを保持 |
| `VT-FRAME-AT` | `( index context -- ns )`。frame indexの先頭 |
| `VT-LINE-AT` | `( index line context -- ns )`。同frameのscanline先頭 |
| `VT-HBLANK-AT` | `( index line context -- ns )`。同scanlineのHblank開始 |
| `VT-VBLANK-AT` | `( index context -- ns )`。同frameのVblank開始 |
| `VT-PIXEL-AT` | `( index pixel-offset context -- ns )`。任意のframe内pixel offset |

公開offsetは`VT>ORIGIN/HZ/HVISIBLE/HTOTAL/VVISIBLE/VTOTAL/FRAME-PIXELS/SKIP/FORMAT/READY`。FORMATは元の5bytesのコピー。borrowed CRTCへのポインタを持たず、後でCRTCが変更・resetされてもsnapshotは自動更新しない。変更を反映するにはCONFIGし直す。二つのcontextは独立したorigin/geometryを持てる。INIT直後のtimestamp要求は未設定エラー。

VE=0でもgeometryの数学は有効。純粋計算なので、表示を有効にしたりVRTC信号やIRQを発生させたりはしない。現在のCRTC commandがRESETでparameter受領数が4未満ならCONFIGを拒否する。MAMEがparameter3（4個目）の受領時に再計算する点に合わせ、4個目以後は属性parameter未受領でも計算できる。

既存CRTC stateには「過去のRESETが途中で別commandへ切り替わった」という履歴がないため、CONFIGだけでその履歴を検出できない。callerは最後に完成したgeometryを選び、RESET途中でSTART等を送っただけの不完全なformatを完成と推測してCONFIGしてはならない。後続I/O observerのrebaseは、parameter3の受領完了など明確な成立点で行う必要がある。VT-CONFIG自身はパーサ履歴を補わない。

## 累積計算とoverflow

各時刻は次の絶対式から計算する。

```text
origin + floor((index × framepixels + pixel-offset) × 1000000000 / pixel-clock)
```

index×framepixelsを先に64bitへ切り詰めず、indexとframepixels×10^9の128bit積をPC88-TIMEのUM*/UM/MODで割る。offsetの積も商と剰余へ分け、両方の剰余の和がpixel-clock以上なら商へ1を繰り上げる。`floor(framepart)+floor(offsetpart)`だけでは1ns早くなる場合があるため、剰余を捨てない。丸め済みの1frame時間を繰り返し足す方式でもない。

framepixels×10^9は最大2985984000000000でsigned64内。実際の128bit積、商のsigned上限、商同士・carry・originの加算をそれぞれ検査する。有効なframe先頭でも、同frameの後ろのlineがsigned上限を超える場合はその要求を拒否する。時刻をwrapさせない。

エラーは`VT-STATE-ERROR`（−9050、null/未初期化/未設定）、`VT-CONFIG-ERROR`（−9051、15/24以外または現在のRESET parameter不足）、`VT-INDEX-ERROR`（−9052、line/offset範囲外）。負origin/indexや時刻overflowはPC88-TIMEの`TIME-RANGE-ERROR`（−8840）を返す。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/timing.fs
```

固定Sigma 0.15.3、325756 checks成功。人工CRTCで40/80桁×20/25行×200/400pixelを設定し、全scanlineの先頭/Hblank/Vblank、各組合せ20000frameの累積時刻と位相offsetを独立した整数式へ比較する。代表テストのblank値は次のとおりで、実ROMから採取した値とは扱わない。

| pixel高さ／行数 | Htotal | Vtotal | Hblank characters Z | Vblank rows V |
|---|---|---|---|---|
| 200／20 | 896 | 260 | 32 | 6 |
| 200／25 | 896 | 256 | 32 | 7 |
| 400／20 | 848 | 440 | 26 | 2 |
| 400／25 | 848 | 448 | 26 | 3 |

128bitを要する100万frame、剰余carryで1ns変わる境界、signed最大付近の最後のframe・次frame・offset・origin overflow、encoded最小/最大、skipbit非二重反映、VE無関係、2context、RESET parameter途中、失敗時の全context不変も検査する。実機周波数、CRTC pin波形、event配送、画像の再現は未検証。

2463では計算を再実装せず、既存の整数時刻APIと時刻付き設定epochを照合した。[VIDEO_TIMING_ACCEPTANCE.md](VIDEO_TIMING_ACCEPTANCE.md)に対象HEAD、固定実行版、10本338434 checksの結果、15/24kHz帯presetとpixelclockの区別、およびHRTC波形・DMA競合・wait・走査画像を含まない受入範囲を記録する。
