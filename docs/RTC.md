# uPD1990Aのシリアル状態

正常な秒・日付の進行と明示Unix seedは [RTCカレンダー](RTC_CALENDAR.md) を参照。
仮想nsと時刻付きpin操作、TIME_SET後のhold再開は [RTC時間コンテキスト](RTC_CLOCK.md) を参照。

`src/rtc.fs` はPC-88のuPD1990A用の40bitシリアル状態を実装する。固定時刻seedとコマンド・シフトの検証段階で、時計の自動進行、ホスト時刻取得、TP/test modeの時間進行、周期DOUT波形は未実装。port10/40やスケジューラへの接続は次の作業で追加する。600Hzの本体割り込みはこのRTCとは別の信号である。

固定[MAMEのupd1990a.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd1990a.cpp)と[ヘッダー](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd1990a.h)の状態処理をForthへ移したBSD-3-Clause派生物。copyright-holders: Curt Coder, hap。条件全文は `LICENSES/BSD-3-Clause-RTC.txt`。caller-owned配置、1990-onlyへの限定、raw seed APIと引数検証を追加した。

## 状態とAPI

`PC88-RTC` vocabularyを使用する。callerが `/RTC` bytesを確保し、最初に `RTC-INIT` を呼ぶ。CS/OEはPC-88配線として1固定で扱う。ソフト初期化時にcounter/shift、year、command、DIN/STB/CLK/DOUT、held/test、TP選択値を0にする。uPD1990Aに存在しないRESET pinはモデル化しない。この初期値は実機電源投入時の時刻保証ではない。

| API | スタックと契約 |
| --- | --- |
| `RTC-INIT` | `( rtc -- )` ソフト初期化 |
| `RTC-SEED` | `( raw5addr year rtc -- )` counter5bytesと独立yearを更新 |
| `RTC-CONTROL!` | `( byte rtc -- )` 下位8bitを採用。bits0..2は未ラッチcommand、bit3はDIN |
| `RTC-STB!` / `RTC-CLK!` | `( flag rtc -- )` 0はlow、それ以外はhighへ正規化 |
| `RTC-DATA@` | `( rtc -- bit )` 現在のシリアルDOUT（0/1） |
| `RTC-TIME` / `RTC-SHIFT-DATA` | `( rtc -- addr 5 )` counter/shiftの借用ビュー |
| `RTC-YEAR@` / `RTC-COMMAND@` | `( rtc -- n )` 独立year/ラッチ済command |
| `RTC-HELD?` / `RTC-TEST?` | `( rtc -- flag )` counter hold/test状態 |
| `RTC-TP-HZ@` | `( rtc -- hz\|0 )` 公称TP設定値。波形生成済みを意味しない |

SEEDは診断用のraw契約で、5bytesの有効なメモリをcallerが用意する。null pointer、yearの0〜9999の範囲外は状態更新前に拒否する（`RTC-ARGUMENT-ERROR`、−8930）。raw bytesのBCDや曜日が不正でも補正しない。SEEDはshift、command、edge履歴を変更せず、読み出しへ反映するにはTIME_READを改めて適用する。実行中contextと借用pointerはSAVESYSに保存せず、起動時に再構築する。

## 転送形式とエッジ

通常形式の5bytesは秒BCD、分BCD、時BCD、日BCD、`(月のbinary値<<4)|曜日0..6`。日曜を0とする。yearは独立metadataで、40bitシリアル転送にもTIME_SETにも含まれない。TIME_SETはゲストからのraw5bytesをそのままcounterへコピーし、yearを保持する。

MAMEのSTB/CLK立上り方式を一貫して採用する。STBのlow→highで未ラッチcommandを適用し、SHIFT中のCLK low→highで40bitを右へ1bit動かす。DINはbit39へ入り、更新後のbit0をDOUTへ公開する。SHIFTコマンド適用時にも、その時点のbit0を直ちに公開する。同じhighの再書込、立下り、SHIFT以外でのCLKはshiftしない。従ってTIME_READ→SHIFTの後、最初のCLKを上げる前に秒のLSBを読み、その後pulseごとに次のbitを読む。

| command | 今回の処理 |
| --- | --- |
| 0 REGISTER_HOLD | TIME_SETのholdを解除、TEST解除。通常はTP設定保持、未設定またはTESTからの復帰は公称64Hz |
| 1 SHIFT | hold解除、shift LSBを公開。TESTは保持（公称TP32Hz） |
| 2 TIME_SET | shift→counterをrawコピー、counter hold、LSB公開。TESTは保持し、その場合のTP設定は0 |
| 3 TIME_READ | hold解除、counter→shift。TESTは保持（公称TP32Hz） |
| 4 / 5 / 6 | 公称TP64 / 256 / 2048Hzを選択、TEST解除。TIME_SETのholdは維持 |
| 7 TEST | TEST状態を設定。4096Hz選択として扱わない |

REGISTER_HOLDは時計を停止するコマンドではない。DOUTの1Hz/0.5Hz pulse、TP生成、TESTの1024Hz進行は今回実装していないため、TIME_READ/HOLD/TP/TESTだけではDOUT波形を更新しない。DOUTをシリアルデータとして読むにはSHIFTへ移る。実時計のdivider位相、時刻の繰上げ、不正BCDでの進行は今回の保証に含めない。

[固定QUASI88のpc88main.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/pc88main.c#L2956)はfalling edge、旧LSBの出力、7byteのずらしたworkと補償shiftを使用するため、MAMEの方式と混ぜない。どちらが実機に忠実かを今回の試験で確認したとはしない。

## 人工試験

```text
<Sigma実行ファイル> tests/rtc/serial.fs
```

固定5byte時刻からの40bit読出しと再構成、40bit入力、raw不正BCDの無補正SET、year非転送、edgeの同値・立下り、command状態、2contextの独立、中断後READ、再seedと不正seed時の状態保持を検証する。port40でSTB/CLKを同時更新する順序は接続層の後続試験で扱う。
