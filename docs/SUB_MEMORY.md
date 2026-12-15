# 標準PC80S31のメモリとポート配置

`src/sub-memory.fs`は標準PC80S31のSUB側mapを既存Z80へ接続する独自MITコード。機種の参考は固定MAME `922fe7634458e210f17941c021cf597fa391323e`の[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)。ファイル名はKだが、標準`pc80s31_device`とK/VA派生classを含む。原本はBSD-3-Clause、copyright-holders: Angelo Salese, Olivier Galibert。本モジュールはマップ・定数という仕様上の事実から独自APIを構成し、コード・コメントの転載や逐語翻訳は行わない。

## 採用する標準map

| SUB address | 読出し | 書込み |
| --- | --- | --- |
| 0000H〜07FFH | 標準`disk.rom`の2048bytes | 無視 |
| 0800H〜1FFFH | FFH。MAMEの8KiB ROM regionの未ロード部分 | 無視 |
| 2000H〜3FFFH | 00H。参照program mapの未割当部分 | 無視 |
| 4000H〜7FFFH | 独立した16KiB work RAM | 同じRAMへ |
| 8000H〜FFFFH | 00H。参照program mapの未割当部分 | 無視 |

未割当program値はI/Oの既定FFとは区別する。固定MAMEの`fdc_map`はunmap値を変更せず、[addrmap.cpp constructor](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/addrmap.cpp#L767)の`m_unmapval=0`、[emumem_aspace.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/emumem_aspace.cpp#L730)の値適用に従い00Hを採用する。ROM regionだけは`ROMREGION_ERASEFF`が明示される。一方`fdc_io`は`unmap_value_high()`を指定するため、未登録portのINはFFH。これらは参照実装由来の初版方針で、実機open busの実測ではない。

ROMはロード元storageをそのままread pageへ借用する。書込み先にROM裏RAMは用意しない。未ロードregion用FF pageと未割当用zero pageもread-onlyで共有し、4000H〜7FFFHだけをSUB-RAMへmapする。実装のバッキング配列は既存64KiBだが、全域を実機RAMとして公開するものではない。再現可能な初期値としてINITでバッキング全域を0にする。参照実装の未規定RAM初期値を保証したとはしない。

## QUASI88との差異

固定QUASI88 `b74475c0ad245b2f45cbd1737f9223f175dc3152`の[memory.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/memory.c#L384)は2KiB ROMを8KiBへ複製し、さらに2000H〜3FFFHにもcopyする。[pc88sub.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88sub.c#L40)のreadはaddress&7FFFHなのでROM/RAMは上位にもaliasし、C000H〜FFFFHのwriteもRAMへ届く。初期RAMもFFHである。

初版は標準deviceとK deviceを分離しているMAMEのmapを採用し、このmirror/aliasは追加しない。QUASI88の挙動が実機で誤りと判断したものではない。未改変ROMの起動やゲーム側codeで差が問題になったら、命令・addressログから確認する。ROMパッチや別機種用mapへの変更は黙って行わない。

## APIと固定profile

`PC88-SUB-MEMORY` vocabularyの`SUB-MEMORY-INIT ( -- )`が標準ROM readyと2048byteサイズを検査し、SUB CPU・RAMを初期化してmapを構築する。MAIN/SUBのいずれかが実行中なら変更前に−8803で拒否する。必要ROM不足は`SUB-ROM-NOT-READY`（−9020）、サイズ不一致は`SUB-ROM-SIZE-ERROR`（−9021）。失敗時に旧SUB context/RAMを変更しない。MAINの全context・RAMは成功時も保持する。

`SUB-FIXED-ACK ( -- byte )`をSUBのINT応答hookへ登録し、常に00Hを返す。標準PC80S31のIM0応答NOPという参考方針で、IRQの発生源そのものは後続FDC task。I/O F0Hに書いてvectorを変更するK用動作は登録しない。

`SUB-MEMORY-MAP ( -- )`は既存SUBのregister/RAMを初期化せずmapと固定ACKだけを再接続する。INIT同様にbusy/ROM検査を行ってからSUBを明示選択するので、idleでMAIN選択中に呼んでもMAINへSUBのmapを書かない。

| 定数で公開するport | 担当する予定の動作 |
| --- | --- |
| F8H | readでTC、writeでmotor |
| FAH / FBH | FDC status / FIFO |
| FCH / FDH / FEH / FFH | SUB側8255 A/B/C/control。HOST側にもFCH〜FFHを使う |

ポートの定数を定義した段階で、8255/FDC handlerを実装・登録したとはしない。`SUB-IO-ATTACH`と個々のdevice attachは起動側が実施する。F7Hのprinter出力は未登録のOUT既定無視、K型のF0H vector/F4H drive modeも未登録。K用8KiB ROMや2DD/2HD動作を標準へ混在させない。

参考metadataはSUB CPU 4MHz（既存SUB-HZ）、FDC入力8MHz、300rpm、250000bit/s。固定MAMEにもclock構成の確認TODOがあり、実機測定値として扱わない。定数だけでmotorや転送時間が実装済みとはしない。

INITはSUB CPUのport callback等も初期化する。machine reset側は各deviceを再attachし、schedulerの時刻原点も再構成する。ROMのready/内容を変更する前にCPUを停止し、再ロード後にINITし直す。高速なplain read pageはアクセスごとにreadyを検査せず、ROMをresetしたまま実行しない契約。実行中pointer・ROM内容を配布SAVESYSへ保存しない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/sub-memory.fs
# 手元の標準ROMがある場合だけ実行する
.\.work\sigma-fixed\bin\sigma.exe tests/disk/sub-memory-local.fs
```

固定Sigma0.15.3で人工試験196659件が成功した。全65536addressのread/writeと物理RAM非alias、ROM不変、MAIN全context/RAM保持、実LD/HALT、IM0 NOPの6T/PC/SP/HALT、未登録K port、失敗時SUB全context/RAM保持と明示resetを確認する。非破壊のMAP直接呼出しもMAIN選択状態から試験する。

local-only試験2053件は既存`roms/pc80s31/disk.rom`をread-onlyで読み、全2048byteのCPU map一致、ROM書込み無視、7DFH/7E0HがMAMEのROM_FILLで置換されていないことを確認する。ファイルSHA-1は固定MAME標準値`bb7103a0818850a039c67ff666a31ce49a8d516f`と一致した。ROM bytesを出力・fixture化せず、ローカルファイルをGitへ追加しない。

これはmapと未改変保持の検査である。実ROMの命令実行、8255通信、FDC動作、DISK-BASICやゲームの起動成功を意味しない。
