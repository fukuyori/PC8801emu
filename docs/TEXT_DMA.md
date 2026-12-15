# CRTCとDMAチャネル2のraw転送

`src/text-dma.fs`の`PC88-TEXT-DMA`は、[CRTC](CRTC.md)の表示有効状態と[8257](DMA.md)チャネル2を接続し、指定したbyte数をcaller-owned行バッファへ読む。今回は要求byte数が既知のraw転送であり、format全種類から行長を推測しない。文字・属性の解釈、字形、描画、走査時刻、DMA WAITはまだ接続しない。新規コードはMITで、参照ソースの転載・逐語翻訳ではない。

## API

| API | 契約 |
|---|---|
| `TEXT-DMA-INIT` | `( crtc dma buffer capacity context -- )`。`/TEXT-DMA` bytesのcaller-owned領域へ、初期化済みCRTC/DMAとbyte bufferを関連付ける |
| `TEXT-DMA-ROW` | `( bytes context -- count complete )`。チャネル2で指定byte数を取得。実際のbyte数と要求を満たしたかを返す |
| `TEXT-DMA-BUFFER@` | `( context -- addr count )`。今回の完了済みprefixを返す |
| `TEXT-DMA-READ` | `( address -- byte )`。16bit物理DMA読出し。CPUのページ表を使わない |

bufferはcapacity bytesを書ける領域。context、CRTC、DMA、MAIN RAM、Text RAM、GVRAM等とは別領域を呼出し側が確保する。容量と領域の寿命・非重複は呼出し側の契約で、実アドレス全体の所属判定は行わない。capacity=0の場合はbuffer=0も許可し、要求0だけを受け付ける。

`TD>CRTC/DMA/BUFFER/CAPACITY/SIZE/REQUESTED/REASON/TC-SEEN`が公開offset。セル値は`context offset + @`で読む。SIZEは有効prefix長で、それより後のbytesは前回値が残っていても使用しない。TC-SEENは今回の取得中に少なくとも1回TCを通過したか。REASONは`TD-COMPLETE`、`TD-DISPLAY-OFF`、`TD-DMA-DISABLED`、`TD-BAD-TRANSFER`のいずれか。

## 転送とstatus

要求0は0 TRUEで完了し、DMAを進めずUを立てない。VE=0で非空要求なら0 FALSE、理由DISPLAY-OFF。DMAの未使用transfer typeが不正でも実行しない場合はエラーにしない。表示中にチャネル2が無効なら0 FALSE、または完了済みprefixを返し、理由DMA-DISABLEDとCRTCのUを立てる。

有効ならDMA-STEPを1byteずつ呼び、返されたaddressを物理読出ししてbufferへ置く。TC自体では必ずしも取得を止めない。TC STOPによってチャネル2が無効になれば不足prefixで終了し、AUTOLOADなら次のチャネル2 cycleの再読込で続ける。TC STOPなしならcount折返し後も要求残量を取得する。uPD3301には8257 TCを直接入力するpinがなく、ここでは指定byte数が残っている間の転送要求をモデル化する。

transfer=2（memory→I/O）と0（VERIFY）を受け付ける。VERIFYでも実byteを渡すのはPC-88固有の互換方針で、[固定MAME pc8801.cppのdackv](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L304)が物理readからCRTCへ送り、verify_cb&lt;2&gt;へ接続していることに基づく。8257単体のVERIFY定義を変更したわけではなく、実機で測定済みとも扱わない。

transfer=1（I/O→memory）と3（illegal）はこのCRTC供給口では拒否する。AUTOLOADの保留時は次のcycleに実際に使うチャネル3のtypeも先に検査する。

要求を満たした場合も以前のUを自動消去しない。UのclearはCRTCのstatus readやSTARTの既存契約に従う。行の完了を画面全体の終了Eとして通知せず、IRQや帰線は生成しない。

## 物理メモリと精度

読出しはCPUのROM、TMODE、GVRAM面、8000Hウィンドウを通さない。[採用済み仕様](SPEC.md)に従い、N/V1Sは全範囲で物理MAIN RAM、V1H/V2ではF000H–FFFFHを専用Text RAM、それ以外を物理MAIN RAMから読む。FFFFHの次は8257の16bitアドレスが0000Hへ折り返す。

V1H/V2のF000H外は初版のMAIN方針であり、実機の範囲外DMA動作は未確定。CPUを選択・実行せず、CYCLESやページ表、MAIN/SUB RAMの内容を変更しない。

参照は固定[MAMEのDMA読出し・CRTC接続](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L290)、[uPD3301のDACK受信](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L493)、固定[QUASI88のテキスト読出し](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L428)。MAMEのTVRAM readbackとunderflowにはTODOがあるため、それらを完成した実機仕様の実装とは扱わない。

本段階のUは「表示有効で、要求したraw bytesを供給できなかった」という行単位の論理underflow。実際のFIFO期限、DRQ/READY、underrunでのbit7変化、画面全体への効果やIRQのタイミングは未実装。原本同様のFIFOや波形を再現したとの主張はしない。

## エラーと保持範囲

負の要求・不正容量等はTEXT-DMA-ARGUMENT-ERROR（−8923）、capacity超過はTEXT-DMA-CAPACITY-ERROR（−8921）。これらと初回transfer不正は、以前のrow metadata/bytes、CRTC、DMAを変更する前に拒否する。transfer不正はTEXT-DMA-TRANSFER-ERROR（−8922）。null/未初期化row contextはTEXT-DMA-STATE-ERROR（−8920）。関連CRTC/DMAの不正は各モジュールのエラー。

途中TCの後、AUTOLOAD先が未対応typeなら、その無効cycleへ入る前にエラーを返す。完了済みprefixとDMA進行を保持し、理由BAD-TRANSFER、CRTC Uを立てる。無効なreload自体は実行しない。行全体のロールバックは行わず、失敗後のprefix長はBUFFER@またはSIZEから取得する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/dma.fs
```

人工MAIN/Text/GVRAM/ROMだけを使用し、既知byte列、READ/VERIFY、TC停止・非停止・autoload、FFFFH折返しとEFFFH/F000H境界、VE無効・DMA無効・要求0、不正capacity/typeとprefix保持を検査する。2組のCRTC/DMA/行バッファの非混在も確認する。転送前後の両CPUコンテキスト全量・ページ表、MAIN/SUB/Text/GVRAM全bytesを比較し、物理readがそれらを変更しないことを確認する。私有ROM・実機画面は使用しない。
