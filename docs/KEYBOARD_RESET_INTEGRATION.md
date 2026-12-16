# focus・reset・closeの自動結合試験（2726）

`tests/keyboard/reset-lifecycle.fs` は人工native providerと実ForthのKR/KL/KIP/KI/KIO/HW経路を結合する。ウィンドウのopen/closeだけをmockし、入力はUS physical profile、リセット後の確認は実MAIN CPUのIN命令で行う。実GUI操作の確認はこの試験と別である。runtime変更はない。

## 試験する一連の操作

1. かな・Caps ONとA/左右Ctrl保持を作り、focus喪失相当のkind2 releaseを配送する。momentaryは解除され、かな・Capsは保持される。
2. 未読の短打履歴と、現在のphysical held bitmapを別に用意する。KR-PREPAREはnative queueを読まず、自分の入力だけを停止・解除する。別ownerの予約eventは6field全byteが不変。
3. 別eventはそのownerから取消し、callerがSCHED-RESETでCPUを再初期化する。reset後に新しい別ownerのeventを予約してからKR-REARMする。
4. atomic snapshotで現在のA/Shift/左右Ctrlを反映し、かな・Capsは物理scanがheldでもOFFにする。全256 physical bitとnative snapshot bufferを比較する。古い未読短打はackされ再配送されない。US profile pointer、KI/PUMP/KIO/KLの新generation一致、全入力bindingとwindow owner保持を確認する。
5. 実MAIN INはrow2=FD（A）、row8=3F（Shift/Ctrl、かなOFF）、row10=FF（Caps OFF）。全front/backend matrixも一致する。callerのCONTINUE後に新しい別eventが元のoccurrence/payloadで1回だけ配送される。
6. 通常のB press/releaseと新しいF6 tapを配送し、再focus相当のA/GRAPH release後も新しくONにしたかなが保持されることを実MAIN INで確認する。
7. KL-CLOSE成功では入力pendingとglobal KI/KIO/HW binding/ownerが0、両matrixが全up、window OPENがFALSEとなる。
8. 同じreset経路の後でnative closeを意図的にthrowさせる。元error−7792とstage3、window owner/OPEN保持、入力binding0を確認し、callerが明示的に再CLOSEするとnativeをもう一度呼んで後始末を完了する。成功retry後も最初のerror診断を保持する。

各境界でCPU/scheduler/KI/KH/KN/pump/KL/KR guardの解除を確認する。fixtureの初期化時にglobal stateを直接清掃する箇所は、mock環境だけの準備であり、アプリケーションのreset手順として使わない。

## 結果と未実施

基点 `7dcc208d63396d265e24ddf3ce45bb3c64b67bcb`。Windows PowerShellと固定Sigma0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）を使用。

- 新規reset-lifecycle：707 checks、0 failures。repo直下とtests cwdから成功。
- 既存reset：92 checks、0 failures。
- 既存lifecycle：262 checks、0 failures。
- 完了行・未知ワード/再定義警告なし・最終DEPTH0・`git diff --check`成功を確認。

実ウィンドウfocus、OSからの現在physical取得、実際のnative close、Linux/macOS実操作は未実施。実GUIログの結果はメインの別記録へ分ける。Ctrlの既受け入れ済み実操作確認をやり直す試験ではない。

## メインの再検証と操作確認用画面

メインが両cwdで707 checksを再実行し、別ownerの全event field保持、実MAIN IN、失敗closeの明示再試行をソースと照合した。`tests/keyboard/lifecycle-demo.fs` は下記の実際のdemoループへ人工native providerを接続し、F6/F7→F9→Esc、snapshot、描画時の通常キー保持とtoggle OFF、closeとprovider復元を48 checksで検証する。こちらも両cwdで成功。キーボード全15本はリポジトリ直下で計10,731 checks、0 failures。未知ワード・再定義警告なし。host windowの既存lifecycle 84 checks、upload 183 checksも成功。

`examples/keyboard-lifecycle-demo.fs` はROMを使わないキー行列確認用画面で、F9はこの画面のCPU/入力をリセットする。製品全体のリセットを実装したという意味ではない。リポジトリ直下のPowerShellで、固定Sigmaへ次の内容のForthファイルを渡す。

```forth
INCLUDE ./../examples/keyboard-lifecycle-demo.fs
ALSO PC88-KEYBOARD-LIFECYCLE-DEMO
6000 KEYBOARD-LIFECYCLE-DEMO BYE
```

上のファイルを `.work/keyboard-lifecycle-run.fs` とした起動例：

```powershell
& .work/sigma-fixed/bin/sigma.exe .work/keyboard-lifecycle-run.fs
```

- F6でかな、F7でCapsをONにし、F9で両方OFFになることを確認する。
- AやShiftを押し続けてF9を押し、リセット直後もその通常キーが行列へ反映されることを確認する。
- Aを押した状態で別ウィンドウへ移り、momentary解放とtoggle保持を確認する。
- Escまたはウィンドウの閉じる操作で終了する。最大6000描画フレームでも自動終了する。

標準出力の `LIFE RAW` は最大256件、`LIFE SNAPSHOT` と `LIFE RESET` は再取得・再構築、`LIFE STATE` は行列状態、`LIFE CLEANUP` は残owner/binding/pending・終了stage・例外を示す。

2026-12-16、固定実行ファイルから実画面を起動し、`FORTH/Sigma graphics` ウィンドウと `LIFE READY` を確認した。ただしComputer Useのアプリ操作は自動承認レビューにより `Computer Use was not approved to use FORTH Sigma` と拒否された。実キー入力・focus移動・通常終了は未検証。起動した自分のPID 34828が固定実行ファイルと一致することを確認し、PowerShellから停止して後始末した。これはGUIの終了試験結果に数えない。自動試験で使うmock結果も実GUI結果とは区別する。

同日11:54 JST、レモンから対象アプリ操作の明示許可（「OK」）を受けて再起動した。新しいウィンドウと `LIFE READY` は確認できたが、Computer Useは同じエラーで再び拒否した。利用者の許可は取得済みであり、残る障害はツール側のアプリ操作拒否である。同じ許可を再度求めない。PID 44004も固定実行ファイルとの一致を確認して停止した。実GUI検証は引き続き未実施。上記手順による利用者の手動確認、または操作ツールが対象アプリを操作できる状態になった後の再検証が必要。
