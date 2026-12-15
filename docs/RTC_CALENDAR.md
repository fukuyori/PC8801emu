# RTCの正常カレンダー進行

仮想nsからの秒進行・時刻付きpin操作は [RTC時間コンテキスト](RTC_CLOCK.md) を参照。

`src/rtc-calendar.fs` はraw counterの5bytesと独立year metadataを使う、正常なGregorianカレンダーの互換モデルである。新規ForthコードはMIT。実ホスト時刻を読まず、明示seedと経過秒数だけで結果を決める。実チップが内部で同じyearを保持することや、不正BCDで同じ動作をすることを保証しない。

## APIと契約

`PC88-RTC-CALENDAR` vocabularyを使用する。contextは既存の `PC88-RTC` の `/RTC` 領域をそのまま使い、配置を変更しない。

| API | スタックと動作 |
| --- | --- |
| `RTC-CALENDAR@` | `( rtc -- second minute hour day month year weekday )` 正常raw fieldsを検証して数値で返す |
| `RTC-ADVANCE` | `( seconds rtc -- )` 非負の経過秒数だけ正常counterを進める |
| `RTC-UNIX-SEED` | `( seconds utc-offset rtc -- )` Unix epoch秒と明示UTC offset（秒）からwall dateを設定 |
| `RTC-LEAP?` | `( year -- flag )` Gregorianの閏年判定 |
| `RTC-MONTH-DAYS` | `( year month -- days )` 指定年月の日数 |
| `RTC-DATE>DAYS` | `( year month day -- days )` 0001-01-01を0とする日番号 |
| `RTC-DAYS>DATE` | `( days -- year month day )` 日番号から日付へ変換 |

正常範囲はyear 1〜9999、month 1〜12、その年月に存在するday、hour 0〜23、minute/second 0〜59、weekday 0〜6（日曜=0）。秒・分・時・日は正しいBCDを要求する。monthは最終byteの上位nibbleのbinary値、weekdayは下位nibble。日付とweekdayの一致は要求しない。TIME_SETが渡した独立weekdayを勝手に計算し直さず、ADVANCEで跨いだ日数だけmod 7で進める。

`RTC-ADVANCE` は全fieldと結果範囲を検証してから書く。不正BCD・不正日付・weekday・yearは `RTC-CALENDAR-INVALID`（-8932）、範囲外の進行は `RTC-CALENDAR-RANGE`（-8933）で、context全体を変更せず失敗する。負の経過秒は `RTC-CALENDAR-ARGUMENT`（-8931）。HELDまたはTESTなら非負のADVANCEを無操作とし、raw fieldsの検証もしない。TESTのraw counter進行は別機能である。

`RTC-SEED` のraw契約は変更しない。year 0や不正BCDを保持できるが、その状態で正常ADVANCEを行うとエラーになる。ゲストのTIME_SETから不正BCDが入った後、実チップのtickで何が起こるかは未確定であり、今回のエラー処理を実機仕様とみなさない。

正常進行はcounter5bytesとyearだけを変える。shift中のsnapshot、command、edge履歴、DOUT、TP設定は保持する。読み出しへ反映するには既存のTIME_READを適用する。TIME_SETがyearをシリアル転送しない契約も維持し、year変更は診断seedまたは正常な年跨ぎによる。

## Unix seedと計算範囲

Unix epochは1970-01-01 00:00:00 UTC。offsetは-86400〜86400秒を明示し、例えばUTC+9なら32400を渡す。自動DST・ホスト地域設定は使わない。SEEDは与えられたwall dateからweekdayを計算し、counter/yearへ書く。既存のhold/test/serial状態は変更しない。

year1先頭に対応するepoch秒は-62135596800、year9999末尾は253402300799。offset検査後、入力secondsを `[min-offset,max-offset]` と比較してから加算し、64bit cellの端でも加算overflowを起こさない。ADVANCEも追加できる残り秒数を先に比較する。Gregorian日番号の計算は年の365日と4/100/400年補正を用い、逆変換はyearの二分探索と最大12ヶ月の走査を使う。指定秒数に比例するループは回さない。

```forth
0 32400 RTC-A RTC-UNIX-SEED \ 1970-01-01 09:00:00 / 木曜
86400 RTC-A RTC-ADVANCE    \ 1日進める
```

RTC-Aはcallerが `/RTC` を確保して初期化したcontext。保存イメージへ実行中pointerやホスト時刻を暗黙に取り込まない。

## 検証

```text
<Sigma実行ファイル> tests/rtc/calendar.fs
<Sigma実行ファイル> tests/rtc/serial.fs
```

表示版0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` の固定Sigmaで、calendar 60327件と既存serial 93件が成功した。今回使用した実行体は `.work/sigma-fixed/bin/sigma.exe`。旧ビルドの表示0.15.2と区別して再実行した結果である。

全year 1〜9999の年初・年末変換、1900/2000/2100/2400年、通常年/閏年の全月末、秒分時と年跨ぎ、multi-day、独立weekday、負offsetで1969年、最小/最大wall date、cell両端と膨大秒数、範囲超過、不正BCD/日付/weekday、HELD/TEST無操作、shift snapshot保持、2contextと失敗時の全context不変を確認した。実ホスト時計・scheduler・TEST波形の検証は含めない。
