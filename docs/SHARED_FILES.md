# Dropboxで受け渡すファイルの一致確認

GitHubへ登録しないROM・ゲーム・ディスク等は、Windowsの `C:\Users\n_fuk\Dropbox\.agent` とLinux・macOS側の `~/Dropbox/.agent` を使って受け渡す。両側Codexの共有フォルダへのアクセスは許可済みである。依頼・結果の扱いは [REMOTE_PROTOCOL.md](REMOTE_PROTOCOL.md) に従う。

[share-manifest.py](../scripts/share-manifest.py) は、明示されたファイルだけのサイズとSHA-256を記録し、相手側のファイルと比較する。ファイル内容を表示せず、再帰列挙・コピー・削除・Dropbox設定変更・リモート接続は行わない。

## 操作

`create` では入力元の `--root`、相対ファイル名の `--file`、出力先の `--output` を指定する。複数ファイルでは `--file` を繰り返す。出力先の親ディレクトリは先に用意しておく。

```powershell
python scripts/share-manifest.py create --root C:\Users\n_fuk\Dropbox\.agent --file PC8801emu/transfer-001/sample.bin --output C:\Users\n_fuk\Dropbox\.agent\PC8801emu\transfer-001\manifest.json
```

上記は操作例であり、実ファイルの転送やROMの検証を実施済みという意味ではない。対象ファイルが用意されてから実行する。

相手側では同期されたmanifestに対し、相手側の `--root` を指定して `check` する。

```sh
python3 scripts/share-manifest.py check --root ~/Dropbox/.agent --manifest ~/Dropbox/.agent/PC8801emu/transfer-001/manifest.json
```

同じmanifestを異なる絶対配置で使えるよう、manifestへ入力元の絶対ルートは記録しない。ファイル名はルートからの相対パスとし、区切りは `/` で保存する。Windowsの生成コマンドでは `\` の区切りも受け付け、保存時に `/` へ変換する。

## manifestと判定

```json
{
  "version": 1,
  "algorithm": "sha256",
  "files": [
    {
      "path": "PC8801emu/transfer-001/sample.bin",
      "size": 0,
      "sha256": "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
    }
  ]
}
```

これは空ファイルの形式例である。`files` は1件以上とし、同じ相対パスの重複、絶対パス、ドライブ指定、`.`・`..` を含むパスは拒否する。対象ファイルとルート内の途中ディレクトリがsymlinkまたはjunctionの場合も拒否する。通常のディレクトリではないルート、通常のファイルではない対象、読込中に変化した対象も成功にしない。

全ファイルのサイズ・SHA-256が一致した場合だけ `check` は `passed`、終了コード0を返す。欠落・サイズ不一致・ハッシュ不一致・不正manifest・入力エラーは `failed`、非ゼロ終了となる。相違は相対パスと理由で報告し、内容そのものは出力しない。元ファイルと同じパスへのmanifest出力は拒否する。

生成時は全対象の検査・ハッシュが終わってから、出力先と同じディレクトリの一時ファイルを書き、完成後に置き換える。途中で失敗した場合、既存のmanifestを部分的な内容で上書きしない。

## 同期完了の扱い

送信側でmanifestを作れたことや、Dropboxへファイルを置いたことだけでは、受信側への同期完了とはしない。受信側の `check` で全件一致を確認してから検証へ使用する。同期途中で失敗した場合は、その状態をメインへ報告し、同期が完了してから再確認する。

manifestに含めなかったファイルは確認対象外であり、受信側の余分なファイルを削除したり一致と認定したりしない。確認後にファイルが変わった場合は再検査が必要である。manifestは内容の一致を調べるためのもので、送信者の認証や電子署名の代わりではない。

実際のROMコピー・Dropbox同期・リモート確認は後続の専用タスクで行う。このツールの試験は使い捨ての非機密fixtureだけで実行する。

```powershell
python -B -m unittest discover -s tests -p test_share_manifest.py -v
```
