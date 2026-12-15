# Intel 8257レジスタと1転送分の状態更新

`src/dma.fs`の`PC88-DMA`はcaller-ownedな4チャネルのレジスタ状態を提供する。レジスタ・bit・状態遷移の仕様から独自に構成したForth実装で、参照ソースの転載・逐語翻訳ではない。新規コードはMIT。実行時C++は使用しない。

## 参照と採用方針

一次資料はIntel **Peripheral Design Handbook, February 1979**の8257/8257-5項、印刷ページ1-78〜1-80。[Mode Set/TC STOP](https://bitsavers.trailing-edge.com/components/intel/_dataBooks/1979_Intel_Peripheral_Design_Handbook.pdf#page=83)、[Auto Load/Status](https://bitsavers.trailing-edge.com/components/intel/_dataBooks/1979_Intel_Peripheral_Design_Handbook.pdf#page=84)、[Register Selection/F-L](https://bitsavers.trailing-edge.com/components/intel/_dataBooks/1979_Intel_Peripheral_Design_Handbook.pdf#page=85)を使用する。[別のIntel原本scan](https://www.threedee.com/jcm/terak/docs/Intel%208257%20Programmable%20DMA%20Controller.pdf)の8257/8257-5項も照合した。

該当記述は、F/Lが各チャネルレジスタの読書きで反転しRESETまたはmode設定で低位側へ戻ること、TC statusはreadで消えること、UPDATEはreadで消えずautoload解除/resetまたは次のupdate cycle完了で消えること。autoloadは次のチャネル2 cycle先頭でチャネル3から再初期化し、そのcycle完了時にUPDATEを消す。以下の人工試験でこの契約を固定する。

実装参照は固定[MAME i8257.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8257.cpp) / [i8257.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8257.h)（BSD-3-Clause、cpp: Curt Coder / Carl、h: Curt Coder）、固定[QUASI88 crtcdmac.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c)。

MAMEはmode writeでF/Lを戻さず、UPDATEを生成せず、TC直後にreloadする。QUASI88はmode writeでF/Lを戻すがstatusを常時1FHとしている。これらを一括して採用せず、上記一次資料を基準にする。PC-8801実機での観測結果とは区別する。

## APIとレジスタ

呼出し側が`CREATE context /DMA ALLOT`等で領域を確保してDMA-INITする。アドレス・count・transfer type・mode・F/L・statusはすべてcontextごと。隠れたactive instanceや既定の1台は作らない。

INITでaddress/countまでゼロにするのはソフトウェアの決定的な初期化方針。実機の未プログラム値を保証するものではなく、QUASI88の初期チャネル2 address=F3C8Hもハードウェア既定値として採用しない。

| API | スタックと動作 |
|---|---|
| `DMA-INIT` | `( context -- )`。全レジスタ・mode/status/F-Lをゼロへ。チャネルは無効 |
| `DMA-WRITE` | `( byte offset context -- )`。offset 0〜7の共有phaseに従うbyte書込、8はmode設定 |
| `DMA-READ` | `( offset context -- byte )`。0〜7は共有phaseに従うbyte読出し、8はstatus read/TC clear |
| `DMA-ADDRESS@` | `( channel context -- address )`。副作用なしの16bitアドレス |
| `DMA-COUNT@` | `( channel context -- count )`。low14bit count |
| `DMA-COUNT-WORD@` | `( channel context -- word )`。transfer typeを含む16bit count word |
| `DMA-TRANSFER@` | `( channel context -- transfer )`。count word bits15:14 |
| `DMA-MODE@` | `( context -- byte )`。mode設定値 |
| `DMA-ENABLED?` | `( channel context -- flag )`。modeのチャネルenable |
| `DMA-STATUS-PEEK` / `DMA-STATUS@` | `( context -- byte )`。診断用非破壊読出し / TC低4bitを消す読出し |
| `DMA-STEP` | `( channel context -- address transfer terminal performed )`。1byte cycle分の論理状態更新。メモリ転送はしない |

offsetはPC-8801の60H〜68Hから60Hを引いた値。offset 2×channelがaddress、2×channel+1がcount word。未接続のI/O層でこの変換を行う。byteは8bitへマスクし、count high byteの上位2bitも保存・読出しできる。

F/Lは全4チャネル、address/count、read/write間で共有し、低byte→高byte→低byteと進む。mode書込は低byteへ戻す。status読出しはF/Lを変えない。mode bits0〜3は各チャネルenable、bit4 rotating priority、bit5 extended write、bit6 TC STOP、bit7 AUTOLOAD。本段階ではbit4/5も保存するが、調停・信号幅の処理は実装しない。

transferは0=verify、1=I/O→memory、2=memory→I/O、3=illegal。3もレジスタ値として保持・読出しできるが、有効チャネルでのSTEPはDMA-TRANSFER-ERRORとして拒否し状態を変えない。

## STEP・終端・autoload

無効チャネルのSTEPは`0 0 FALSE FALSE`の4結果を返し、状態を変えない。有効な場合は、そのcycleが使うaddressとtransfer、TCの有無、TRUEを返す。countは転送回数−1で、count=0はそのcycleが終端。count=3FFFHなら16384 cycleで終端となる。各cycleでaddressは16bitで+1、count low14bitは−1して折り返し、transfer bitsは変えない。

終端で該当チャネルのTC statusを立てる。TC STOPならenableを消すが、AUTOLOAD中のチャネル2は例外で継続する。TC STOPなしではcountが折り返してもチャネルを無効にしない。DRQを続けるかは将来の接続側が決める。

AUTOLOAD中のチャネル2へのaddress/count byte書込みは、同じbyteをチャネル3へも写す。チャネル3は再読込元であると同時に、有効なら独立してSTEPできる。チャネル3を使うとそのレジスタも進むため、次の再読込値へ影響する。

チャネル2のTCではUPDATEを立て、古いaddress/countを通常どおり進めて再読込を保留する。次のチャネル2 STEP先頭でチャネル3のaddress/count/typeを非破壊で写し、新しい値をそのcycleへ使用する。完了時にUPDATEを消す。ただし新ブロックも1byteなら同cycleが再びTCとなり、次のUPDATEが立つ。別チャネルのSTEPは保留UPDATEを完了しない。

status readはTC bits0〜3だけを消し、UPDATE bit4は保持。mode書込でAUTOLOADを解除した場合はUPDATEを消して保留reloadを取消し、TC statusは保持する。RESETは全statusを消す。

STEPはこの論理cycleを原子的に更新し、使用したaddress/typeを返すAPI。将来のメモリ・CRTC callbackをまだ実行せず、失敗した外部転送を巻き戻す機能もない。HRQ/HLDA/DRQ/DACK/READY、TC pinの時間幅、DMA WAIT・scheduler時刻、テキスト転送は後続で接続する。

null/未初期化contextはDMA-STATE-ERROR（−8890）、offset/channel範囲外はDMA-INDEX-ERROR（−8891）、実行するtype=3はDMA-TRANSFER-ERROR（−8892）。autoload再読込元がtype=3の場合も、reload前に検査して状態不変で拒否する。メモリ領域の確保・寿命は呼出し側の責任。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/dma/registers.fs
```

固定ビルドのSigma 0.15.3で、全256 mode値、4チャネルのbyte読書き、共有phase、全合法transfer type、count0/16384 cycle、address折返し、TC/readclear/TC STOP、autoload書込mirror・遅延reload・UPDATEの各解除条件を人工データで検査する。2 contextと領域前後のguard、disabled固定4結果、illegal typeを含む失敗時の全状態不変も確認する。実ROM・実機DMA・描画の確認ではない。
