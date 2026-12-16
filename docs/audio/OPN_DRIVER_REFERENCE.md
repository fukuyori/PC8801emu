# OPN driverと固定ymfmの結合比較案（2665）

## 比較対象

固定参照は `docs/audio/REFERENCE.md` のymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`、YM2203、MAX fidelity、初期scale6、clock 3,993,600 Hz。既存の `scripts/render-ymfm.py` と `tests/audio/reference/render.cpp` を検証専用oracleとして使い、原本は変更しない。Forth側は実OTB→OC journal→`OB-REPLAY`→OD native/timer予約の経路を通す。`opn-driver-delivery.fs` の直接FM部品比較だけでは原本との結合比較の代用にならない。

## 時刻・出力の対応

共通入力fixtureをJSON suiteとForth用イベント列へ展開する。各イベントは chip CLK、操作（ADDRESS/DATA/WARM）、byte値、DATA選択addressを持つ。4clock刻みのYMFM出力列から、native更新CLKに対応する `fm` 整数値を選び、Forthの `OD-DAC@` と符号付き値を完全一致で比べる。scale6のnative更新は72 chip CLK間隔。時刻0はraw設定を済ませてから最初のnative/sampleを行い、後続イベントは期限処理→同CLK raw→nativeの順を共通契約とする。位相ずらし、振幅正規化、許容誤差は使わない。

状態列はrawごとのbackend `OB-SEQUENCE@`、selected address、timer deadline/status、native tick/index/次CLK、held DACを記録する。原本ログから比較できるレジスタ読出し、timer登録/取消/満了、IRQ、BUSYと照合し、ymfm public APIで直接観測できない内部状態は同一性を主張しない。FM stateの最終照合はnative出力列と既存の全FM byte対直接FM部品回帰で補完し、内部構造を原本と無理に対応付けない。

## fixture構成

- **short**: scale6、FM patch設定、KEY ON、数十native更新、DATA変更、DATA 39でTimer Aを起動・停止。raw sequenceとnative出力、timer期限/statusを全行比較する。
- **long**: 同じ決定的patchを使い少なくとも1024 native更新を連続し、短いraw列を途中に含める。全native出力を比較し、開始と終了だけの一致では済ませない。
- **two-context**: 同一scheduler上の独立したfront/backend/control/driverを交互にclockし、一方だけ異なるpatch/raw列にする。各contextの出力列を単独oracle caseと比較し、交差汚染がないことをbyte単位で確認する。
- **CPU time**: CPU I/O前後のSCHED時刻・CPU cycleとOTBに保存されたCLK/stampを出力し、4clock/CLK→floor ns変換と前後差を検査する。単なる指定CLKのrecord試験でCPU経過を代用しない。
- **negative**: clock逆行、現在scheduler時刻より過去のraw、同CLKでclass順序が戻る入力を注入する。拒否errorと、拒否前後のbackend/driver/queue/journal全byte・serial/countを比較する。

## 実行・成果物

固定原本生成はPowerShellから行う。fixture実装後は例として次を使う。

```powershell
$zigPath = (Get-Command zig).Source
python scripts/render-ymfm.py --suite tests/audio/opn-driver-reference-cases.json --output-dir .work/opn-driver-reference --zig $zigPath
python scripts/check-opn-driver-reference.py --sigma .work/sigma-fixed/bin/sigma.exe --reference-dir .work/opn-driver-reference
```

checkerはreference suite/case hash、原本revision、oracle/Forth executable hash、Sigma version、入力列、全比較数、negative数をJSONへ記録する。出力・一時ファイルは `.work/opn-driver-reference/` 内に限定する。

既存回帰として `opn-driver-boundaries.fs`、`opn-driver-delivery.fs`、`opn-driver-raw-replay.fs` と、固定ymfm比較器 `check-opn-phase.py`、`check-opn-timer.py`、`check-opn-timed-bus.py`、`check-fm-channel.py` を実行する。後者は部品/バス比較であり、結合出力比較の成功数へ混ぜない。

## 限界

比較は固定ymfmというソフトウェア参照との一致であり、実機アナログ出力の保証ではない。今回の対象はFM native DACとdriverが所有するbus/timer/phase状態。SSGの波形/resampling、PIC gate、host PCM、実ROM/ゲーム音声、自然時間の無期限運転は含めない。C++ oracleは検証専用で、実行時エミュレーションには組み込まない。
