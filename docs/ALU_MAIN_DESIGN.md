# ALUのMAIN CPU接続方針

2682で接続前に決定した仕様。既存の[ALU演算](ALU.md)をCPUへ接続する2683と、その境界試験2684の受入条件を定める。runtimeの接続はこの文書だけでは実装済みにならない。

## 根拠と優先順位

固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) の `pc8801mk2sr_state::flush_gvram_access`、`alu_ctrl2_w`、`main_map`、`main_io` と、基底の `misc_ctrl_w`、`vram_select_w` を照合した。原本はBSD-3-Clauseで、著作者は原本に保持される。コードを転載せず、次の接続上の事実を独自Forth実装へ反映する。

| MISC bit6 | CONTROL2 bit7 (GAM) | C000..FFFFのアクセス |
| --- | --- | --- |
| 0 | 任意 | 通常の5C..5F選択によるGVRAM、またはMAIN/Text RAM |
| 1 | 0 | 通常RAM/Text。GVRAM選択は3へ変更される |
| 1 | 1 | ALU読出し・書込。GVRAM選択は3へ変更される |

bit6が1なら、GAMが0でも通常GVRAM選択のラッチを3へ戻す。bit6を0へ戻しても、以前選んでいたplaneを復元しない。MISC書込、CONTROL2書込、5C..5F選択書込はいずれもこの判定を行う。bit6が1の間に5Cへ書いても選択は3に戻り、5C読出しはF8となる。選択3による通常RAM/Textの内訳は既存の起動mode・MISC bit4に従う。

port34はCONTROL1だけを下位byteで更新し、memory viewを切り替えない。port35はCONTROL2の全byteを保存してからviewを更新する。port34/35の読出しは追加しない。上位port byteは既存dispatchに従って無視する。

ALU有効時はC000..FFFF全域を対象とし、offsetはaddress & 3FFF。可視画面の末尾を越える384byteも通常の物理GVRAMとして扱う。readは3planeをラッチし比較byteを返す。writeは既存ALU-WRITEを使う。通常RAM/Textへのwriteを同時に行わない。opcode fetchを含め、CPUがこの範囲を読む場合は同じALU経路になる。SUBのaddress spaceは変更しない。

## 実装の接続点

`memory.fs`の既存MAIN-TOP-REMAP本体を内部wordへ移し、同名の公開wordをDEFERにする。初期targetは既存本体とする。この接続点はport更新時のmap変更に使い、通常RAMへの各byteアクセスにはDEFERを追加しない。未接続状態のmemory試験は既存のまま通す。

新しい`src/alu-main.fs`にPC88-ALU-MAINを置く。callerが接続contextを確保し、初期化済みALUを借用する。ALUのGVRAM baseはmemory.fsのGRAPHICS-RAMと同一であることを検査し、別の画像bufferをCPU用として誤接続しない。接続context・ALU・GVRAM descriptorとbackingを重ねない。borrowed領域の寿命はcallerが保持する。

予定APIはAM-INIT、AM-ATTACH、AM-DETACH、AM-RESET。正確なstack effectとlayoutは2683の実装文書へ記録する。接続の交換・初期化・解除・明示RESETはSCHED-IDLEを要求する。CPUが実行するport34/35 wrapperとmemory callbackはMAINであることを検査し、SUB実行中の誤呼出しを拒否する。同じMAINへのCPU-SELECTは既存CPU実装上のno-opなので、通常のOUTによるremapを許可する。read/write callbackから別CPUを選択したりschedulerを再帰実行したりしない。

remap wrapperはMISC bit6に従ってGVRAM-SELECTを必要なら3へ更新し、保存した通常remapを実行後、ALU有効時だけMAINのC0..FF read/write pageをMAP-IOへ変更する。MAIN IO-READ-XT/IO-WRITE-XTに置くwrapperは、ALU有効かつC000..FFFFの場合だけALUへ送り、その他は保存した旧callbackへ引き渡す。ALU無効化時は通常remapがdirect pageを再構築する。mode判定と借用先検査はALU物理アクセス前に行う。

## 所有権とreset

プロジェクト方針として単一の接続を持つ。ATTACHは新contextと借用先を検査してから旧接続を解除する。最初の接続時にremap target、MAINのmemory read/write callback、MAIN OUT34/35を保存する。同じcontextへの再ATTACHは元の保存先を維持する。

DETACHは、各targetに自分のwrapperが残る場合だけ保存先へ戻す。他ownerが差し替えたtargetは上書きしない。自分のremap hookを解除できた場合は通常remapを再実行してALUのMAP-IOを除去する。foreign remapへ変更済みなら、そのownerがmapを管理する。detachを別CPUのactive状態から呼ぶ場合もMAINのmap/callbackを操作し、最後にCPU状態を保存する。SUBのtableを変更しない。

IO-RESETはport tableを消去するため、呼出し後は明示的に再ATTACHする。MAIN-MEMORY-INITはCPU callbackとmapを作り直すため、**先にDETACHし、MAIN-MEMORY-INIT、ALU-RESET、再ATTACH**の順で機械のcold初期化を行う。接続中のCPU再初期化を自動追跡する契約にはしない。

AM-RESETはALU制御とラッチを既存ALU-RESETで0にして、現在のMAIN modeからmapを再構築する。GVRAM、MAIN RAM、Text RAMを消去しない。MISC等の本体registerのresetは本体初期化が担当する。これはALU単体の明示reset契約であり、機械全体のwarm reset完了を意味しない。

## 2683/2684の検証

- 合成ROMを用い、4起動modeとMISC bit4/6、GAM、4つの通常選択を独立した表へ照合する。ALUを無効に戻した後も旧planeへ戻らないことを確認する。
- port34/35、32、5C..5Fからの切替と上位byte alias、5C status、通常RAM/Text/GVRAMの非混在を調べる。
- C000、F000、可視末尾、padding、FFFFのread/write、比較ラッチ・復元・片方向転送を確認する。
- 実Z80のLD read/write、ALU領域でのopcode fetch、MAIN/SUB切替とCPU実行中のport remapを使う。
- 未接続memory全回帰、ALU state/logic/transfer全回帰を実行する。旧callbackへのfallback、条件付き復元、無効交換の非破壊性、IO-RESET再ATTACH、cold初期化手順を確認する。

ここで接続するGVRAM writeはCPU実行中の物理書込である。走査線ごとの画面再現、VRAM wait、front/backend間の時刻付きgraphics journalは2354で扱う。ROMによる描画、実機との画像比較、全機械bootはこの単位の人工試験で確認済みとしない。
