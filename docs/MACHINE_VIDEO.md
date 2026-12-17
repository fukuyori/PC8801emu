# MAIN映像系の組立て

`src/machine-video.fs` は、headless実行用にMAIN側のCRTC・DMA・テキスト・ビデオクロック・映像制御・RTCを1組確保し、MAINのI/Oへ接続する。新規MITコード。

## 使い方

```forth
: INIT ( -- ) ( ROM・メモリ・CPU・MAIN-IO-ATTACH の後で ) MACHINE-VIDEO-RESET ;
' INIT ' MACHINE-VIDEO-START deadline HEADLESS-RUN-STARTED
```

| 語 | 内容 |
| --- | --- |
| `MACHINE-VIDEO-RESET ( -- )` | headlessのinitializer内で呼ぶ。前回の映像制御・クロックを停止し、CRTCを電源投入時の仮形式に設定、DMA初期化、ANKフォントをkanji1 ROMから結合、TEXT・クロックを初期化、RTCを固定値で初期化してIN/OUT 40H・OUT 10Hへ接続、CRTC（50H/51H）・DMA（60H〜68H）・OUT 30HをMAINへ接続する |
| `MACHINE-VIDEO-START ( -- )` | `HEADLESS-RUN-STARTED` のstarterとして渡す。CRTC形式とモニター設定（IN40 bit1：1なら15 kHz、0なら24 kHz）からタイミングを作り、`VC-START` で垂直帰線イベントを開始し、映像制御をMAINへ接続する。`SCHED-READY` が必要なのでinitializer内では呼べない |

starterを渡さない場合、ビデオクロックは動かず、IN 40HのVRTC（bit5）は常に0になる。

## 電源投入時の仮の画面形式

実ROM（mk2SR）は、CRTCとDMAへ何も書かないまま、IN 40HでVRTCの変化を待つ（2026-12-17、`.work/perf/probe-ports.fs` で確認。ROMの最初の待ちはPC=6FD8H）。このエミュレーターのVRTCはCRTCの画面形式から周期を計算するため、電源投入時の形式が必要になる。

2026-12-17の利用者決定により、電源投入時はCRTCへ仮のRESET parameterを設定する。ROMがCRTCをRESETすると、既存の映像制御（`VCTL-MAIN-WRITE`）がROMの形式へ切り替える。

| parameter | 値 | 意味 |
| ---: | ---: | --- |
| 1 | CEH | DMA文字モード、80桁 |
| 2 | 98H | 25行、点滅B=48 |
| 3 | 67H | 1文字8ライン、カーソル形式3 |
| 4 | DEH | 垂直帰線7行、水平帰線32桁 |
| 5 | 13H | 属性設定 |

15 kHzでは1ライン896ドット、1画面256ライン（表示200ライン）となる。

値は、mk2SR ROMが最初にCRTCへ書くRESETと同じにした（2026-12-17、tque 2931、`.work/perf/probe-crtc.fs`）。ROMはMAIN T=114006でRESET（51H←00H）、50H←CE/98/67/DE/13、51H←43H、51H←20Hを書き、T=548185で同じ列をもう一度書く。仮形式とROMの形式が同じなので、ROMのRESETで画面周期は変わらない。ただし、電源投入直後からROMがCRTCを設定するまでの実機の波形を測定・確認したものではない。

## 制約

- RTCのカレンダーは固定値（Unix時刻0、補正0）で初期化し、ホストの時計を読まない。
- 1プロセスに1組だけの領域を使う。再実行するとinitializerで前回のクロック・予約を停止して初期化し直す。
- SUB側・FDC・音源・割込（VRTC割込を含む）はこの語では接続しない。

## 検証

`tests/crtc/machine-video.fs`（16項目、合成ROMデータのみ）：starterありでVRTCイベントが配送され、MAINのIN 40Hで読んだVRTCの立ち上がり回数がクロックの垂直帰線回数と一致する。仮形式が200ライン・15 kHzであること、starterなしではVRTCが出ないこと、MAINプログラムからCRTCをRESETすると形式（20行＝160ライン）が置き換わること、再実行で仮形式に戻ることを確認する。
