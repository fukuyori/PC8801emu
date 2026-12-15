# SR GVRAM ALU

`src/alu.fs` は独立MITのForth実装。固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc88_alu.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_alu.cpp) で制御byteと3plane読出しラッチの形式事実を確認した。原本はBSD-3-Clause、Angelo Salese。コードやコメントは転載・翻訳しない。

`PC88-ALU` vocabulary、`/ALU` は7cells。初期化済みの [GVRAM view](GVRAM.md) を借用し、制御2byteとBlue/Red/Greenのラッチ各1byteを保持する。physical GVRAM自体を複製しない。

| API | 契約 |
| --- | --- |
| `ALU-INIT ( gvram alu -- )` | caller context構築。制御・ラッチを0、GVRAMを消去しない |
| `ALU-RESET ( alu -- )` | 制御・ラッチだけ0へ、借用先を保持 |
| `ALU-CONTROL1! / ALU-CONTROL2! ( value alu -- )` | 下位8bit保持。port34/35接続やmemory view切替はまだ行わない |
| `ALU-CONTROL1@ / ALU-CONTROL2@ ( alu -- byte )` | 非消費getter |
| `ALU-LATCH ( offset alu -- )` | offset0..16383の同位置を3planeから取り込み、全検査・読出し後に3ラッチを更新 |
| `ALU-LATCH@ ( plane alu -- byte )` | plane0..2の保存値を取得。RAMを再読しない |

RAMが変更されても保存ラッチは次のLATCHまで変わらない。異なるALU contextは別ラッチを持てる。physical APIは範囲外offsetを拒否する。原本busの`offset & 3fff`相当のaddress decodeは後続のCPU glueで行う。plane末尾384byteもALU物理アクセスの対象で、表示の可視範囲には制限しない。

null/marker/source不正は−9300、plane/offset/領域重複は−9301。borrowed GVRAM contextの検査エラーは元の−9120を伝える。ALU contextをGVRAM descriptorや3plane backingと重ねず、borrowed領域の確保と寿命はcallerが管理する。失敗前にラッチを更新せず、callbackを呼ばない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/alu-state.fs
```

固定Sigma0.15.3で49,941 checks成功。制御byte全256、全16384offset×3plane（padding込み）の別値取込、RAM変更後の保持と明示再取込、2context、reset、guard、不正操作時の全state保持を確認した。比較読出し・論理演算は2460、ラッチ復元/plane転送は2461、CPUの拡張アクセス/port glueは2462へ残す。ROM、実機、CPU ALUアクセスは未検証。

## 比較読出しと論理演算

`ALU-READ ( offset alu -- byte )` は3planeをラッチへ取り込んで比較値を返す。`ALU-COMPARE ( alu -- byte )` は保存ラッチだけを使う非消費getter。CONTROL2 bits0/1/2をBlue/Red/Greenの比較色として、各bit位置の3plane色が一致する場所を1として返す。比較色0も反転を含む完全一致で判定し、高位bitは比較に影響しない。

`ALU-LOGIC ( value offset alu -- )` はRMW論理演算のhelper。CONTROL1の各planeの下位bitと4bit上のbitの組を00=clear/01=set/10=XOR/11=保持として、GVRAMの現値へvalue下位byteを適用する。3planeとも読出し・結果計算を済ませてから書き込む。保存ラッチを読み書きしない。CONTROL1 bits3/7はこの演算では無視する。

このhelperはCONTROL2のwrite modeにかかわらず論理演算を明示実行する。実CPUのwrite dispatcherはCONTROL2 bits4/5に従ってmode00だけをここへ送り、その他のrestore/transferを2461で実装する。helperを全ALU書込動作と混同しない。内部のbyte計算wordは有効なplane0..2とbyte値を前提にし、hardware bus APIではない。

固定Sigma0.15.3の `tests/graphics/alu-logic.fs` は1,310,721 checks成功。3plane×4演算×全256既存byte×全256dataを独立式へ比較し、CONTROL1全256値でmixed3plane書込とラッチ保持を確認した。比較はCONTROL2全256値と各pixelのGVRAM色完全一致を照合し、読み出し後のpure getterも比較した。既存state49,941 checksも成功。実CPU/ROM/実機のALU動作は後続。

## 書込modeとラッチ転送

`ALU-WRITE ( value offset alu -- )` はCONTROL2 bits4/5で次の処理を選ぶ。CONTROL1の演算選択はmode00でだけ使い、それ以外ではwrite dataを使わない。各modeとも保存ラッチを変更しない。

| CONTROL2 & 30H | 動作 |
| --- | --- |
| 00H | 現GVRAMへ `ALU-LOGIC` のclear/set/XOR/保持 |
| 10H | Blue/Red/Greenの3ラッチを宛先各planeへ復元 |
| 20H | Redラッチを宛先Blue planeだけへ転送 |
| 30H | Blueラッチを宛先Red planeだけへ転送 |

plane名と転送先は原本の実アドレスに基づく。原本コメントのswapという語から相互交換を実装しない。source GVRAMを再読せず、最後のALU readで保存した値を使う。比較色bits0..2やbit7などをこのwrite mode選択へ混ぜない。bit7によるCPU memory viewの切替は2462で扱う。

固定Sigma0.15.3で `tests/graphics/alu-transfer.fs` の393,223 checks成功。CONTROL2全256値×data全256値の書込後3planeと保存ラッチを独立期待式へ比較した。00Hの既存論理、片方向転送の他plane保持、write data無視、source RAM変更後の保存値使用、可視末尾/物理padding/offset16383、不正offset時の全RAM/context保持を含む。CPU port/view、ROM、実機は未検証。
