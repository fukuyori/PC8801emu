# TEXT DMA実転送trace（2720、親2714）

`src/dma-trace.fs` を通常のtext/video moduleより先にロードすると、`PC88-DMA-TRACE-BUILD=TRUE` のdebug版を選択する。既ロードの通常TEXT-DMAに後付けすることはできず−9340で拒否する。CPU trace flagとは独立している。通常buildの `TEXT-DMA-ROW` 定義は基点 `010097aed80994342fe051f05ab3c56bef474dac` と文字列一致を検証した。通常転送にper-byte分岐やhook呼出しを追加しない。

独自MITのForth計測コードであり、8257実装・固定Sigma・vendor原本は変更しない。

## 記録と所有

`TD-BYTE-OBSERVER ( address transfer terminal source row -- )` はdebug時だけ存在する。`TEXT-DMA-ROW` の実DMA-STEP、物理read、buffer書込み、SIZEとTC-SEENのcommit後に1byteにつき一度呼ぶ。通知はperformed byteを意味する。無効・display off・要求0・転送前の拒否では通知しない。sourceはMAIN backing RAM=0、HIGH-MEMORYかつF000以上で選択する専用TEXT-RAM=1。CPU page mapを通さず、opcode/転送byte値は記録しない。

`/DT=48` byteのcaller-owned headerと、1〜4096件の外部record領域を使う。`/DT-RECORD=64` byte、8CELLはROW pointer、address、transfer、terminal、physical source、marker、at、applied。offsetは `DTR>ROW/ADDRESS/TRANSFER/TERMINAL/SOURCE/MARKER/AT/APPLIED`。

manualのmarkerは0、at/appliedは両方−1。2721で追加したframe-end-batchはmarker1、VF-DISPATCHの実atとSCHED-NOWを保存する。実際のline内DMA時刻は未観測であり補完しない。詳しくは末尾の2721節を参照。

```forth
INCLUDE src/dma-trace.fs
ALSO PC88-DMA-TRACE
CREATE TRACE /DT ALLOT
CREATE RECORDS 256 /DT-RECORD * ALLOT
CREATE RESULT /DT-RECORD ALLOT
RECORDS 256 TRACE DT-INIT
TRACE DT-ATTACH
\ TEXT-DMA-ROWを実行
RESULT TRACE DT-POP DROP
TRACE DT-DETACH
```

`DT-COUNT@`、`DT-DROPPED@` はpure getter。`DT-INIT ( data capacity trace -- )`、`DT-ATTACH ( trace -- )`、`DT-DETACH ( trace -- )`、`DT-CLEAR ( trace -- )`、`DT-POP ( destination trace -- flag )` はCPU実行中とTD row実行中に拒否する。最大1つのactive adapterを保持する。INIT/POPはheader/data重複と別active領域への上書きを拒否する。callerは有効な確保領域を渡し、使用中に解放・上書きしない。

ATTACHは既定no-op hookだけを置換する。DETACHはforeign hookを上書きせず所有とhookを保持して−9342で拒否する。callerが所有を調べて正規DT-RECORD hookを明示復旧した後に再DETACHできる。満杯なら先頭を保持しDROPPEDをsigned64上限まで飽和加算し、CPUやDMAの実行を止めない。POPはFIFOで空きを巡回再利用する。CLEARはhead/count/droppedのみを消し、記録byteは消さない。

debug rowにはCATCH guardを置き、hookからROW再入とINITを−9343で拒否する。observer自身がthrowした場合は、commit済みDMA address/count/TC・実bufferとSIZEを巻き戻さず、元errorを返してrow guardを清掃する。再実行を自動で安全とみなさない。不正autoload blockでは成功prefixだけが記録され、失敗したbyteは記録しない。trusted observerはCPU/機器/借用領域を書き換えない。

errorは−9340状態、−9341引数、−9342所有、−9343再入。

## 検証

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。基点010097a。

- `tests/dma/trace.fs`：57 checks、0 failures。repo直下とtests cwdで成功。実performed/TC/address/source、manual不明時刻、disabled/display off/0件、autoload、成功prefix、observer throw後commitとguard清掃、ROW再入、満杯drop飽和/FIFO、foreign所有と明示復旧、no-opとのDMA/ROW/buffer全byte一致、最終DEPTH0を確認。
- `tests/crtc/dma.fs`：通常・debugとも125 checks、0 failures。CPU ROM/window/GVRAM remapを迂回した物理read、TEXT境界、wrap、autoloadや不正方向を含む既存回帰。
- `tests/dma/registers.fs`：1791 checks、0 failures。
- 通常ROW branchが基点とverbatim一致することをPython補助で検証。

2720時点ではframe batch markerは未実施だった。2721の結果は下記。CPU/DMA trace結合、実機wait、ROM長時間実行、性能測定は未実施。

メインでも57 checksをroot/tests両cwdで再実行した。DMA registers1791、通常/debugのCRTC DMA各125、TEXT各3152794、frame各188も全て終了コード0・0 failures。通常ROW定義はメインの文字列比較でも010097aと一致した。frame試験の成功は既存描画の回帰確認であり、未接続のbatch時刻を受け入れた結果ではない。


## 2721：実frame-end batch marker

debug buildだけで `src/video-frame.fs` のTEXT-DRAW呼出しをscope wrapperへ切り替える。`TD-SCOPE-ROW/AT/APPLIED` はdebug metadataであり、publicな時刻設定APIではない。scope rowは実textの埋込みROW-DMA、atはVF-DISPATCHで受け取ったframe occurrence、appliedはその時点のSCHED-NOWを使う。stamp逆変換やline時刻の推定をしない。

DT-RECORDは通知rowがscope rowと一致する場合だけmarker1/at/appliedを保存する。対象外のrowはmanual0/−1/−1のまま。TEXT-DRAWだけをCATCHで囲み、成功・例外の両方で直前scope3fieldを復元する。外部VF sinkはscope復元後に呼ぶため、sinkが同じrowでDMAを行ってもframe batch扱いにしない。foreign TD observerを置換・再設定せず、observer errorは元のまま伝搬する。

scope内の失敗でも、成功済みbyte・DMA count/address・row SIZEとtrace prefixを戻さない。ROW、VF、既存schedulerのguardは各CATCHで清掃される。前scopeを非既定値で保持した場合も復元する。debug metadataはCPU/DMA context ABIを拡張しない。

基点 `93de2c3ae971431aec966785c9027b0525dc2b7c`、上記固定Sigmaを使用。

- 新規 `tests/dma/frame-trace.fs`：18040 checks、0 failures。repo直下とtests cwdから成功。実VC/SCHED/VFの25row×80byte=2000件について独立した連続address、row identity、physical source、transfer、frame occurrence、実appliedを検査。末尾address47CF/TCも確認。
- CPU時刻をframe期限より100000ns以上先へ進めてdispatchするlate fixtureで、atとappliedの差を保存する。長時間の自然実行や実line内bus時刻の測定ではない。
- sinkからの同じrowの追加DMAはmanual、異なる実ROWもscopeを継承しないことを確認。非既定scope3fieldの正常復元、foreign observerが最初のrecord後にthrowする成功prefix・元error・scope復元・hook保持・ROW/VF guard cleanupを確認。
- 既存manual trace57、通常frame188、debug frame188 checks、いずれも0 failures。
- normal TEXT-DMA-ROWと、debug scope分岐を除いたnormal video-frame全定義を基点から取得してverbatim照合した。通常buildのper-byte負担を増やしていない。最終DEPTH0、未知ワード・再定義警告なし、git diff --check指摘なし。

CPU traceとの結合は2715、実VRAM wait lawは2465へ残す。描画全体やROM起動の完成を示す検証ではない。

メインも新規18040 checksをroot/tests両cwdで再実行し、manual57・DMA registers1791・通常/debug CRTC DMA各125・TEXT各3152794・frame各188を成功確認した。通常ROWと通常video-frame全定義の基点93de2c3との文字列一致もメインで確認。debug frameをさらにINCLUDEで包むと固定Sigmaのinclude深さ上限に達するため、試験本文へdebug flagを前置きして実行した。未知語・再定義警告なし、git diff --check成功。
