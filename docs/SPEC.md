# 仕様の根拠と試験の対応

これは実機の公式仕様書ではない。参照実装から確認した事実、採用する実装方針、未検証の実機挙動を区別する。初版はmkIISR標準構成であり、K用の2DD/2HDや後期機種の機能を混在させない。

## 固定参照

| 実装 | リビジョン | 利用範囲 |
| --- | --- | --- |
| [Forth Sigma](https://github.com/fukuyori/ForthSigma/tree/1ebef4af1f6ae4713af9ce15a7d7a2860543969a) | `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` | 0.15.3のZ80とバス、MIT。取り込み前の既存試験は61項目成功 |
| [MAME](https://github.com/mamedev/mame/tree/922fe7634458e210f17941c021cf597fa391323e) | `922fe7634458e210f17941c021cf597fa391323e` | 本体と個々の周辺部品。各ファイルのライセンスを確認する |
| [QUASI88 bubio版](https://github.com/bubio/QUASI88/tree/b74475c0ad245b2f45cbd1737f9223f175dc3152) | `b74475c0ad245b2f45cbd1737f9223f175dc3152` | MAMEとの相互照合用。本体と音源部の条件を一括扱いしない |

ymfmは `7c14828549bcfc0fde5347aa32518eb25386d68b` に固定した。対象ファイル・ライセンスは [音源参照](audio/REFERENCE.md)、生成手順は [参照生成器](audio/RENDER.md)、SSG・タイマーの照合結果は [期待値の検査](audio/EXPECTATIONS.md) を参照。[FM18ケースの比較条件](audio/FM_EXPECTATIONS.md)と[追加CH3単独4ケース](audio/CH3_EXPECTATIONS.md)も確定した。ネイティブ音源を実行版へ組み込むことはしない。

## 部品・仕様・試験

以下のMAMEリンクはすべて上記の固定リビジョンを指す。

| 部分 | 根拠 | 実装・試験する項目 |
| --- | --- | --- |
| 本体メモリ/I/O | [pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) | BASIC ROMと裏RAM、拡張ROM、テキストウィンドウ、高速テキストRAM、GVRAM、読書別マッピング、バンク境界 |
| 割り込み | [pc8001.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp) | 継承される優先順位/マスク/応答処理。メインの応答ベクタ `(7-level)*2` と実ROMのIM2動作を比較 |
| CRTC | [upd3301.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp) | コマンド/パラメータ、40/80桁、20/25行、属性、カーソル、帰線、DMA要求 |
| DMA | [i8257.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8257.cpp) | アドレス/カウント、DRQ、端数/自動ロード、CRTCへ接続されるch2、CPU競合 |
| 描画ALU | [pc88_alu.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_alu.cpp) | 3プレーン比較、読み出しラッチ、ビット操作、ラッチ復元、プレーン転送 |
| サブCPU/8255 | [pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp) | このファイルにPC80S31とKの両方がある。標準側のROM/RAM、8255交差接続、Z80、FDC I/Oを分離して使う |
| FDC | [upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp) | コマンド/実行/結果フェーズ、IRQ、TC、状態・エラー、リセット、シーク、2D読み書き |
| 時計 | [upd1990a.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd1990a.cpp) | シリアル時計のシフト/ストローブ。本体600Hz割り込みはこれとは別で、pc8801.cppのタイマーを照合 |
| 照合先 | [QUASI88 src/pc88](https://github.com/bubio/QUASI88/tree/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88) | pc88main.c、pc88sub.c、memory.c、crtcdmac.c、pio.c、fdc.cを部品ごとに比較 |

MAMEの確認対象本体・ALU・PC80S31・8255・8257・μPD1990A・μPD765にはBSD-3-Clause表記がある。MAME全体が一律BSDという意味ではない。QUASI88の音源部は [説明書の著作権節](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/doc/quasi88.txt) に従いMAME/XMAME・fmgenを個別確認する。現段階ではコードを取り込まず仕様参照に使う。

## I/Oの実装範囲

| ポート | 部分 | 検証 |
| --- | --- | --- |
| 00h〜0Bh | mkIISRのキー行列 | 押下/解放、修飾、同時押し。後期キーボードの追加行を混在させない |
| 10h、40h | 時計、BEEP、システム状態 | シフトとストローブ、帰線状態、BEEP。プリンタの実出力は対象外 |
| 30h〜32h | システム設定、メモリ/画面モード | 読出しと書込みの意味を区別し、各ビットを個別試験 |
| 34h〜35h | ALU/拡張GVRAMアクセス | 演算、ラッチ、比較、アクセスモード |
| 44h〜45h | YM2203 | レジスタ/状態、音源IRQ、SSG I/O。OPNA用46h〜47hを標準構成へ加えない |
| 50h〜51h、60h〜68h | CRTC、DMA | パラメータ順、DRQ、転送アドレス/カウント |
| 52h〜5Fh | 背景、レイヤー、パレット、GVRAM選択 | モードと読書方向の違い、色/プレーン選択 |
| 70h〜71h、78h | テキストウィンドウ、拡張ROM | バンクとインクリメント |
| E4h、E6h | IRQ優先度/マスク | 保留・優先度・受理・解除 |
| E8h〜EBh | 第1水準漢字ROM | アドレス指定、左右の字形データ。対応は基準コードと照合 |
| FCh〜FFh | 本体側8255 | サブ側とのデータ線・ハンドシェイク線・モード/ビット操作 |

この表は作業範囲であり、全ポートの読書値を保証する仕様ではない。各モジュールの実装時に上記の固定コードと自作試験で、別機種の条件分岐を含めて確認する。

## 食い違いと解決手順

| 項目 | 確認済みの差異 | 採用する扱い |
| --- | --- | --- |
| サブCPUのIM0 | MAMEの標準PC80S31はIRQ応答値が0x00。Sigmaの既存TAKE-INTはRST以外をエラーにする | IM0 NOPを追加する。Zilog UM008011-0816 Mode0の通常命令時間+2TからNOPは6T、RSTは13T。PC/SP/WZ保持・R増加・IFFクリア・HALT解除を試験する。任意命令対応済みとはしない |
| ディスクROMパッチ | MAMEはdisk.romの0x7df/0x7e0をROM_FILLで変更している | 初版は未改変ROMを使用。失敗時に命令/I/O/状態を取得し、ハックを実機仕様と見なさない |
| クロック | MAMEは本体31,948,800/8=3,993,600Hz、サブ8,000,000/2=4,000,000Hz。ただし後期機種由来の定数名・確認TODOがある | 参照実装由来の初期値として記録する。CPU別レートと端数を扱える時刻表現にし、全部4MHzと固定しない |
| 画面周期 | MAMEの注記は15kHz系約61〜62Hz、24kHz系約55〜56Hz。CRTC変更で変わる | 固定60HzにせずCRTC設定から算出し、イベント試験を行う |
| 待ち時間/競合 | MAMEにV1 wait、DMA BUSREQ、途中パレット更新等のTODOがある | 参照コードの挙動と未検証の実機挙動を区別し、CPU/I/O時刻と画像を比較する |
| 8255/TC | 参照実装に同期やTC解除時間の未確定部分がある | コマンド/ハンドシェイクの遷移ログを作り、異常・途中リセットを試験する |
| 高速Text RAMの名称 | QUASI88のmain_high_ramは「高速RAMの裏」のMAIN側で、変数名だけでは専用Text側と区別できない | 物理MAIN 64KiBとText 4KiBを別に保持する。V1H/V2のF000-FFFFはport32 bit4=0でText、1でMAIN。N/V1SはMAIN |
| テキストウィンドウ | MAMEはF000領域でTMODEに追従するが、QUASI88と技術資料は物理MAINを参照する | 初版は後者に合わせ、8000-83FFの窓はROM/GVRAM/TMODEを適用せず物理MAINへ接続する |

高速RAMと窓の根拠は [QUASI88メモリ割当](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88main.c#L519)、[内部RAMの意味](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/memory.c#L90)、[Undocumented PC-8801](https://retrocomputerpeople.seesaa.net/article/2009-09-04.html)。表示DMAのV1H/V2通常範囲はText側を読む。F000-FFFF外の実機動作は未確定なので、参照実装に合わせた動作と実機仕様保証を区別して後続試験に記録する。

## CPU切り替えの固定範囲

Sigmaの指定リビジョンでは以下が連続することを実行時に確認した。取り込み後の試験でサイズを再検証し、宣言の変更を黙って受け入れない。

| 範囲 | バイト数（8バイトセル） |
| --- | ---: |
| R.A〜P-AT CELL+（25セル） | 200 |
| CYCLES〜IO-CYCLE CELL+（4セル） | 32 |
| CONTEND-XT〜PORT-OUT-XT CELL+（3セル） | 24 |
| RUN-LIMIT〜BUS-BYTE CELL+（6セル） | 48 |
| READ-PAGES、WRITE-PAGES（各256セル） | 4096 |
| CONTEND-PAGES | 256 |
| INT-ACK-XT（追加1セル、保存先CTX-ACK=4656） | 8 |
| 合計（CPUごとの退避） | 4664 |

OPS、HL-VAR、INDEXEDは命令生成用の作業変数なので退避対象外。CPU別RAMは別途確保し、切り替え時に64KiB全体をコピーしない。共有命令表とフラグ表は変更しない。

追加のINT応答hookはBUS-BYTE直後に宣言するが、既存6セルのevent範囲には含めない。保存先は既存ページ表の後ろに置き、READ/WRITE/CONTEND-PAGESのoffsetと既存38セルの配置を維持する。hookは全IMのINT受理時に1回呼び、R/IFF更新後・サイクル加算前の返値下位8bitをBUS-BYTEへ保存する。0なら従来の固定BUS-BYTEを使い、POWER-ONはhookを0に戻す。

初版のCPU APIは `CPU-SAVE`、`CPU-RESTORE`、`CPU-SELECT`、`CPU-INIT`、`CPU-RUN`、`CPU-FLUSH` を基準とする。RUNの期限はCPU自身のT-stateで、終了時に命令の超過分がある。I/Oハンドラから別CPUを再帰実行せず、イベントを通知して命令境界で切り替える。

IM0の時間根拠はZilog UM008011-0816のMode0説明（[HTML鏡像](https://zany80.github.io/documentation/Z80/UserManual.html)）。NOPのWZ保持は [redcode/Z80の固定版](https://github.com/redcode/Z80/blob/efaa9e0cbcfaced2af508c95b70965607b097457/sources/Z80.c) とも照合した実装方針で、実機測定の結果ではない。参照コードを転載せず、既存Sigmaの受理処理へNOPの分岐を追加した。

## 確認済みと未実施

実行ファイルの初回版は0.15.2だったため、固定ソースから0.15.3を作成し全系列を再検証した。版・hash・実行範囲は [再検証記録](VALIDATION.md) にまとめる。

- `check-local-roms.py` で標準8ファイルのサイズ/SHA-1を固定MAME定義と照合し、Forthで一式を読み込んだ。これはBASIC起動成功を意味しない。
- 取り込んだZ80の既存61項目と、コンテキスト・命令・割り込み・例外試験を合わせて2648項目が成功した。
- CPUの全保存領域・全RAMを単独/交互実行で比較した。実機デバイスを含む切り替え性能は未測定。
- I/O72項目とメモリ3818項目を含むcore/memory計6538項目が成功した。実機WAITや表示DMA・ALUの完成を意味しない。
- D88・ZIPの統合2775項目が成功した。人工破損入力と再読込・資源解放・ZIP原本不変を含む。FDCの動作や実ゲームの起動は未検証。
- Linux・macOSへのSSH、Codexへの非対話依頼・結果回収、Dropbox共有ファイルのハッシュ照合は成功済み。詳細は [接続結果](REMOTE_RESULTS.md)。両OSでのエミュレータ実行・GUI・音声・単独版は未確認。
