# ALUのCPU接続

`src/alu-main.fs`のPC88-ALU-MAINは[採用仕様](ALU_MAIN_DESIGN.md)に従う独自MIT実装。callerは`/ALU-MAIN`（7cells、64bit Sigmaで56byte）を確保する。借用するALU/GVRAMは接続中、有効なまま保持する。GVRAM baseはmemory.fsのGRAPHICS-RAMに一致させる。

| API | stack effectと契約 |
| --- | --- |
| AM-INIT | `( alu binding -- )` 接続contextを構築。接続中contextの消去、領域重複、別GVRAM backingを拒否する |
| AM-ATTACH | `( binding -- )` 新contextを検査後に旧bindingを解除し、MAIN remap/memory callback/OUT34・35を借用する |
| AM-DETACH | `( binding -- )` 現bindingの場合だけ、自分のwrapperを旧targetへ戻す。他ownerの差替を保持する |
| AM-RESET | `( binding -- )` 借用ALUをresetし、接続中なら現在のMAIN modeからmapを再構築する。GVRAM/RAMは消去しない |

以上の操作はSCHED-IDLEが必要。ATTACH/DETACHはMAINを選択して操作しCPU-FLUSHするため、呼出し後のactive CPUはMAINとなる。SUBで実行中の直接呼出しは拒否する。CPUが実行するOUT34/35は通常のMAIN callbackとして使える。

MISC bit6が1なら、GAMが0でも通常bank選択を3へ戻す。GAMが1ならC000..FFFFをALU callbackへ切り替える。bit6を0へ戻した後は通常RAM/Textとなり、以前のGVRAM planeを復元しない。ALUの借用先はremapとcallbackで再検査する。接続中にALU/GVRAM descriptorを別領域へ再初期化しない。

memory callbackはALU有効時のC000..FFFFだけを処理し、その他は保存した旧callbackへ渡す。opcode fetchも同じread pageを使用する。非ALU側の通常direct memory accessは既存のpage table経路を維持する。

同じbindingへの再ATTACHは元の保存先を維持する。IO-RESET後は明示再ATTACHが必要。CPUを再初期化する場合はDETACH→MAIN-MEMORY-INIT→ALU-RESET→ATTACHの順とする。他ownerがremapやcallbackを差し替えた後の明示再ATTACHは、そのownerとの調整をcallerが行う。共有するALUを、別の接続contextからreset・再初期化しない。

−9302 AM-STATE-ERRORはmarker/null・接続中消去・SUB実行中の誤呼出し、−9303 AM-ARGUMENT-ERRORは領域重複・別backing。SCHEDやALU/GVRAMの検査errorは元の値を返す。保存先remapなどcallerのcallbackが途中でthrowした際のmap変更をrollbackする契約はない。明示的に接続状態を診断して再初期化する。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/graphics/alu-main.fs
```

2683の固定Sigma0.15.3試験は35 checks、失敗0。通常plane→RAM→ALU→RAMの切替、全3plane比較/書込とMAIN backing保持、上位port alias、旧callbackへのfallbackと条件付き復元、IO-RESET再ATTACH、SUBからのdetach、実LD read/writeとCPU実行中OUT35、ALU resetでのRAM保持を人工入力で確認した。全mode・境界・opcode fetchの追加は2684で検証する。実ROM描画、raster/wait、全機械bootは未検証。
