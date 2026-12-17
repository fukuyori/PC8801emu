# VRAM待ち時間の調査結果（2764、親2465）

2026-12-16。runtimeは変更していない。

**利用者決定**：VRAM待ちは、実機の測定・資料などの追加根拠が得られるまで導入しない（精度優先で保留、選択肢1）。M88を参考にした近似は先行しない。2465はこの決定により保留中であり、判断待ちではない。
2465「V1・V2のVRAM待ち時間を反映」は実装未完了のままとする。固定MAMEとQUASI88のどちらにも正確なVRAM wait lawが実装されておらず、そのまま移植する待ち時間の根拠は得られなかった。

追加のM88調査は [VRAM_WAIT_M88.md](VRAM_WAIT_M88.md) を参照する。具体的な近似selectorの候補は見つかったが、M88のCPU実行経路には加算差があり、SR実機の正確な位相lawとは区別する。本書のMAME/QUASI88に関する不足を、全参照実装にwait処理が存在しないという意味に広げない。

## 固定参照から確認したこと

| 固定資料 | 確認した事実 | これだけでは確定しないこと |
| --- | --- | --- |
| [MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L12)、`922fe7634458e210f17941c021cf597fa391323e` | 冒頭TODOにV1 waitstatesとDMA BUSREQが残る。gvram_r/wは単純なbyteアクセス | SRのV1S/V1H/V2別wait値、開始位相、BUSREQとの競合 |
| [QUASI88 pc88main.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88main.c#L713)、`b74475c0ad245b2f45cbd1737f9223f175dc3152` | memory_wait有効時、低速fetchに1T、DMA残数があればさらに9Tを加える近似。高速fetchはF000以上と選択条件で1T。VRAM/8MHz waitは未実装と明記 | 各VRAM read/writeの実wait law。fetchの近似値をVRAMアクセス全般へ適用する根拠 |
| [同 crtcdmac.h](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.h#L49) | DMA残数の設定は行byte数×行数 | 表示line内の実DMA開始時刻、CPU停止の位相 |
| [同マニュアル](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/doc/quasi88.txt#L120) | 正確なwaitは未実装の範囲として説明される | 実機値の保証 |

`.work/references/` の既存ファイルも探索したが、ファイル名だけで固定revの原本と断定しない。今回は上記固定URLのWeb原本を開き、該当箇所を確認した。ローカル参照の行番号とは一致しない箇所がある。参照元を新しいHEADへ無断更新してはいない。

QUASI88のfetch-only近似、TEXT DMAの転送量、GVRAM access waitは別問題である。9T×byte数をframe末にCPUへ一括加算すれば実BUSREQが再現できる、とは判断しない。現行projectのframe-end-batch markerも、記録時刻を明示するものであり実line内転送の保証ではない。

## 補助資料と対象機種の違い

MAME冒頭の参考先である[VRAM/TVRAM覚え書き](https://mydocuments.g2.xrea.com/html/p8/vraminfo.html)は、V1SでVRAM bankを選択したままB000上のRAMループを動かす例を掲載し、通常bankとの差とV1H/V2では同じ影響がないことを説明する。port40 bit4の高速書込みとの関係にも触れる。ただし、記事内のすべての観察について実機型番・測定条件・信号波形が揃っているわけではなく、SR標準機の厳密なT数/位相仕様として採用できない。これは「C000以上をアクセスするときだけ一定Tを加える」という単純案では不足し得ることを示す確認候補である。

同じく参考先の[Crazy UnitのPC-8801測定](https://www7b.biglobe.ne.jp/~crazyunit/pc88.html)はFH実機のM1、port40、実効クロックを調べた記事である。V1S等とV1H/V2の差を示すが、FHの4/8MHzの観察をSRの4MHzへ無条件に一般化しない。今回、SR実機による新しい測定は行っていない。

一般検索でも機種紹介・別機種datasheetが見つかったが、SRの信号タイミングを証明する資料として採用していない。資料間の条件差を平均した独自wait定数も作らない。

## 現行実装の接続点と制限

- `src/memory.fs` の `(MAIN-TOP-REMAP)` はGVRAM bank選択時、C0〜FFを選択planeへ直接MAP-RAMする。選択なしならMAIN RAM/専用TEXT RAMへ戻る。
- `src/alu-main.fs` のAM-REMAPは同じremap hookを借用し、ALU有効時にC0〜FFをMAP-IOする。wait導入でこれを通常RAMへ置換したり、ALUのside effectを二重実行したりしてはならない。
- CPUの `CONTEND-PAGES` / `CONTEND-XT ( address -- )` はCPU contextの保存対象。MAIN固有のwait接続に使えるが、callback引数はaddressだけでM1/RD/WR/IDLE/HALTの区別はない。通常HALT-STEPSもproviderを呼ぶ。M1だけに加算する法則をaddress条件だけで実装することはできない。
- debug END observerはbus完了後の観測口なので、そこへproduction waitを足す設計にはしない。debug metadataへ依存した通常buildのwait実装も作らない。
- `src/rtc-io.fs` はport40の全latchを保持し、BEEPが `MAIN-PORT40-HOOK` を借用・chainする。wait側がこのhookを上書きするとRTC/BEEPを壊すため、所有・通知順・例外を既存契約に合わせて設計する必要がある。
- CRTC geometry/epochとCPU累積Tは取得可能だが、現DMAはframe末batchであり、そのatをline内bus占有へ逆算して使わない。

## 実装APIの検討案（未実装・未確定）

根拠が揃った法則をpure plannerと接続adapterに分ける。planner入力候補はmachine mode、実memory routing、port40/31/32の関連設定、bus kind/address/startT、CRTC geometry epoch/phaseである。出力は追加Tと根拠を識別できるrule IDとする案。未確定の入力に対して任意の0Tや固定Tを返して完了扱いにしない。

adapterはMAINだけを借用し、SUB contextとforeign CONTEND/port40/remap ownerを保持する。M1限定法則が採用されるなら、通常CPUへ必要なbus-kind入口を新設する案を先に検討する。CPU ABIと通常OFFの負担、HALT/IDLE、ALU/MMIOとの加算順・overflow・postcommit例外を含めた設計が必要である。現時点でsourceを編集してその入口を決めてはいない。

## 最小追加測定案（未実施）

1. 対象をPC-8801mkIISR標準4MHzとし、ROM mode、monitor15/24kHz、CRTC桁/行、表示ON/OFF、port40 bit4、bank/ALU選択を保存する。同一RAM上の自作コードを使い、ゲームやROM byteを測定成果物へ含めない。
2. 同じRAM実行ループを通常bank/GVRAM選択で比較し、GVRAMをアクセスしない状態での全体低速化をまず調べる。これによりaccess-localのwaitとglobalな動作差を分ける。
3. M1数だけが違う命令組、同じ命令をMAIN/TEXT/GVRAMから読む条件、実RD/WRの反復を別々に比較する。V1S/V1H/V2、表示OFF、高速書込み切替を必要最小限の組合せで測る。FHの測定値をSRへ流用しない。
4. 集計実行時間だけではwaitの位相分布を一意に決められない。可能ならCPU CLK/M1/MREQ/RD/WR/WAITとCRTC/DMAの同期を波形取得し、同じ開始位相で繰り返す。機材がなければ位相lawは未確定として残す。
5. 取得した数値・波形から候補lawを独立fixtureへ落とし、CPU/DMA traceで仮想時刻・追加Tを照合する。現エミュレータ自身の追加Tから同じ値を逆に決める循環検証にしない。

## 作業分割と判断の境界

2764の成果は本調査記録であり、親2465の実装完了ではない。後続全体は30分超を見込むため、着手前に次の15〜25分単位へ分ける。

| 単位 | 目安 | 成果物と検証 |
| --- | --- | --- |
| 条件・根拠・lawの確定 | 20分 | mode/port/phase条件表と採用根拠。必要なSR測定がなければ未確定を記録 |
| pure planner | 20〜25分 | 根拠のある条件だけのForth計算、独立期待値と端数・範囲・epoch検査 |
| MAIN接続と所有 | 20〜25分 | CPU/memory/ALU/port40の接点、実命令・SUB/foreign owner非干渉 |
| 結合受け入れ | 20分 | CPU/DMA trace、通常/debug/memory/ALU回帰、未測定範囲の区別 |

runtime候補は `src/vram-wait.fs`、試験候補は `tests/memory/vram-wait.fs`。memory/ALU/CPU/port40等の共有ファイルはメインが担当範囲を調整してから編集する。資料から値が確定せず、近似を互換性方針として採用する必要が残る場合だけ、正確性への影響と測定手段を揃えて利用者へ判断を依頼する。今回、近似の採用は決定していない。

## ライセンスと検証範囲

MAMEの対象ファイルはBSD-3-Clause、Angelo Saleseの表示を確認した。QUASI88は[固定版マニュアルの著作権節](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/doc/quasi88.txt)と部品別条件を区別する。本調査では外部source/commentをruntimeへ移植せず、原文の転載・逐語翻訳をせずに仕様上の事実と不足を要約した。将来コードを取り込む場合は対象sourceの権利表示・条件・revision・local変更を別途残す。

新しい実機測定、性能比較、wait runtimeの実装・試験は行っていない。read-onlyのsource/固定Web照合と本書の作成だけを行った。Git/tque操作はメインが行う。

メインも固定MAMEのTODO、QUASI88のmain_fetchとDMA_WAIT、補助記事のV1S bank選択によるRAMループ差、FH測定の対象機種をWeb原本で照合した。memory/ALU/CONTEND/port40の現ローカルsourceとも突き合わせ、未確定の定数をruntimeへ追加していないことを確認した。
