# IRQ優先順位・マスク・保留

`src/irq.fs`の`PC88-IRQ`はPC-88の本体IRQ制御を独立したcaller-owned状態として扱う。固定MAMEの本体制御と8214モデルに合わせた初版であり、実機の電気的なタイミング保証ではない。CPUのIFFやINT線・I/Oへの接続は [IRQ_CPU.md](IRQ_CPU.md) に分ける。

## API

`CREATE controller /IRQ ALLOT`でCELL境界へ確保し、`IRQ-RESET`する。`/IRQ`は8セル（Sigmaで64バイト）。contextを最後の引数に渡す。

| API | 契約 |
| --- | --- |
| `IRQ-RESET ( irq -- )` | enable/pending/request/lineを消し、未選択・非blockへ戻す |
| `IRQ-MASK! ( byte irq -- )` | E6下位3bitを解釈。bit2→RXRDY、bit1→VRTC、bit0→CLOCK、1=enable |
| `IRQ-LEVEL! ( byte irq -- )` | E4下位4bitを解釈し選択blockを解除、即再評価 |
| `IRQ-EVENT ( source irq -- )` | source0〜2のedge。enabledならrequest、maskedならpendingへ1bit保持 |
| `IRQ-RAW! ( asserted source irq -- )` | source0〜7のPIC入力を正規化したrequestを直接更新。E6を通さない |
| `IRQ-LINE? ( irq -- flag )` | 現在のINT出力 |
| `IRQ-ACTIVE ( irq -- source flag )` | 出力があれば選択sourceとtrue、なければ0 false |
| `IRQ-ACK ( irq -- vector )` | 選択済みrequestだけ解除し、source×2を返す。inactive時は−8873 |

sourceは0 RXRDY、1 VRTC、2 CLOCK、3 INT3、4 OPN/INT4、5 INT5、6/7外部FDC割込。数値0が最高優先。初版対象外機器も番号として保持するが、機器自体を実装するものではない。上位sourceの実際の接続・OPN gateは後続で追加する。

E4のbit3=0では`source < (byte & 7)`だけが選択可能。bit3=1では閾値を無視して8sourceを対象にする。RESETの診断LEVEL値8は、MAME PICの初期SGS=0による閾値bypassを表す正規化値であり、実機E4のreadback値とはしない。enableが0なので、RESET直後の低3sourceのeventはmasked pendingとなる。

byteは0〜255、RAW sourceは0〜7、EVENT sourceは0〜2。範囲外は−8872を返し状態を変更しない。ポインタ・領域サイズの有効性は呼出側が保証する。

## 保留・ラッチの方針

pendingはマスク中に発生した低3sourceのedgeを保持し、同じsourceの複数edgeは1bitにまとめる。E6で有効化するとpendingを消費してrequestへ移す。既にrequestになっているsourceをE6で無効化するとrequestを解除するが、そのeventをpendingへ戻さない。

選択後はsourceをラッチして再選択をblockする。後から高優先sourceが要求されても、E4書込みでblockを解除するまでは選択sourceを変えない。ACKは選択requestだけを解除する。別requestが残っている場合、固定MAMEの`int_dis_hack`に従いlineと古い選択を保持するため、E4前の再ACKも同じvectorとなる。全requestが消えるとblockとlineを解除し、次のrequestを新たに選択できる。

これらは固定MAMEの互換動作で、8214の全ピン・クロックを再現する汎用部品モデルではない。原本にもPC-88の8212との接続や`int_dis_hack`にTODOがある。実ROMでのACK・E4・マスク操作を後続で確認する。

## 出典と差異

- [MAME本体IRQ](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp)：`irq_mask_w/check_irq/assert_irq/int_ack_cb`。
- [MAME 8214](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8214.cpp)：選択順、block、E4更新、全request解除時の扱い。
- [PC-88設定](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)：`set_int_dis_hack(true)`を採用する構成。
- [QUASI88 intr.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/intr.c)と`pc88main.c`：マスク中eventの破棄、ACK後level=0、bit3でlevel7へ丸める扱いがMAMEと異なる。bit3自体も原本が未解明と記載する。両者一致とはせず、今回の初版はMAMEを選択した。

MAME由来の処理はBSD-3-Clause派生。Curt Coder、Angelo Saleseの表示と[条件全文](../LICENSES/BSD-3-Clause-MAME.txt)を保持する。QUASI88のコードは転載していない。

## 試験

`sigma tests/irq/controller.fs`。固定Sigma 0.15.3で565項目が成功した。16通りのE4×8source、全255非空request集合、8通りE6、masked pending、ラッチ元のマスク、ACKと再受付、2context、誤引数時の不変性を確認する。
