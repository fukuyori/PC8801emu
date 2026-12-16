# OPN IRQとMAIN PIC

`src/audio/opn-irq.fs` は、OPN driver所有のTimer IRQをMAIN PICのsource4へ渡し、MISC32 bit7のIRQ maskを反映する。MAMEのMISC32仕様ではbit7=1がsound IRQ mask、bit7=0がIRQ enableで、enable時の書込みは保持pending状態をPICへ再投入する。

依存する`opn-main.fs`、`opn-driver.fs`、`irq-cpu.fs`を先に読み込む。初期化後、`MAIN-OPN-IRQ-INIT`でPICを初期化し、`MAIN-OPN-IRQ-ATTACH ( driver -- )`で開始済みODへedge observerを接続する。MAIN $44/$45は`MAIN-OPN-TIMED-ATTACH ( bus -- )`で同じfront busへ接続する。

Timer IRQ edgeはMISC32 bit7が0のときだけPIC raw source4へ反映する。bit7を1にしてもPICに既に立っている要求は消さない。bit7=0の各書込みではbackendの現在IRQ levelを再反映するため、PIC ACK後にtimer pendingが残っていれば再要求される。timer linefallがmask中に起きた場合もPIC要求を保持し、再enable時に現在levelへ同期する。MISC書込み後処理は`MAIN-MISC!`の通常memory remap後に呼ぶ。

確認済みの実CPU試験は、OUT44/45のbackend配送（[OPN_TIMED_BUS.md](OPN_TIMED_BUS.md)）、OUT32のmask/再enable、PIC source4のraw/ACK/linefallを含む。PIC配線試験ではbackend OPT IRQ levelをfixtureから設定し、driverのedge同期APIを通した。Timer register設定から期限発火までをCPU命令だけで駆動する試験は未実施。

参照: [固定MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L3213-L3265)。
