# CRTC走査・帰線周期の受入照合（2463）

2463は既存実装と試験を照合して受け入れた作業であり、周期計算を重ねて実装していない。照合対象HEADは`737dba20536efb029f1a774fc2cb68e9c6207fe9`。runtime/testsはこの作業で変更していない。

検証実行版は`.work/sigma-fixed/bin/sigma.exe`、実測version **0.15.3**、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。固定Sigma source Gitは`1ebef4af1f6ae4713af9ce15a7d7a2860543969a`である。

## 受入項目と既存成果物

| 項目 | 実装・独立試験の証拠 |
|---|---|
| CRTC geometryからframe/line/Hblank/Vblank算出 | [video-time.fs](../src/video-time.fs)のVT-CONFIG、VT-FRAME-AT、VT-LINE-AT、VT-HBLANK-AT、VT-VBLANK-AT。Htotal=(H+Z)×8、Vtotal=(L+V)×R、origin+floor((index×framepixels+offset)×10^9/pixelclock)。[timing.fs](../tests/crtc/timing.fs)のTEST-STANDARDS/TEST-RAWで8標準geometryの全scanline、encoded最小/最大、skip非二重乗算を検証 |
| rate・累積端数・overflow | 15/24はmonitor走査帯のpreset（kHz）であり、pixel clockはそれぞれ14,318,181Hz/21,052,600Hz。timing.fsのTEST-LONG-AND-CARRY/TEST-ERRORSで100万frame、剰余carryによる1ns、signed上限、origin/offset overflow、2contextを検証 |
| RESET途中とP3成立時のepoch | [video-io.fs](../src/video-io.fs)はMAIN OUT開始CYCLESをns markerへ変換し、成功後hookへ渡す。[video-control.fs](../src/video-control.fs)はRESETのP3（4個目）完了でVT snapshotを作り、raw操作とtimingを同slot/class1/device0で通知。P3前は旧geometry、RESET/START/P1/MASKはSHADOW。[control-io.fs](../tests/crtc/control-io.fs)のTEST-REAL-OUT-INと[frame.fs](../tests/crtc/frame.fs)のTEST-CPU-FORMATで実OUT marker51Tを新originとして適用 |
| monitor変更と未完成formatの分離 | VCTL-RATE!はVCTL-TIMING-ATから最後の確定geometryをコピーし、pixelclock/originだけ変更。control-io.fsのTEST-PARTIAL-RATEで、途中P0/P1の幅・行数を混ぜず、P1のBは別に保存することを検証 |
| pending選択・旧期限・世代 | control-io.fsのTEST-PENDING-SELECTIONがmarker前後、同時刻の最新serial、cancel/旧generation除外を検証。[control.fs](../tests/crtc/control.fs)のTEST-LATE-AND-TIEが旧class0 edge→同時刻class1再設定の順と遅配originを検証。[control-raw.fs](../tests/crtc/control-raw.fs)のTEST-ROLLBACKはraw P3後のtiming登録失敗時に同slot操作を復元 |
| backendとfrontの適用境界 | [video-state.fs](../src/video-state.fs)の独立CRTC/DMAと不変poolにより、未来MAIN queryだけ数学viewを選択する。[control-sync.fs](../tests/crtc/control-sync.fs)/frame.fsがCPU aheadの将来設定を過去backendへ混ぜず、status readの遡及不可、reset/rebindを検証 |

P3・monitor変更は新しい原点を持つepochとしてREBASEする。旧geometryの期限を通知markerより前に消去せず、global min NOWの配送順で新epochへ切り替える。FRAME/点滅counterとphaseをgeometry変更だけで初期化せず、[VIDEO_CONTROL.md](VIDEO_CONTROL.md)の独立counter契約を維持する。

## 参照元と採用方針

固定MAME `922fe7634458e210f17941c021cf597fa391323e`の[upd3301.cpp::recompute_parameters](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L770)の総量・visible areaと、[pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)の発振器/CRTC設定を採用する。15kHz帯presetの元発振器比は28,636,363/2、24kHz帯は42,105,200/2。15kHz側の14,318,181.5HzはMAMEのdevice clock `u32`変換に合わせて14,318,181Hzとする。整数化と128bit計算の根拠は[VIDEO_TIME.md](VIDEO_TIME.md)に記録済み。実測pixelclock、固定60Hz、厳密な半整数発振器モデルへ変更したものではない。

非採用の比較元QUASI88は版を区別する。固定[`b74475c0ad245b2f45cbd1737f9223f175dc3152`のintr.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/intr.c#L43)はVRTC_TOP=48/448。一方、許可済みローカル`D:/home/source/c/quasi88`のGit `19898729564def241def40c663c4d78759dad203`、`src/intr.c` L47..64では有効な`#if 1`側が47.8/448、400/448、0.2/448で、48/448は`#else`側にある。同ローカル`src/initval.h` L10は55.4Hz、`src/intr.c` L140..141はCPU_CLOCK/VSYNC_FREQ_HZから整数state周期を作る。これらの固定VSYNC比モデルをCRTC geometry由来の周期へ混ぜない。差異は非採用参照の区別であり、採用方針を変更する判断ではない。

## 再実行コマンドと結果

PowerShellでリポジトリrootから実行した。各processのexit0と、唯一の`N checks, 0 failures`完了行を照合した。単にprocessが終了したことだけで成功としない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
Get-FileHash .\.work\sigma-fixed\bin\sigma.exe -Algorithm SHA256
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/timing.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/clock.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-pool.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-io.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-raw.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-sync.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/video-state.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/io.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/frame.fs
```

| 試験 | checks | failures |
|---|---:|---:|
| timing.fs | 325756 | 0 |
| clock.fs | 4209 | 0 |
| control.fs | 90 | 0 |
| control-pool.fs | 118 | 0 |
| control-io.fs | 6065 | 0 |
| control-raw.fs | 77 | 0 |
| control-sync.fs | 65 | 0 |
| video-state.fs | 890 | 0 |
| io.fs | 976 | 0 |
| frame.fs | 188 | 0 |
| 合計10本 | **338434** | **0** |

一部試験はCPU時刻を人工的に到達境界へ進めて配送を検査する。実OUT/IN列を用いる試験と区別し、全期間を実CPUで連続bootした証拠とはしない。全データは人工CRTC設定・人工字形/転送fixtureであり、実ROMからの採取ではない。

## 非受入範囲

- Hblankはvisible H×8から求めた**数学境界**。固定MAMEのupdate_hrtc_timerはm_hを8倍しないため、そのtimer全挙動との完全一致や実機HRTC pin波形は保証しない。
- line/Hblankごとのscheduler eventは生成しない。既存clockはVblank/frame-endの期限を配送する。
- DMA競合（2464）、VRAM wait（2465）、走査線ごとの画像再現（2466）は未受入であり、この作業では実装・検証していない。
- 実機周波数測定、pin波形、実ROM描画、全機械boot、命令内の全bus同時順序は未確認。既済INの返値を遡及修正できない命令粒度の制約は残る。

以上の範囲で、2463の「CRTC設定から走査・帰線の周期を算出」は既存成果物による受入対象とする。
