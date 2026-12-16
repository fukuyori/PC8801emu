# CPU・DMA共有trace ring（2762、親2715）

`src/bus-dma-trace.fs` は実CPUとTEXT DMAのobserverを、同じcaller-owned FIFOへ記録する独自MIT adapterである。既存BT/DTのAPI、record形式、ring領域は変更しない。CPU/DMA両debug moduleを通常CPU/text moduleより先にロードする必要がある。既ロードの通常buildへ後付けはできない。

## 記録形式と時刻

`/XT=48` byte。recordは `/XT-RECORD=80` byte、tag1CELL＋payload9CELLである。`XTR>TAG` はCPU=0（XT-CPU）、DMA=1（XT-DMA）。`XTR>PAYLOAD` 以降はCPUなら既存BTR9CELL、DMAなら既存DTR8CELLと末尾reserved0を保存する。各fieldは既存offsetをpayloadに加えて参照する。opcode/転送byte値は含まない。

CPUは元T-stateのstart/end、base/addedT、MAIN/SUB区別と各周波数でfloor変換したnsを保持する。DMAはphysical source、address、TC、row identity、manual/batch marker、既存scopeのat/appliedを保持する。manualなら時刻は−1。batchのatとappliedは独立の値であり、どちらもline内bus時刻へ変換しない。

保存順は**実callbackを受け取った順**である。MAIN/SUBは交互に進むためCPU端点nsが単調でないことがあり、DMA batchのatは過去のoccurrenceである。nsでsortしたり、共通の物理bus順序を作ったりしない。時間原点は仮想CPU/機器のepochであり、host wallclockは使用しない。

## APIと所有

```forth
INCLUDE src/bus-dma-trace.fs
ALSO PC88-BUS-DMA-TRACE
CREATE TRACE /XT ALLOT
CREATE RECORDS 256 /XT-RECORD * ALLOT
CREATE RESULT /XT-RECORD ALLOT
RECORDS 256 TRACE XT-INIT
TRACE XT-ATTACH
\ CPU/TEXT DMAの実行
RESULT TRACE XT-POP DROP
TRACE XT-DETACH
```

- `XT-INIT ( data capacity trace -- )`：1〜4096件の外部領域を借用する。header/data重複、active XTとactive BT/DTの借用領域への重複を拒否する。
- `XT-ATTACH ( trace -- )`：CPU/DMAの両hookが既定no-op、BT/DTと他XTがinactiveであることを先に照合してから、両hookを同時所有する。以前のBT/DTへfan-outしない。
- `XT-DETACH ( trace -- )`：自分のactive identityと両hookを先にすべて検査する。片側がforeignに置換された場合、もう片側だけを解除せずownerを保持して拒否する。callerが所有を確認し正規hookへ明示復旧してからretryする。
- `XT-POP ( destination trace -- flag )`：FIFOから1件copyして解放。destinationはsource/active XT/active BT/DTのheader/dataと重複できない。空ならFALSEでdestinationは不変。
- `XT-CLEAR ( trace -- )`：head/count/droppedを0へ戻す。record領域は消さない。
- `XT-COUNT@ / XT-DROPPED@ ( trace -- n )`：pure getter。

各mutatorはCPU実行中・CPU bus observer実行中・TEXT DMA row実行中に拒否する。容量不足では先頭を保持して後続を捨て、DROPPEDをsigned64最大まで飽和加算する。CPU/DMAを止めず、POP後の空きを巡回再利用する。callerは有効な確保領域を渡し、使用中は解放・上書きしない。

errorは−9370状態、−9371引数、−9372所有、−9373再入。CPU変換overflowでは元のTIME-RANGE-ERRORを返し、失敗recordを公開しない。CPUが既に完了させたfetch/PC/CYCLESは戻さない。observerは内部trusted入口であり、任意のbyte転送やCPU stateを捏造して外部から呼ぶAPIではない。

## 2762検証

基点 `2fe9d7a934f27cb66d1335c9fe7c3c5bfebe39b7`、固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` を使用。

- 新規 `tests/dma/combined-trace.fs`：76 checks、0 failures。repo直下とtests cwdで成功。
- 実MAIN NOP→実DMA byte→実SUB NOPの受信順とtag/payloadを確認。MAIN4T=1001nsの後にSUB4T=1000nsが来てもsortしない。IO-CYCLEのstale値は使用しない。
- 容量1/4で両source共通の満杯・先頭保持・飽和drop・FIFO wrapを確認。両hookの全proofからのdetach、foreign hook保持/明示復旧、既存BT/DTの所有拒否と借用領域保護、source/active出力alias拒否、各guard、変換overflowを検証。
- 記録あり/なしでCPU全context、MAIN RAM65536、DMA全context、row context、bufferが一致。最終DEPTH0、未知ワード・再定義警告なし。
- 既存BT110、DT57 checksは0 failures。既存sourceは変更しない。

2762のbatch metadata試験はscope値を注入したfixtureであり、実VF batch配送との結合ではない。実frame/lateapplied結合と通常OFF非干渉・広い回帰は2763へ残す。実wait/BUSREQ lawは2465以降の別検証である。

メインがdual hookの全事前照合、COUNT公開前のrecord commit、変換失敗時の非公開、FIFO/領域保護をレビューした。76 checksをroot/tests両cwd、既存BT110/DT57を再実行し0 failures、未知語・再定義警告なしを確認した。

## 2763：実CPUと実frameの結合受け入れ

`tests/dma/combined-frame.fs` は、実MAIN NOP、実SUB NOP、実VC/SCHED/VFが行う25row×80byteのframe-end batch、後続の実MAIN/SUB NOPを、同じ共有ringに記録する。tag/順序はCPU2件→DMA2000件→CPU2件となる。

DMAのaddress4000〜47CF、末尾だけのTC、marker1、実frame occurrenceとlate appliedを独立期待値で検査する。CPU4TのMAIN1001ns/SUB1000nsをそのまま保持し、受信順を時刻でsortしない。frame期限より100000ns以上先へCPU時刻を注入したlate fixtureであり、その待ち時間を自然実行した測定やline内DMA時刻の測定ではない。

容量2の試験では最初のCPU2件だけが残り、後続DMA2000＋CPU2件を捨て、DROPPED=2002となる。元hookがno-opの実行と記録有効の実行を、同じ人工機械状態から開始して比較する。そのため試験だけのcheckpointへ全stateを退避・復元する。比較対象はMAIN/SUB全CPU context、両64KiB RAM、front CRTC/DMA、backend video state、TEXT全contextとframe buffer・外部DMA行buffer、video clock/control/frame全context、MAIN IRQ、scheduler全13field、event queue/POP scratch/count/serialの計19領域。全byteが一致した。snapshot restoreはこの人工fixture専用であり、アプリケーションの保存状態APIではない。

実frameの後にforeign DMA observerへ置換しても、解除は両hookのproofが揃うまで拒否し、CPU hookを部分的に外さない。callerが正規hookを復元した後に両hookが既定no-opへ戻ることも確認する。

2762統合コミット `389c2e864c016acf84402f15b72c4373d1f0d592` を含む作業状態で実行した（最終検証時HEAD `b4ba7846d185d4c281301070ae91a2dc49ed208f`）。上記固定Sigmaを使用。

- 新規combined-frame：14051 checks、0 failures。repo直下とtests cwdで成功。
- 既存combined-trace：76 checks、0 failures。
- 既存frame-trace：18040 checks、0 failures。
- 最終DEPTH0、未知ワード・再定義警告なし、git diff --check指摘なし。

この全byte比較はdebug build内のno-op対記録有効であり、compiletime OFFとのraw pointer比較ではない。通常OFFのCPU/ROW/VF branch保持と広いcore/memory/DMA回帰は、メインによる受け入れ記録と合わせて判定する。実機wait/BUSREQ、ROM実動作、性能測定は未実施。

メインレビューで外部ROW-BUFFER120byteもcheckpointと比較対象へ追加し、最終14051 checksをroot/tests両cwdで成功確認した。combined76/frame-trace18040も成功。通常/debugそれぞれcore11本2802・memory6本3818・DMA2本1916（各8536 checks）をメインで成功確認し、未知語・再定義警告なし。CPU runtimeは本タスクで変更せず、通常ROW/VF branchは2721の基点比較で一致確認済み。
