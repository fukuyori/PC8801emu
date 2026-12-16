# Z80のdebug bus observer（2712）

通常buildを変えず、ロード前の明示選択でM1/RD/WR/内部IDLE/HALTの完了を観測する。変更対象はproject内`src/z80/cpu.fs`だけで、固定Sigma実行体、参照元Sigma repository、`vendor/sigma`原本は変更しない。CPU/DMA ring・ns変換・待ち時間lawは後続2713以降であり、本moduleは実装しない。

## ロードとAPI

通常の`z80.fs`/`context.fs`/machine moduleは`PC88-Z80-TRACE-BUILD=FALSE`が既定。busごとのruntime IF、observer呼出し、counterを通常primitiveへ加えない。OFF枝のOPCODE/RD/WR/IDLE/HALT-STEPSは変更前project HEADの定義とverbatimで一致する。compiletime選択のため、通常Z80をロードした後に有効化することはできない。

```forth
\ 新しいSigma processで、他のCPU/machine moduleより先に実行
INCLUDE src/z80/trace-loader.fs
INCLUDE src/z80/context.fs
```

loaderは既ロードZ80、または明示FALSEのbuild flagを検出すると−9330で拒否する。直接`TRUE CONSTANT PC88-Z80-TRACE-BUILD`をZ80ロード前に定義しても同じdebug variantになる。flagをロード後に書き換える運用はしない。

debug時だけ次のwordを公開する。

| word | 契約 |
|---|---|
| `Z80-BUS-OBSERVER` | DEFER `( kind address base-t start-t end-t -- )`。既定no-op。完了したbus単位のENDを**1回だけ**通知 |
| `Z80-BUS-M1` | 0。OPCODEによる4T fetch。prefixやNMIの捨てfetchも、このprimitiveを通るものは含む |
| `Z80-BUS-RD` | 1。RDによる3T read。operandをPCから読む場合もM1と推測しない |
| `Z80-BUS-WR` | 2。WRによる3T write |
| `Z80-BUS-IDLE` | 3。memory read/writeをしない1Tの論理進行。保持addressを記録 |
| `Z80-BUS-HALT` | 4。4TのHALT論理進行。元実装同様、実memory READを追加・捏造しない |

callbackへCPU identityを固定で渡さない。必要な記録adapterは完了時の`PC88-CPU ACTIVE-CPU @`からMAIN/SUBを識別できる。この分離によりCPUの生成元からPC88 context moduleへの循環依存を作らない。interrupt ACKとport IN/OUT自身は今回のkind対象外。ACKに伴う既存RD/WR、NMIのOPCODE等は各primitiveとして記録される。

## 時刻と追加delayの意味

`start-t`は当該busのCONTEND前のCYCLES、`end-t`はbase Tと実byte操作・旧callbackが成功した後のCYCLES。既往waitはstart-tへ既に含まれる。waitなしCPUの起動時からの仮想時刻ではない。

```text
observed extra T = end-t - start-t - base-t
```

この差には既存CONTENDとMMIO callbackの追加CYCLESが含まれる。observer自身はtrustedな読取専用処理で、CPU/CYCLES・map・hook providerを変更せず、CPUを実行せず、RD/WR等のbus操作へ再入しない。このcaller契約を全fieldについて自動検出する機構ではない。observerからのbus再入は−9330で拒否する。

IO-CYCLEはMMIO経路でsecond Tを表す別の値。たとえば通常RDでstart10、callback追加2TならIO-CYCLE=11、end15となる。direct pageではIO-CYCLEを更新しないため、古い値から種類や原時刻を推測しない。2712はnsへ変換せず、待ち時間を加算せず、実機V1/V2のwait lawを決定しない。

## 失敗とABI

旧CONTEND/MMIOがthrowした未完了busではENDを呼ばない。成功prefixだけが通知済みとなり、失敗したbusの正常完了recordを捏造しない。BEGIN時のdebug内部metadataは次の開始で更新されるが、公開成功recordではない。

observer自身のthrowは、byte操作・PC/R/CYCLES更新がcommitした後に起きる。元errorを再throwし、observer BUSYと既存CPU-RUNのCPU実行guardを解除する。操作をrollbackしたり、失敗callbackを自動retryしたりしない。部分命令の安全なresumeは保証しない。再開にはcallerがCPU/machineを明示的に整える。

debug metadata/DEFERは既存の連続scalar領域の外へ置いた。R.A..P-ATの25cells、CYCLESの4cells、CONTEND-XTからの3cells、割込領域、page tables、`/CPU=4664`を維持する。CONTEND-PAGES/CONTEND-XTの既存待ち時間経路も維持し、debug側から追加のMAP-IOや偽readを行わない。

## 由来と範囲

Z80原本は固定Forth Sigma Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`、MIT、Copyright (c) 2026 fukuyori。[vendor/sigma/LICENSE](../vendor/sigma/LICENSE)と既存NOTICEを保持する。新しいobserver/loader/testは独自Forth、MIT。local CPU差分はcompiletime枝、typed BEGIN/END、debug HALT論理進行のみで、vendor原本へ適用していない。新たなMAME/QUASIコード移植はない。

通常buildの追加bus負担がない根拠はOFF枝の定義保持であり、wallclockの速度改善を測定・達成したという主張ではない。debug buildではbusごとのhook/CATCHが加わり、HALT/IDLEも単位ごとに記録するため遅くなる。

## 検証

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`で実行した。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/z80/bus-observer.fs
pwsh -File scripts/test-core.ps1 -Sigma .\.work\sigma-fixed\bin\sigma.exe
# debugで既存試験を実行する例（flagは全moduleより前）
.\.work\sigma-fixed\bin\sigma.exe -e 'TRUE CONSTANT PC88-Z80-TRACE-BUILD INCLUDE tests/z80/context-layout.fs'
```

- bus-observer.fs：168 checks、0 failures。独立したLD fetch/operand/RD/WRのaddress・開始/終了T、MMIO callback delayとIO-CYCLE、既存CONTEND追加2T、ADD HL内部idle、CALL内部idle/stack write、HALT、MAIN/SUB、元errorとguard、未完了busの成功prefixを検証。
- no-op observerと記録observerで同じ人工programを実行し、MAIN全`/CPU`とRAM65536byteが一致。traceを記録してもエミュレーション状態を変更しないことを検証。
- normal core11本2802 checks、debug flag付きの同じcore11本2802 checks、いずれも0 failures。debug全11本は`run/context-layout/context-scalars/context-pages/context-select/context-instructions/context-interrupts/context-ack/context-im0-io/context-run`と`io/dispatch`。計5772 checks成功。
- 通常ロードでbuild flag0、Z80-BUS-OBSERVER未定義を確認。通常ロード後のtrace-loaderは−9330で拒否しdata stack0だった。
- OFF primitive/HALT枝を変更前HEADから取得した定義と文字列比較し、verbatim一致を確認。

各試験processのexitと`N checks, 0 failures`完了行を確認した。ROM byte・実命令列のログ保存、DMA timestamp、ring、実機競合、VRAM wait、raster画像、機械入力の不具合原因は、この計測基盤の確認範囲に含めない。

2713で完了busを記録するcaller-owned ring adapterを追加した。API、欠落数、MAIN/SUBのns時刻と追加delayの扱いは [BUS_TRACE.md](BUS_TRACE.md) を参照する。CPU primitiveとABIは変更していない。
