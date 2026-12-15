# RTCの仮想時間コンテキスト

`src/rtc-clock.fs` はcallerのRTCを借用し、仮想nsから正常な秒進行、TIME_SETのhold再開、DOUT/TP波形、TESTのraw counter進行とREAD pulseとの合成を処理する。ホスト時計は読まない。固定MAMEを基準にした互換モデルであり、実チップのTEST動作を測定したものではない。

タイミング方針は[固定MAME upd1990a.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd1990a.cpp#L136)に基づくBSD-3-Clause派生物。copyright-holders: Curt Coder, hap。条件全文は `LICENSES/BSD-3-Clause-RTC.txt`。caller-ownedな時刻context、独立normalカレンダー、整数ns/tick変換、事前検証と診断APIを追加した。

## APIと所有権

`PC88-RTC-CLOCK` vocabularyを使用する。callerは既存 `/RTC` と別の `/RTC-CLOCK` bytesを確保する。現段階の `/RTC-CLOCK` は216bytes。先にRTCを初期化して正常時刻をseedし、その後clockを初期化する。

| API | スタックと動作 |
| --- | --- |
| `RTC-CLOCK-INIT` | `( now-ns rtc clock -- )` 正常なseedを検査して借用・初期化 |
| `RTC-CLOCK-ADVANCE` | `( now-ns clock -- )` 非減少の仮想nsへ進める |
| `RTC-CLOCK-CONTROL!` | `( byte now-ns clock -- )` 時間を進めてからC0..2/DINを更新 |
| `RTC-CLOCK-STB!` | `( flag now-ns clock -- )` 時間を進めてからSTBを更新 |
| `RTC-CLOCK-CLK!` | `( flag now-ns clock -- )` 時間を進めてからCLKを更新 |
| `RTC-CLOCK-NOW@` | `( clock -- ns )` 最後に成功した仮想時刻 |
| `RTC-CLOCK-DATA@` / `RTC-CLOCK-TP@` | `( clock -- bit )` 最後に成功した時間進行後のDOUT/TP view。時間は進めない |
| `RTC-CLOCK-DATA-AT` / `RTC-CLOCK-TP-AT` | `( now-ns clock -- bit )` ADVANCEしてからDOUT/TPを読む |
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

## TEST raw counterと正常復帰

PC-88のOE=1/CS=1配線を前提に、TESTは1024Hzでraw5bytesを40bitのbinary整数として加算する。command7のzero-eventも1回数え、各tickのDOUTは加算前の最上位byteが0ならhigh。carryは下位byteから伝わり、40bit全体のoverflowはwrapしてyear metadataを変更しない。例えばrawの99Hは9AHへ進み、BCDへ補正しない。OE=0の並列counterは対象外。

イベント数はorigin nsから累積計算し、差分を40bit整数へ一括加算する。毎tickのループは回さない。TIME_SETのheld中はraw/DOUTを更新しないが、イベントcursorは進めるので、解除後にheld期間のTEST tickを遡って加算しない。TEST中のraw更新は独立normalカレンダーへ逆流しない。TIME_SETだけがrawからnormalへ同期する。

正常timerの復帰はfresh 1秒でも残時間のfreezeでもない。固定MAME [schedule.cppのenable](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/schedule.cpp#L112)はenable flagだけを変えてexpiryを保持し、[execute_timers](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/schedule.cpp#L933)は期限超過timerをperiod単位で処理する。そこでTEST中も元のnormal NEXTを保持し、離脱時に未期限なら元の時刻を待ち、期限ちょうどなら1秒、超過なら未処理秒を同command後にcatch-upする。rawはそのnormal callbackの時点でnormalカレンダーから上書きされる。例えば250msから3.25sまでTESTなら、離脱後normalは3秒へ追いつき、次の期限は4s。

TIME_SET heldから非TESTへ解除する場合は32Hz release式が元NEXTより優先する。TESTを保持したままSHIFT/READでheldだけ解除した時はMAME `release_counter` のTEST早期returnに合わせNEXTを変えず、後のTEST離脱で元NEXTへcatch-upする。TP commandでTESTを離脱してもheldが残る場合はnormalを動かさない。

同時刻の観測順は、wrapper開始時のold mode ADVANCE、command適用、zero-event、必要なnormal catch-up、その後のread。同じnowで再ADVANCEしても追加tickを生まない。TEST離脱時のcatch-upが不正normal calendarやmaxdateで失敗する場合は、old mode ADVANCEより前に検査する。従って呼出し時刻が未来で、その間にTEST raw tickが発生する場合も、失敗したSTBはnow/raw/pin/clock全体を変更しない。

schedule.cppはBSD-3-Clause、copyright-holder Aaron Giles。ここではtimer enable/expiryの意味を調査した参照先で、スケジューラ本体のコードは取り込まない。RTCのTEST raw処理自体は固定upd1990a.cppのBSD-3-Clause派生に含む。参照元もTESTを未実機検証としており、本実装の人工時間試験を実機動作保証とはしない。

## DOUT/TP波形とイベント順

各waveformはcommandのnsを正確なphase原点に持ち、half-periodを32768Hz source ticksで保持する。経過nsから累積toggle数を求めて現在bitを計算するため、例えば2048Hz TPの244140.625ns half-periodを整数nsへ丸めて何度も足すことはない。初回toggleはcommand時刻で1回、以後 `floor(elapsed_ns*32768/1e9/half_ticks)` 回。新しいcommandでphaseを設定すると、その時点のbitからtoggleを開始し、無条件に1へする処理ではない。

MAMEの `adjust(zero)` は本プロジェクトでは「command適用直後、最初のtoggleを処理して戻る」と定義した。同じnsへの再呼出しは再toggleしない。このイベント順がMAME CPUから見える同時刻の動作や実機の実測と完全一致することを保証しない。

| command | DOUT | TP |
| --- | --- | --- |
| HOLD | 1Hz pulseを新phaseで開始 | 既存phaseを保持。初回またはTEST離脱は64Hzを新phaseで開始 |
| SHIFT | pulseを停止しshift LSB | normal時は保持。TEST時は32Hzを新phaseで開始 |
| TIME_SET | pulseを停止しshift LSB | normal時は保持。TEST時は停止してlow |
| TIME_READ | normal時0.5Hz、TEST時512Hzを新phaseで開始 | normal時は保持。TEST時は32Hzを新phaseで開始 |
| TP4 / TP5 / TP6 | 既存pulseとphaseを保持 | 64 / 256 / 2048Hzを新phaseで開始 |
| TEST | pulseを停止。TEST tickがraw最上位byteから出力を設定 | 現在のtimer/phaseを保持 |

ADVANCEはnormal calendarの検査・成功後の更新、独立DOUT/TP、TEST raw、TEST DATA合成、nowの順。command wrapperはold modeでADVANCEした後にcore STBを適用し、波形phaseを更新してzero-eventを処理する。old waveformのedgeとcommandが同じnsならold edgeを先に処理する。TEST離脱の失敗予測だけはADVANCE前に検査する。

TEST raw tickはDOUTへ代入し、TEST READの512Hz pulseも同じbitをtoggleする。TEST tickとDOUT half-periodはいずれも1024Hzなので、最後の有効TEST代入値に、そのevent以後のpulse数parityをXORして最終値を求める。同時刻はTEST代入→DOUT toggleを採用する。これはcommand zero-eventを含む本プロジェクトの固定イベント順で、実機の同時刻動作保証ではない。

976562.5nsのevent時刻を整数nsとhalf-ns bitに分けて扱い、巨大な絶対nsを2倍したり32768倍したりしない。TEST eventがないtiny ADVANCEでも最後の有効代入を保持して後続pulseを反映する。READなど新commandで古い代入cacheを無効化し、新しいphase/baseを守る。TEST READからTP commandでTESTを離脱する場合はDOUT timer自体が継続するため、現在の合成bitにbaseを合わせ直し、元のorigin/周期を保持する。SHIFT/SETはtimerを止めてLSBへ移る。TPはraw DATAから独立する。

TPの電源投入時状態も参照元で未記載とされており、ソフト初期0を実機保証とはしない。OE=0、uPD4990A、実機の未確認TEST動作は対象外。

## 人工時間試験

```text
<Sigma実行ファイル> tests/rtc/clock.fs
<Sigma実行ファイル> tests/rtc/waveforms.fs
<Sigma実行ファイル> tests/rtc/test-mode.fs
<Sigma実行ファイル> tests/rtc/test-output.fs
```

固定Sigma 0.15.3、SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` を使用。clock76件、waveforms77件、TEST raw44件、TEST output21149件が成功した。出力試験は7 origin×1500sampleを、half-ns順でTEST代入とDATA toggleを逐次処理する独立oracleへ照合する。tiny interval、READ再設定、held/SET/SHIFT/TP exit、同時刻、carry/wrap、24組の巨大時刻整数rational期待値、1e18〜signed cell最大ns、分割/一括の全coreと借用pointer以外の全clock状態一致を含む。最大nsからの正常復帰は2262-04-11 23:47:16を確認した。未来exit失敗時の全state不変も再検証した。

既存calendar60327件、serial93件と合わせたRTC試験は81766件。ホスト時計、600Hz IRQ、物理port時刻との接続、実機TEST波形はこの試験に含まない。
