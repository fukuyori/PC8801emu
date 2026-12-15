# メモリと2 CPUの分離

`src/memory.fs`の`PC88-MEMORY` vocabularyは本体のRAM/ROMページ割当を構築する。`MAIN-MEMORY-INIT`には全ROMの準備完了が必要で、MAINのCPU状態・64KiB RAM・専用Text RAM・3面のGVRAMを初期化する。SUBのCPU・RAM・ページ表は初期化しない。

`src/z80/context.fs`のMAIN/SUBコンテキストはCPUレジスタ、サイクル、割込、ページ表、WAITとI/O callbackを個別保存する。命令表と固定実行領域を共有し、`CPU-SELECT`で保存・復元する。CPU-RUN中に他CPUを選択・再実行しない。初期化後のI/O接続は[IO.md](IO.md)のATTACHを使う。

| 範囲・機能 | 本体の初版の扱い |
|---|---|
| 0000H–7FFFH | port31 MMODE=0では選択BASIC ROMを読む。書込は裏のMAIN RAMへ。MMODE=1ではMAIN RAMを読む |
| N/N88 ROM選択 | port31 RMODEで選択。MMODE=1が優先 |
| 内部拡張ROM | N88 ROMモードかつport71 bit0=0で6000H–7FFFHへ出す。port32 bits1:0で8KiBバンク選択 |
| 8000H–83FFH | N88 ROMモードで1KiBの物理MAIN RAMウィンドウ。基底はport70×256、16bitで折返す。port78書込で基底を256進める |
| ウィンドウとText/GVRAM | ウィンドウは物理MAIN RAMへ直接アクセスし、ターゲット側のROM/Text/GVRAMマップを再適用しない |
| F000H–FFFFH | V1H/V2ではTMODE=0が専用Text RAM、1がMAIN RAM。N/V1SではMAIN RAM |
| C000H–FFFFH | port5CH–5EHでGVRAM面を選ぶと通常RAM/Text割当より優先。port5FHで通常割当に戻す |

MAINの切替APIは`MAIN-GFX!`、`MAIN-MISC!`、`MAIN-EXT!`、`MAIN-WINDOW!`、`MAIN-WINDOW+`、`MAIN-GVRAM!`。これらはMAINを選択してページ表を変更するため、SUBの実行中から呼ばない。CPU命令からはMAINのI/O callbackを通す。

この段階のSUBは、独立64KiB RAMをidentity mappingした検証用構成。ディスクROM・FDCを備えたサブシステムの完成を意味しない。DMA、GVRAM ALU、WAITの実機値もこのメモリ試験では検証していない。

## 試験

リポジトリの配置に依存せず、Sigma実行ファイルを明示する。

```powershell
.\scripts\test-core.ps1 -Sigma 'C:\Program Files\FORTH Sigma\sigma.exe'
.\scripts\test-memory.ps1 -Sigma 'C:\Program Files\FORTH Sigma\sigma.exe'
```

`test-core.ps1`はCPU試験とI/O dispatch試験、`test-memory.ps1`は以下の6メモリ試験をそれぞれ新しいSigmaプロセスで実行する。両runnerはプロセス終了値に加え、成功の完了行も必須にする。SigmaがForth読込エラーを表示して終了値0を返した場合も、完了扱いにしない。途中で失敗した場合は後続試験を実行しない。

| 試験 | 対象 |
|---|---|
| [initial.fs](../tests/memory/initial.fs) | 初期の読出し/書込みページ表、モード別初期化 |
| [ram-mode.fs](../tests/memory/ram-mode.fs) | ROM裏RAM、64KiB RAMモード、切替後の保持 |
| [rom-banks.fs](../tests/memory/rom-banks.fs) | BASIC/内部拡張ROMとバンク選択 |
| [window.fs](../tests/memory/window.fs) | ウィンドウ、有効条件、境界、64KiB折返し |
| [video-ram.fs](../tests/memory/video-ram.fs) | Text/TMODE、GVRAM面と優先順位 |
| [dual-cpu.fs](../tests/memory/dual-cpu.fs) | 実命令を交互実行した際のRAM/ページ表/I/O/WAIT/CPU状態の非混在 |

dual-cpuはROM領域を人工の一定値で満たし、準備フラグを設定する。実ROMは読まない。本体では実際のLD/IN/OUTを使い、ROM裏RAM、拡張ROM、ウィンドウ、TMODE、GVRAMを切り替える。並行するSUBのプログラムはIN→OUT→RAM読出し→RAM書込→JPを繰り返す。

SUBの全256読出しエントリと全256書込みエントリは、開始時にidentity mappingを検査する。各実行後には両表をスナップショットと全バイト比較し、64KiB RAMもSUB自身の期待する書込だけを反映したスナップショットと比較する。さらにMAINコンテキスト全体がSUB実行で変わらないこと、異なる人工WAITを含む正確なT-state、命令ごとのSUB PC、CPU別I/O値を検査する。

リセット試験はMAIN再初期化がSUBコンテキスト全体を保持すること、その逆も確認する。初期化で解除されたcallbackを再接続し、登録済みhandlerが使えることも実命令で確認する。人工WAITの値は分離検証用で、実機の速度・バス競合や2 CPUの厳密同時実行を証明するものではない。
