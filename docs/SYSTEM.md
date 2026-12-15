# BASICモードとDIP入力

`src/system.fs` はN/V1S/V1H/V2のboot/reset設定とIN30/31のDIP読出しを提供する新規MITコード。I/O bitと既定値は[固定MAME pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L1073)のpc8801/mk2sr DSW1/DSW2/CTRL表を参照した。mode tupleは[固定QUASI88 pc88main.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88main.c)のboot選択と[bit定義](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88main.h#L23)を照合した。bitの事実を参照し、原コードやコメントの転載・逐語翻訳はしていない。

MAME対象ファイルはBSD-3-Clause、copyright-holder Angelo Salese。QUASI88当該Cには個別著作権表記がなくroot LICENSEはBSD-3-Clause、Copyright(c)2026 Bubioで、その他の部品は個別条件を持つ。本モジュールは両者のコードを取り込まず、独自の設定・検査・登録APIを構成した。

## modeと固定DIP表

| mode | DSW1 bit0 | DSW2 bits7:6 | 既定IN30 | 既定IN31 | 起動BASIC / F000Hの高速Text機能 |
| --- | ---: | ---: | ---: | ---: | --- |
| N | 0 | 80H | D2H | B9H | N80 / 無効 |
| V1S | 1 | 80H | D3H | B9H | N88 / 無効 |
| V1H | 1 | C0H | D3H | F9H | N88 / 有効 |
| V2 | 1 | 40H | D3H | 79H | N88 / 有効 |

MAME mk2srのmode以外の既定bitsはDSW1 D2H、DSW2 39H。NをV1・standardへ正規化する上表はQUASI88のboot方針であり、MAMEの独立した物理switch全組合せを再現する表ではない。N/V1S/V1H/V2の差と既存メモリモデルを一貫させるため採用する。

DSW1のmode以外はterminal、text width/height、S/DEL指定、memory-wait、SING関連入力。DSW2の下位6bitsはparity、character length、stop、X、duplex入力。これらを読めることはUSART、CMT、printer、wait、表示設定が実装済みという意味ではない。40/80桁や20/25行は後のfirmware/CRTC設定とも関係し、DIP書込みから表示を直接変更しない。

## APIとreset契約

`PC88-SYSTEM` vocabularyを使用する。

| API | スタックと動作 |
| --- | --- |
| `SYSTEM-MODE-RESET` | `( mode -- )` boot/reset時にROM modeとMAINの初期mappingを一体で更新 |
| `SYSTEM-DIPS!` | `( dsw1 dsw2 -- )` 非mode bitsだけ保存。DSW1はFEH、DSW2は3FHでmask |
| `SYSTEM-DSW1@` / `SYSTEM-DSW2@` | `( -- byte )` 保存optionと現在のROM modeから有効DIPを合成 |
| `SYSTEM-ATTACH` | `( -- )` MAIN-INの30/31だけ登録 |
| `SYSTEM-MONITOR!` | `( 15\|24 -- )` IN40 bit1を15kHz=1、24kHz=0へ設定 |
| `SYSTEM-ROMBOOT!` | `( flag -- )` IN40 bit3をROM boot=1、disk auto-boot=0へ設定 |
| `SYSTEM-INPUT!` | `( byte -- )` IN40の静的入力を明示設定。RTC/VRTC bits4/5はCFH maskで除く |
| `SYSTEM-DEFAULTS` | `( -- )` 非mode DIPをD2H/39H、静的IN40をC2Hへ戻す。modeやmemoryは変更しない |

DSW1 bit0、DSW2 bits7/6をraw DIP引数からは採用しない。raw値がmodeと矛盾しても、自動mode変更やmapping変更をせず、上表のmode bitsを合成して読む。setterの入力はmaskで8bitへ収まる。hostが低水準の `ROM-MODE!` だけを直接呼ぶとmemoryと分離するため、本体起動構成の変更には `SYSTEM-MODE-RESET` を使う。

MODE-RESETはlive changeではない。schedulerを停止した初期化/reset段階でcallerが呼び、MAIN/SUBいずれかのCPU-RUN中なら変更前に-8803で拒否する。modeと全ROM readyを事前検査した後、既存 `MAIN-MEMORY-INIT` でMAIN CPU、64KiB RAM、Text RAM、GVRAMを初期化してmappingを構築する。SUBの全CPU context・RAMは保持する。V1H/V2のTMODE、ROM裏RAMなどの規則は [MEMORY.md](MEMORY.md) に従う。不正mode、必要ROM不足では選択modeやmemoryを変更しない。

CPU初期化でport callbackとINT応答hookは解除される。MODE-RESET自身はscheduler、IRQ、RTC origin、device hookを再構成しない。machine-resetのcallerが明示的に再seed/rebind/reinitializeする。基本の登録例は次のとおり。

```forth
ROM-MODE-V2 SYSTEM-MODE-RESET
MAIN-IO-ATTACH
SYSTEM-ATTACH
```

他deviceの再attachやRTC初期化も必要な場合はcallerが続ける。IO-RESET後もSYSTEM-ATTACHが必要だが、DIP option自体は保持される。IN30/31とOUT31 GFX/OUT32 MISCは別のhandler表なので相互に上書きしない。SUBの30/31には登録せず、SUB実行中からMAINのport handlerを直接呼ぶことも拒否する。

## IN40の静的入力

既定C2HはMAME CTRL既定のunknown高位bits、15kHz monitor、disk auto-bootに対応する。monitorとboot setterはbits1/3だけを変え、他の静的入力を保持する。SYSTEM-INPUT!はprinter busy(bit0)、CMT comparator(bit2)など未接続信号を人工入力として明示設定するためのもので、serial/printer/CMTの実deviceを動かさない。動的DATA/VRTCの合成と仮想時刻は [RTC_IO.md](RTC_IO.md) の担当。15/24設定だけでCRTC周期や画面clockを変更したとはしない。

## 人工試験

```text
<Sigma実行ファイル> tests/system/modes.fs
```

固定Sigma 0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` で5294件が成功した。4modeの固定DIP表と各byte全256値、全port high byte、ROM裏RAM/MMODE/TMODE/reset、SUB全state/RAM保持、IN/OUT表の分離、実IN命令、monitor/boot、reset時の設定保持、無効mode・missingROM・busy時の失敗不変を含む。ROMはForth内で自己作成したパターンだけを使い、実ROMや外部ファイルを読み込まない。
