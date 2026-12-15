# リモート連携の実測結果

## Linux: 2026-12-15

対象は `fuk@192.168.12.12`、作業先は `~/source/forth/PC8801emu`。

- 作業先は変更のない未コミットのGitリポジトリだった。メインが公開済みのorigin/mainをfetchし、追跡するmainへ配置した。既存ソースのリセットや上書きはしていない。
- 検証対象コミットは `0494e5e07e79ef55ab922623c88a7719550fe931`。Codex実行前後とも一致し、Gitの変更はなかった。
- OSはLinux `7.0.0-48-generic`、x86_64。Codex CLIは `0.177.4`、Pythonは `3.14.4`。
- Windows共有先の `PC8801emu/pc88-linux-2497-20261215T012643Z/` に非機密のprobeとマニフェストを置いた。
- Dropbox同期後、Linuxで明示1ファイルのサイズ・SHA-256検査が成功した。
- `scripts/remote-codex.py` からLinux側Codexへ、同じ検査と共有先への返信を依頼した。2つの検証が終了コード0で成功し、結果JSONを回収した。
- Linuxからの返信がWindows側へ同期され、メインが要求した内容との完全一致を確認した。相手側自身の報告にあるWindows受信未確認は、その後メインで確認した。
- tque更新・コミット・プッシュはWindows側メインだけが行った。

依頼・結果・イベント・stderr・probe・返信は共有フォルダに保存し、生の診断資料をGitへ登録しない。ROMは受け渡していない。

これはSSH・Codex依頼/結果回収・Dropbox往復の確認である。SigmaでのLinux実行、GUI・入力・実際の音声、macOSの接続成功を示す結果ではない。
