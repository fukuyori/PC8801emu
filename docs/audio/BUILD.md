# 検証専用ymfmの取得とビルド

## 用途と固定原本

このC++プログラムはForth音源を検証するためのオフライン参照であり、エミュレータの実行版へ組み込まない。ROM・ゲーム・実際の音声デバイスは使用しない。現段階で実装したのはリンク・初期化・最小発音を確かめるsmoke testで、JSONの全ケースを実行するイベント生成器は後続タスクで実装する。

参照は[REFERENCE.md](REFERENCE.md)のymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。`vendor/ymfm/`には、未改変の9ソースファイルと原本の`LICENSE`を保存する。`manifest.json`には固定リポジトリ・リビジョン・各取得URL・SHA-256・Git blob SHA-1・用途・ライセンスを記録する。全ソース冒頭のBSD-3-ClauseとAaron Giles氏の著作権表示を保持する。

取得と検査にはPython標準ライブラリだけを使う。追加のPythonパッケージや外部音源ライブラリは導入しない。

```powershell
python scripts/snapshot-ymfm.py --help
python scripts/snapshot-ymfm.py
python scripts/snapshot-ymfm.py --verify
```

通常実行は固定SHAの9ソースと`LICENSE`だけをGitHubから取得する。すべての内容とライセンスを検査してから保存し、既存の原本と異なる内容は勝手に上書きせず失敗する。`--verify`はネットワークや書込みを行わず、保存済みマニフェストに対する各ファイルのSHA-256・Git blob・出典・ライセンスを再検査する。

## ビルドと実行

Python 3とZigが必要。今回動作確認したPythonは3.14.3である。ZigのC++フロントエンドを使用し、実際のバージョンを各実行結果に記録する。将来のZigバージョンを固定する方針ではない。

```powershell
python scripts/test-ymfm-reference.py --help
python scripts/test-ymfm-reference.py
python scripts/test-ymfm-reference.py --zig D:/path/to/zig.exe
```

Linux・macOSでも同じPythonスクリプトを使う。ZigがPATH上にないときは`--zig /path/to/zig`で指定する。ただし、この段階で確認した実行環境はWindowsだけである。

ヘルパーが実行するコンパイルコマンドは、リポジトリルートから見て次の構成。Windowsの出力には`.exe`を付ける。

```text
zig c++ -std=c++14 -O2 -I vendor/ymfm/src
  tests/audio/reference/smoke.cpp
  vendor/ymfm/src/ymfm_opn.cpp
  vendor/ymfm/src/ymfm_ssg.cpp
  vendor/ymfm/src/ymfm_adpcm.cpp
  -o .work/ymfm-reference/smoke.exe
```

上記の改行は説明用。スクリプトはシェル文字列ではなく引数配列で起動し、コンパイラの実パスと完全なコマンドを表示・記録する。`ymfm_fm.ipp`は`ymfm_opn.cpp`から読み込むため単独コンパイルしない。ADPCMは同じ翻訳単位に含まれる別OPNチップのリンク依存であり、smokeで生成する機器はYM2203だけである。

生成物、実行結果、Zigのグローバル/ローカルキャッシュ、一時ファイルはすべて`.work/ymfm-reference/`へ置く。スクリプトは`ZIG_GLOBAL_CACHE_DIR`、`ZIG_LOCAL_CACHE_DIR`、`TEMP`、`TMP`、`TMPDIR`をその配下へ向ける。解決後のパスがリポジトリ外へ出る設定は拒否する。`.work/`はGitの除外対象。

## 実際に検査する内容

`smoke.cpp`は次の3点を実行し、失敗時は非0で終了する。

1. リセット直後のFM+SSG3出力が0で、MAX fidelityの標本レートが998,400 Hzであること。
2. SSG Aの周期値32・固定音量15・ノイズ無効で、Aが0と16382の両方を出力し、FM/B/Cへ漏れないこと。
3. FMのAlgorithm 7でO1だけをKEY ONし、FMが非0を出力し、SSG3出力へ漏れないこと。

ここでは厳密な周期・FMの波形・envelope段階・タイマー・IRQ・BUSYを検査しない。タイマーを開始しないので、smokeの`ymfm_interface`は既定実装を使う。後続のイベント生成器では[REFERENCE.md](REFERENCE.md)に従い、タイマー・BUSY・IRQ・I/Oのコールバックを実装する必要がある。

成功時の標準出力には次のJSONを含む。

```json
{"fm_tone": true, "reset_silent": true, "sample_rate": 998400, "ssg_tone": true}
```

`.work/ymfm-reference/smoke-result.json`に、コンパイラの場所・バージョン、コマンド、OS/CPU情報、参照リビジョン、マニフェストSHA-256、検査結果を保存する。コンパイル上限は240秒、smoke実行上限は30秒とし、停止したままの状態を成功と扱わない。

## 確認結果

2026-12-15にWindowsのPowerShellから、Python 3.14.3、Zig 0.17.1で取得・検証・コンパイル・smoke実行が成功した。`--help`の実出力も確認した。10原本のGit blobが固定リビジョンのGitHub APIと一致すること、使い捨てコピーの1バイト変更を検査器が拒否すること、リポジトリ外への出力先を拒否することも確認した。

これはWindowsでの参照プログラムのsmoke成功であり、Forth版音源の検証成功・JSONケースの基準生成完了・Linux/macOSでのビルド成功を意味しない。
