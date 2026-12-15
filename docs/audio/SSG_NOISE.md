# SSG noise

`src/audio/ssg-noise.fs` は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の `ymfm_ssg.cpp` のnoise counterとLFSRをForthへ移したBSD-3-Clause派生。Copyright (c) 2021, Aaron Giles、条件と免責全文はソース先頭および `vendor/ymfm/LICENSE` に保持する。独自配置と借用APIはMIT。

`PC88-SSG-NOISE` vocabulary、`/SSG-NOISE` は4cells。`SSG-NOISE-INIT ( raw16bytes noise -- )` は既存OPNと同じraw registerを借用し、count0/state1で構築する。`SSG-NOISE-RESET ( noise -- )` は同じ初期状態へ戻し、raw registerには書き込まない。

`SSG-NOISE-CLOCK ( noise -- )` はSSG engine 1tick。countを増やし、`count/2 >= (reg6 AND 31)` かつ `count != 1` ならcountを0へ戻し、17bit状態を右へ1bit動かし、元bit0 XOR bit3をbit16へ入れる。period0/1はどちらも2tick間隔。period変更ではcountを保持し、短くした場合は次tickに一度だけ更新する。

`SSG-NOISE-COUNT@`、`SSG-NOISE-STATE@`、`SSG-NOISE-BIT@`、`SSG-NOISE-PERIOD@` はいずれも `( noise -- value )`。現在bitを `SSG-FIXED-OUTPUT` の第1引数へ渡す。toneとnoiseのclockはcallerが各1回ずつ進める。null/未初期化contextはSSG共通−9070。借用sourceの寿命・領域・非重複はcallerの責任。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/ssg-noise.fs
python scripts/check-ssg-tone.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3でnoise単体655,882 checks、tone回帰61,458 checksが成功。raw reg6の全256値×512tickを独立の加算式で照合し、17bit LFSR全131,071状態の列と途中で初期値へ戻らないことを確認した。途中period変更、reset、独立context、失敗時不変を含む。

既存tone3件とnoise1件、計14,336標本×3channelが固定native ymfm波形と整数exact一致。noise単体は8,192標本。位相移動・正規化・許容誤差は0、12負例を拒否した。参照metadata/hash連鎖を確認し、報告 `.work/ssg-tone/result.json` に実装/検査器hashを保存する。

noiseの更新間隔と音声波形の繰返し周期は異なる。新規構築から時刻0に最初のengine tickを実行するソフトウェア参照であり、実機の電源投入位相を保証しない。dividerと標本保持は比較adapterにあり、runtime時刻接続・EG・PCM混合・host音声は後続。
