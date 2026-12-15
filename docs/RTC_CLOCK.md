# RTCの仮想時間コンテキスト

`src/rtc-clock.fs` はcallerのRTCを借用し、仮想nsから正常な秒進行とTIME_SETのhold再開を処理する。ホスト時計は読まない。今回の実装範囲は正常counterと時刻付きpin操作であり、DOUT/TP波形、TESTのraw counter進行は後続タスク2563/2564で追加する。TEST中はraw/normalとも凍結しnowだけを更新する暫定状態で、TEST完了とはしない。

タイミング方針は[固定MAME upd1990a.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd1990a.cpp#L136)に基づくBSD-3-Clause派生物。copyright-holders: Curt Coder, hap。条件全文は `LICENSES/BSD-3-Clause-RTC.txt`。caller-ownedな時刻context、独立normalカレンダー、整数ns/tick変換、事前検証と診断APIを追加した。

## APIと所有権

`PC88-RTC-CLOCK` vocabularyを使用する。callerは既存 `/RTC` と別の `/RTC-CLOCK` bytesを確保する。現段階の `/RTC-CLOCK` は120bytes。先にRTCを初期化して正常時刻をseedし、その後clockを初期化する。

| API | スタックと動作 |
| --- | --- |
| `RTC-CLOCK-INIT` | `( now-ns rtc clock -- )` 正常なseedを検査して借用・初期化 |
| `RTC-CLOCK-ADVANCE` | `( now-ns clock -- )` 非減少の仮想nsへ進める |
| `RTC-CLOCK-CONTROL!` | `( byte now-ns clock -- )` 時間を進めてからC0..2/DINを更新 |
| `RTC-CLOCK-STB!` | `( flag now-ns clock -- )` 時間を進めてからSTBを更新 |
| `RTC-CLOCK-CLK!` | `( flag now-ns clock -- )` 時間を進めてからCLKを更新 |
| `RTC-CLOCK-NOW@` | `( clock -- ns )` 最後に成功した仮想時刻 |
| `RTC-CLOCK-CORE` | `( clock -- rtc )` 借用元context |
| `RTC-CLOCK-NORMAL` | `( clock -- rtc )` 独立normalカレンダーの診断用借用view |
| `RTC-NS>TICKS` | `( ns -- ticks )` 32768Hz source tickへ切り捨て変換 |

clockとRTCは別領域にし、借用RTCはclockより長く保持する。内部normal viewは外から変更しない。clockへ接続した後のCONTROL/STB/CLK操作は時刻付きwrapperを通す。coreやカレンダーを直接変更した場合は、正常seedからclockを再INITする。同じnowへのADVANCEは重複tickを発生させず、同じpin値の再書込みは新しいedgeを発生させない。物理port10/40や複数pinの同時更新順序は後続の接続層で扱う。

負または過去のnsは `RTC-CLOCK-TIME-ERROR`（-8934）、null借用元や未接続clockは `RTC-CLOCK-STATE-ERROR`（-8935）。初期化前のRTCはyear0・raw0で正常日付ではないため、明示seedが必要。初期検証に失敗しても既存clockを消さない。実行中の借用pointer/contextをSAVESYSへ保存せず、起動時に再構築する。

## 秒とdividerの位相

source tickは `floor(ns*32768/1000000000)`。実装ではnsを秒と余りへ先に分け、cell末尾のnsでも乗算overflowを避ける。仮想時刻0をsource dividerの原点とする。初期化時の最初のnormal tickは `floor(now*32768/1e9)+32768`、以後32768 source ticksごと。長い時間差は完了した秒数を一括計算し、秒ごとのループを回さない。

TIME_SETからREGISTER_HOLD/SHIFT/TIME_READでholdを解除した場合、再開tickを次で決める。

```text
t = floor(now_ns * 32768 / 1000000000)
next = (floor(t / 1024) + 1) * 1024 + 31744
```

これはMAMEの「次の32Hz divider stepの後31/32秒」であり、厳密な32Hz境界ちょうどでも次のstepを選ぶ。例えば100msで解除すると最初のtickは1.09375s、31.249999msなら1s、31.25msなら1.03125s。nsからsource tickへの切り捨ては明示した互換モデルで、実機位相の測定結果ではない。

## raw counterとnormalカレンダー

MAMEではTESTがraw time counterを変更する一方、[device_rtc_interfaceのカレンダー](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/dirtc.cpp#L59)は別に保持される。本実装もclock内の独立 `/RTC` にnormalカレンダーを持つ。TIME_SETが借用RTCのshiftをraw counterへコピーした時だけ、5bytes/yearをnormalへ同期する。通常秒はnormalを進めてからraw5bytes/yearへ書き戻し、serial snapshotやcommandを変更しない。

TIME_SETは不正BCDもそのまま受け付け、held中のnow更新や解除もできる。最初のnormal tickで不正calendarが検出された場合は、そのADVANCEの借用RTC・clock全体を変更せずcalendar errorを返す。既存 `RTC-ADVANCE` が全field/範囲を最初の書込み前に検証する性質を使う。正常時刻を明示seedしてclockを再INITすれば復旧できる。実チップの不正BCD進行を再現したとはしない。

正常日付は既採用のGregorian year1〜9999モデル。MAMEのRTC feature flagによる2桁年・4年閏年の扱いと完全一致するものではなく、実チップの内部year保持も保証しない。TIME_SETでyearがシリアル転送されない契約は維持する。

TESTはこの段階では時間処理を凍結する。TEST離脱後は暫定で新たな1秒後にnormalを再開するが、TEST raw進行・timer再開位相の実装タスク2564で見直す。DOUT/TPはcoreのmode状態のみで、周期波形を生成しない。この暫定処理を最終互換仕様として利用しない。

## 人工時間試験

```text
<Sigma実行ファイル> tests/rtc/clock.fs
```

固定Sigma 0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` を使用。通常1秒の前後・同時刻再呼出し、分割/一括進行、10億秒の一括進行、holdと32Hz再開境界、時刻付きserial、過去pin操作拒否、不正TIME_SETとmaxdateの失敗状態不変、明示再seedによる復旧、2context、暫定TEST凍結の75件が成功した。ホスト時計、600Hz IRQ、TP/DOUT波形の検証は含まない。
