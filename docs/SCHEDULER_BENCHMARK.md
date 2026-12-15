# 再現性と切替頻度の人工測定

`tests/time/reproducibility.fs`は固定の入力・機器期限・標本イベントを6回再生し、両CPUの全コンテキスト、各64KiB RAM、frame/PCMの実バイト列、発生時刻と適用時刻のtraceを比較する。107項目が成功した。SAVESYS、実画面、実音声の確認ではない。

```powershell
.\scripts\test-time.ps1 -Sigma <Sigma実行ファイル>
python scripts/measure-scheduler.py --help
python scripts/measure-scheduler.py --sigma <Sigma実行ファイル> --duration-ms 100 --repeat 5
```

## 条件

測定は2026-12-15、[固定版の実行ファイル](VALIDATION.md)（Sigma 0.15.3、Zig 0.17.1 fast、native-code off）、Ryzen 7 7700、Windows 11で行った。仮想100ms、各方式5回。両CPUとも人工RAM上で`INC (HL); INC A; JR`を繰り返す。ROM・周辺機器・描画・ディスク・音声・割込は含めない。

quantumはCPU-RUNに渡す1回のT-state期限幅。quantum=1は命令単位、16/256/4096はまとめて実行する比較用ループ。表の「現行scheduler」は共通nsで次のCPUを選ぶ製品側ループである。

計測区間は初期化・結果保存を除く実行ループ。UTIMEは壁時計のマイクロ秒で、単調時計ではなく時刻補正の影響を受け得る。常駐処理の負荷は隔離していないため、結果はこの人工負荷での初期測定として扱う。

各方式でMAIN/SUBの25セルのレジスタ領域・各64KiB RAM全量・最終CYCLESをexact比較した。CPU別ceil期限まで実行し、全方式でMAIN=399368T、SUB=400005Tとなった。制御用の途中期限等は比較対象外。

## 結果

| 方式 | 中央値µs | 最小〜最大µs | CPU-RUN呼出数 | 実時間/仮想時間 |
| --- | ---: | ---: | ---: | ---: |
| quantum 1T | 320700 | 317677〜321887 | 88819 | 3.207 |
| quantum 16T | 114591 | 112623〜119291 | 29607 | 1.146 |
| quantum 256T | 23729 | 22790〜24243 | 3064 | 0.237 |
| quantum 4096T | 13042 | 12440〜13568 | 196 | 0.130 |
| 現行scheduler | 548616 | 530762〜551406 | 88819 | 5.486 |

呼出数はCPU-RUNの回数であり、実際に別contextへ切り替えた回数を計数したものではない。結果JSONは`.work/scheduler-benchmark.json`に保存し、Sigmaの版・hash、実際のソースhash、各反復値と条件を記録する。ソースや実行ファイルが途中で変化した場合、不完全な出力、範囲外引数、`.work`外への出力は失敗とする。

現行schedulerは仮想100msに約549msかかり、通常速度の目標を満たしていない。まとめ実行で呼出しコストは下がるが、機器I/Oの同期粒度も変わる。今後はcontext保存・復元と実行ループのコストを調べ、PIO等の互換性試験を維持したうえで改善する。256/4096Tの測定値を現在のエミュレータ速度や、採用済みの最適化結果として扱わない。
