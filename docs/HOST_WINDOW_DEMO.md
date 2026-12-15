# 人工palette/maskのnative window demo

`examples/host-window-demo.fs`は私有ROMや外部画像を使わず、人工paletteとbit7-leftのopaque maskからRGBA8を作り、[host-window adapter](HOST_WINDOW.md)でnative windowへ表示する。新規Forthコード（MIT）。bitmap/GVRAMの実装や機種のpaletteを代用するものではない。

## 起動と終了

PowerShell 7で次を実行する。実行ファイルの既定値は固定Sigma 0.15.3の`.work/sigma-fixed/bin/sigma.exe`。runnerは版0.15.3とSHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`を照合し、両方一致した場合だけログファイル作成とdemo process起動へ進む。照合した版・hashもログへ残す。

```powershell
pwsh -File scripts/show-host-window.ps1 -Height 200 -Frames 300 -DelayMs 16 -TimeoutSeconds 120
pwsh -File scripts/show-host-window.ps1 -Height 400 -Frames 300 -DelayMs 16 -TimeoutSeconds 120
```

既定は60frame・各frame間16msの相対wait・外部watchdog60秒。300frameの例は観察時間を長くするための指定で、処理時間も含むため実行秒数や60fps動作を保証しない。固定回数で終了するか、windowのXで早期終了する。キーeventは消費しないためQ/Escは終了キーにしていない。focusによる自動pauseも行わない。

`-Height`は200/400、`-Frames`は1..3600、`-DelayMs`は0..250、`-TimeoutSeconds`は1..300。`-Sigma`は同じ固定binaryの別配置を指定するための引数で、version0.15.3だけでなく上記hashとの一致も要求する。`-LogPath`を省略すると`.work/host-window-demo-200.log`または`-400.log`を上書きする。記録を残す確認には固有名を渡す。

```powershell
pwsh -File scripts/show-host-window.ps1 -Height 400 -Frames 300 -TimeoutSeconds 120 `
  -LogPath .work/host-window-observation-400.log
Get-Help scripts/show-host-window.ps1 -Full
```

runnerはrepository rootを基準にdemoと既定Sigmaを解決するため、他のcwdから絶対script pathで呼べる。子process用consoleは非表示で、Sigmaのnative GUIだけが表示対象。DISPLAY-WINDOWを明示し、terminal/Tkへfallbackしない。

Forthを直接呼ぶ場合は次の通り。fileを読み込むだけではwindowを開かず、WINDOW-DEMOの明示実行が必要。

```powershell
.\.work\sigma-fixed\bin\sigma.exe examples/host-window-demo.fs `
  -e "ALSO PC88-WINDOW-DEMO 200 300 16 WINDOW-DEMO BYE"
```

## 見えるはずの内容

- 上部は左から黒・青・赤・magenta・緑・cyan・黄・白の8本、各80pixel幅。
- 下部は灰色のchecker背景。左の白枠内部は**不透明な黒**、中央の白枠内部は**透明maskのpalette0**なのでcheckerが見える。
- 右側の48×48pixelの色付き四角が横へ動き、色も変わる。前の位置はcheckerへ戻る。
- 論理画像は640×200または640×400。integer fit、smooth無効で、window操作時の拡大はSigmaの表示機能に従う。

下部の枠中心は200modeならy124前後、400modeならy224前後。左のx40は黒、中央のx184はcheckerを確認できる。両方ともpaletteは0であり、maskで区別する。hostへ送る最終RGBAのalphaは全て255で、透明なnative windowを作る意味ではない。

## ログと失敗

最初の人工frameを提出した後、DEMO READYがheight・frame-limit・delay・submitted・painted-through・paint-waitを出す。paint-waitは最大100msのbackend描画待ち。FALSEでもphysical presentationの不成立を断定せず、提出と描画完了を別に記録する。

通常終了は以下の形。空白や数値は実行により変わる。

```text
DEMO READY height=200 frame-limit=300 delay-ms=16 submitted=... painted-through=... paint-wait=...
DEMO CLEANUP owner=0 binding=0 open=0 cleanup-error=0
DEMO DONE reason=limit attempts=300 uploads=... submitted=... painted-through=...
```

Xで終了するとreason=closed。attemptsは人工frameを送ろうとした回数、uploadsはRAM upload成功数であり、monitorへ提示されたframe数ではない。native側の初回黒image提出もあるため、submittedとattemptsが同じとは限らない。

Forthの正常・例外の両経路でHW-CLOSEを呼び、HOST-FRAMEとwindowの借用を解除する。失敗はDEMO FAILEDと元エラーを出し、成功のDONEを出さない。runnerはnative exit codeだけでなくREADY/DONE/clean cleanupを要求する。Sigmaが読込エラーでexit0となる場合も、完了印がなければ失敗にする。

外部watchdog超過はprocess treeを停止し、RUNNER TIMEOUTを記録して失敗にする。この場合Forth cleanupを実行できたとは扱わない。通常の例外cleanupと外部強制終了を混同しない。

## GUIを開かない検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe scripts/check-host-window-demo.fs
pwsh -File scripts/show-host-window.ps1 -CheckOnly -Height 200 -TimeoutSeconds 10
pwsh -File scripts/show-host-window.ps1 -CheckOnly -Height 400 -TimeoutSeconds 10
```

固定Sigma 0.15.3で人工画像・mock寿命63 checks成功。両heightの8色、黒と透明mask、checker、移動後mask復帰、frame上限、X相当のclose count、例外cleanupと保存callback復元を確認した。mockのREADY/DONEは実GUIの成功を示さない。

CheckOnlyは人工pixelsの準備と実Sigma子processのログ回収だけを行い、HW-OPEN/SHOWは呼ばない。両heightでDEMO PREPAREDのwindow-open=0、exit0、RUNNER COMPLETEを確認した。PowerShell構文解析と実Get-Helpも確認済み。

runner自身は一貫してphysical-presentation=not-verifiedと出す。OS画面の観察、backend描画完了、monitorのphysical presentationは別の証拠である。実行結果と利用者の表示確認は下記へ記録する。

## メインでの実行記録（2026-12-15）

200行、1800frames、33ms相対wait、watchdog150秒で実native経路を起動した。READYはsubmitted=2/painted-through=2/paint-wait=TRUE。83.762秒でreason=limit、attempts=1800/uploads=1800、最終submitted=1801/painted-through=1800、owner=0/binding=0/open=0/cleanup-error=0、exit0とRUNNER COMPLETEを確認した。非公開の実行ログは `.work/gui-observe-200.log`。終了前の最終送信1件が描画counterへ届いたとは主張しない。

Windows画面取得helperは `Computer Use native pipe is unavailable ... os error 2` で失敗し、2秒後の再試行とJavaScript kernel再初期化後も同じだった。よって**200行の見え方・実X終了・400行のnative表示は未確認**。利用者へ200行の表示確認を依頼した。両heightのCheckOnlyは成功済みだが400行のnative成功を意味しない。成果物/自動試験は2642、実表示の残項目は2643へ分離し、2627は全条件成立まで完了にしない。

その後、メインで400行も120frames/16msで起動し、READY submitted=2/painted-through=2/paint-wait=TRUE、5.731秒でlimit終了、uploads=120、最終submitted=121/painted-through=120、cleanup全0・exit0を確認した。

## 利用者による表示・X終了の確認（2026-12-15 15:52〜15:53 JST）

利用者が同じ固定Sigmaで両高さを起動し、ログを提示した。両方でREADY paint-wait=TRUE、owner/binding/open/cleanup-error全0、exit0、RUNNER COMPLETE。

| 高さ | 終了理由 | attempts / uploads | submitted / painted-through | 実行時間 |
| --- | --- | --- | --- | --- |
| 200 | closed | 666 / 665 | 666 / 663 | 31.090秒 |
| 400 | closed | 191 / 190 | 191 / 189 | 11.983秒 |

さらに、両高さの8色の帯、市松模様、黒の枠内と動く四角が正常に見えたことについて、利用者が「確認できた」と回答した。これを利用者による実画面の視認確認として記録する。メインの画面取得による観察や各最終frameのphysical presentation計測とは区別する。2643の確認条件を満たし、2627・2415のウィンドウ表示部分を完了できる。キー入力、focus/reset、実ROM画面、Linux/macOS表示は別の未実施項目である。
