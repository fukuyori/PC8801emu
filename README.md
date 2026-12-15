# PC8801emu

Forth Sigmaで実装するPC-8801mkIISRエミュレータです。BASIC、ゲーム、自作プログラムの実行を目標にしています。

現在はCPU・メモリ・I/O、仮想時刻とイベント、D88/ZIP解析の基盤を実装し、機器を接続している段階です。BASICやゲームを起動するアプリとしてはまだ使用できません。

- [実装計画](docs/PLAN.md)
- [決定事項と確認が必要な事項](docs/DECISIONS.md)
- [仕様の根拠と検証](docs/SPEC.md)
- [第三者コードの出典](THIRD_PARTY_NOTICES.md)
- [CPUとメモリ](docs/MEMORY.md)、[I/O](docs/IO.md)、[仮想時刻](docs/TIME.md)、[CPU間通知](docs/NOTIFICATIONS.md)
- [D88・ZIP解析](docs/DISK_IMAGES.md)、[音源の比較条件](docs/audio/FM_EXPECTATIONS.md)
- [実行版の確認と再検証](docs/VALIDATION.md)、[再現性・切替コスト](docs/SCHEDULER_BENCHMARK.md)

開発にはForth Sigma 0.15.3のフル機能版を基準に使用します。初版の対象はWindows、Linux実機、macOSです。WSLは検証環境に使用しません。

Z80の回帰試験は、リポジトリのルートで次のように実行します。

```powershell
.\scripts\test-core.ps1 -Sigma <sigma実行ファイルのパス>
.\scripts\test-memory.ps1 -Sigma <sigma実行ファイルのパス>
.\scripts\test-disk.ps1 -Sigma <sigma実行ファイルのパス>
.\scripts\test-time.ps1 -Sigma <sigma実行ファイルのパス>
```

Linux・macOSでは `sigma tests/z80/run.fs` でも実行できます。テストはROMやデスクトップを必要としません。

単命令のレジスタ・メモリ・各T-stateを比較する最小試験と、CPUだけの人工ベンチもあります。

```text
python tests/z80/public.py <Sigma実行ファイル> tests/z80/synthetic
sigma tests/z80/mix.fs -e "ALSO Z80 1 MIX-TIME BYE"
```

ベンチはZX Spectrum相当の人工負荷で、PC-88の画面・ディスク・音源や実動作速度を測ったものではありません。

音源の参照生成器は検証専用のC++プログラムです。実行版の音源を代行するものではありません。SSG・タイマー、FM18ケースと追加チャンネル3単独4ケースの比較条件・生成手順は`docs/audio/`へ記録しています。Forth音源との一致や実機の音声は未検証です。

ROM・ゲーム・ディスクイメージは含みません。手元のデータはGit除外対象の `roms/` に置きます。単独実行ファイルにも含めず、起動後に外部ファイルから読み込みます。

人工ROMの試験は `python scripts/test-rom-set.py --sigma <Sigma実行ファイル>`。手元のROMの指紋と一式ロードは `python scripts/check-local-roms.py --sigma <Sigma実行ファイル> --require` で確認できます。既定配置は `roms/pc8801mk2sr/` と `roms/pc80s31/` です。ROMがない環境では `--require` を省略すると明示的にスキップし、終了コード77を返します。この検査の成功はBASIC起動の成功ではありません。

新規コードのライセンスはMITです。取り込むコードのライセンスは各出典に従います。
