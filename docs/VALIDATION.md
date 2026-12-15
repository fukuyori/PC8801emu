# 実行版の確認と再検証（2026-12-15）

最初に試験へ使った参照チェックアウトの`zig-out/bin/sigma.exe`は、`--version`で**0.15.2**だった。固定Gitソース`1ebef4af1f6ae4713af9ce15a7d7a2860543969a`のVERSIONは0.15.3であり、ソースの版を実行ファイルの版として説明した記録を訂正する。初回試験の結果自体は保持し、固定ソースから作った実行ファイルで再確認した。

## 再検証に使った実行ファイル

- パス：本リポジトリの`.work/sigma-fixed/bin/sigma.exe`
- 実測`--version`：0.15.3
- SHA-256：`46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`
- 固定ソース：上記Gitリビジョンを`git archive`で取り出したもの。参照元の作業ツリーを変更していない。
- Zig：0.17.1、`zig build -Doptimize=fast`。機能は既定のフル構成、native-codeは既定off。配布パッケージは作成していない。
- OS：Windows 11、10.0.26300。CPU：AMD Ryzen 7 7700、8 cores / 16 threads。

ソースは`.work/sigma-fixed-source`、キャッシュは`.work/sigma-build-cache`、出力は上記のprefixへ置いた。ビルドコマンドはそのソースディレクトリで実行した。

```powershell
zig build -Doptimize=fast --prefix <リポジトリ>/.work/sigma-fixed --cache-dir <リポジトリ>/.work/sigma-build-cache
```

`git archive`の展開にはPythonの`tarfile.extractall(..., filter="data")`を利用できる。Windows標準tarで一部のUnicode文書名が展開できなかったため、今回のビルドではPythonで固定ソースを展開し直した。ビルドに必要なファイルは固定版の内容を使った。

## 固定実行版で確認した範囲

以下は2402の基盤統合時点の再検証記録。後続の機能追加で試験数や構造サイズが増えた場合は、各機能文書とtqueに追加結果を記録する。

| 系列 | 結果 |
| --- | --- |
| core（Z80・context・I/O） | 2720項目成功 |
| メモリ・2 CPU交互実行 | 3818項目成功 |
| D88・ZIP・破損入力 | 2775項目成功 |
| ROM layout/read/main/set | 74 + 275 + 207 + 333項目成功 |
| 私有ROM | 固定MAME形式8本の指紋とForth一式ロード成功 |
| 時刻・イベント・通知・制御・headless・再現性 | 21169項目成功 |
| FMレジスタ状態 | 2380項目成功 |
| FM変換表 | 67343項目成功、固定C++参照149004行exact、3破壊負例を拒否 |
| Python回帰 | 105試験成功 |

ROMを除く上記Forth assertionの合計は100205、人工ROMを含めると101094。C++参照の比較行数、Python試験数、実ROM8本は別の尺度として記載する。BASIC起動、FDC動作、実際の画面・音声、Linux/macOS実行の成功を示す結果ではない。

各実行の終了コードだけでなく成功完了行も照合した。`test-core.ps1`、`test-memory.ps1`、`test-disk.ps1`、`test-time.ps1`はこの方式で失敗・不完了を拒否する。現在の固定版を明示する例：

```powershell
$sigma = (Resolve-Path .work/sigma-fixed/bin/sigma.exe).Path
.\scripts\test-core.ps1 -Sigma $sigma
.\scripts\test-memory.ps1 -Sigma $sigma
.\scripts\test-disk.ps1 -Sigma $sigma
.\scripts\test-time.ps1 -Sigma $sigma
python scripts/test-rom-set.py --sigma $sigma
python scripts/check-local-roms.py --sigma $sigma --require
python scripts/check-fm-tables.py --sigma $sigma
python -m unittest discover -s tests -p 'test_*.py'
```

ソース基準0.15.3は今後の版を固定する互換性方針ではない。新しい実行ファイルで検証するときも`--version`とSHA-256を取得して、出典の版と実行版を区別する。
