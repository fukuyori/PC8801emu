# CPU bus trace ring（2713）

`src/z80/bus-trace.fs` は2712のdebug END observerを記録する独自MIT adapter。CPU本体・`/CPU=4664`・vendor・固定Sigmaを変更しない。ロード前にdebug版を選択する必要があり、通常Z80を先にロード済みなら−9331で拒否する。未ロードならtrace-loaderを使う。

```forth
INCLUDE src/z80/bus-trace.fs
ALSO PC88-BUS-TRACE
CREATE TRACE /BT ALLOT
CREATE RECORDS 256 /BT-RECORD * ALLOT
CREATE RESULT /BT-RECORD ALLOT
RECORDS 256 TRACE BT-INIT
TRACE BT-ATTACH
\ CPUを実行した後、idleでFIFOを取り出す
RESULT TRACE BT-POP DROP
TRACE BT-DETACH
```

`/BT=48` byte、`/BT-RECORD=72` byte。callerがheaderと1〜4096件のrecord領域を確保する。有効な確保領域を渡し、使用中は解放・上書きしない。header/dataの相互重複とactive adapterの借用領域への重複を拒否する。初期化はrecord領域を清掃しない。公開recordはCOUNTの範囲だけである。

| API | 契約 |
| --- | --- |
| `BT-INIT ( data capacity trace -- )` | idleで初期化。active context再初期化を拒否 |
| `BT-ATTACH ( trace -- )` | 単独active。既定no-op observerだけを置換 |
| `BT-DETACH ( trace -- )` | 自分がactiveかつ自分のhookなら解除 |
| `BT-COUNT@ / BT-DROPPED@ ( trace -- n )` | pure getter |
| `BT-CLEAR ( trace -- )` | idleでhead/count/droppedを0へ。記録byteは消さない |
| `BT-POP ( destination trace -- flag )` | idleで最古1件をcopyして解放。空ならFALSE、destination不変 |

INIT/ATTACH/DETACH/CLEAR/POPはCPU実行中またはbus observer実行中に−9334で拒否する。getterは状態を変えない。POP destinationはsourceのheader/dataおよび、別にactive adapterがある場合はそのheader/dataとも重複できない。後者は所有エラーとして変更前に拒否する。DETACHでforeign hookを発見した場合は−9333を返してhookとactive ownerを保持する。callerが所有権を調べて正規 `BT-RECORD` hookへ明示的に戻した後、DETACHを再実行できる。foreign hookを自動破棄しない。

満杯では先頭の記録を保持し、新規recordを捨て、DROPPEDをsigned64最大まで飽和加算する。計測満杯でCPUを止めず、欠落を明示するための方針である。POP後の空きは巡回して再利用する。DROPPEDは欠落件数であり、全recordの通し番号ではない。

recordの9CELLは順にCPU（MAIN=0/SUB=1）、kind、address、base T、start T、end T、added T、start ns、end ns。各offsetは `BTR>CPU/KIND/ADDRESS/BASE/START/END/ADDED/START-NS/END-NS`。kindは2712のM1/RD/WR/IDLE/HALT。opcode値・読書byte値は保存しない。

added Tは `end-start-base`。CONTENDとMMIOが追加した実時間を含むが、両者を自動分類する値ではない。nsはMAIN3993600Hz/SUB4000000Hzで各端点をfloor変換する。IO-CYCLEは読まず、古いmarkerからkindや時刻を推測しない。observerは時間を進めない。実V1/V2 wait law、DMA位置、port/ACK自身の分類は含まない。

変換・引数検査はrecord/count更新前に行う。変換overflowなどのobserver例外では、CPU側で既完了のfetch/PC/CYCLESを戻さない。新recordを公開せず、元errorを伝搬し、2712/CPU-RUNのguard清掃に従う。部分命令の安全な継続は保証しない。元CONTEND/MMIO失敗のbusにはEND通知がなく、成功prefixだけが残る。

errorは−9331状態、−9332引数/不正record、−9333所有、−9334再入。時間変換overflowは既存TIME-RANGE-ERRORを保持する。`BT-RECORD` はhook内部入口であり、任意CPU identityを捏造して外部から呼ぶAPIではない。

## 検証

対象基点 `fad534016837323e99b76d10ffc5804b68878f56`。固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` を使用。

- `tests/z80/bus-trace.fs`：110 checks、0 failures。repo直下とtests cwdから成功。
- 既存 `tests/z80/bus-observer.fs`：168 checks、0 failures。
- `scripts/test-core.ps1`：通常core11本2802 checks、0 failures。
- 実CPUのMAIN/SUB、CONTEND追加2T、MMIO追加2Tとstale IO-CYCLE、IDLE/HALT分類、満杯先頭保持・drop飽和・FIFO wrap、foreign hook保持/明示復旧、重複拒否、CPU/bus guard、ns overflowの変更前拒否と実fetch後例外、成功prefixを検査。非active sourceからactive header/dataへのPOPを拒否し、両header/全record領域の不変、POPのCPU/bus guard、実WRのkind/address/T/ns、最終DEPTH0も検査。計測有無で全CPU/RAM byte一致。

容量4096件を満杯にする試験、DMAとの結合、ROM実行、実機wait、性能測定は今回未実施。大時刻は明示注入fixtureであり自然時間の長期実行ではない。

メインレビューで、非active traceから取り出す際にも別active traceのheader/dataを出力先にしてはならないことを追加し、変更前拒否と両者の全領域保持を検証した。最終110 checksをメインもroot/testsの両cwdで再実行し、既存observer168、通常core11本2802、debug core11本2802も0 failures。CPU本体・context・vendorへの変更なし、`git diff --check`指摘なし。


