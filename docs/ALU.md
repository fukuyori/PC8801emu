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
