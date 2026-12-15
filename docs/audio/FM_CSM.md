# FM TimerAのCSM通知（2599）

`FM-CSM-TIMER-EXPIRED` は外部からのTimer満了通知をFMのCSMキーへ反映する。Timerの期限計算、status/IRQ更新、再設定は行わない。実TimerAの時刻生成との接続は2475側の後続。今回の参照比較も明示的な満了注入である。

## APIと配置

`PC88-FM` vocabulary:

| API/定数 | 契約 |
| --- | --- |
| `FM-CSM-TIMER-EXPIRED` | `( timer fm -- )` timer0=A、1=B。範囲外は変更前に-8900。Aかつreg27 bits7..6=10の場合だけCH3全4slotのCSM live=1、dirty maskへbit2をOR。他は全FM context不変 |
| `FM-CSM-LIVE@` | `( channel slot fm -- 0-or-1 )` 未消費CSM sourceの診断getter |
| `FM-OP-CSM-LIVE` | operator cell6。以前の予約1CELLを使用し、残予約9CELL。`/FM`=2024、全offsetは2598から不変 |

通常KEY sourceは既存cell0/raw28/channel maskに保持する。CSMはこれらを上書きしない。cold/warm resetはCSM liveを0へ戻す。TimerA通知自体はEG/phase/applied keyを進めず、IRQ enableの有無にも依存しない。TimerBはCSMを起動しない。SSG-EG有効でも通知を保存できるが、未対応のCLOCK/PREPAREは変更前に拒否し、通知を消費しない。

呼出順は前tickのCAPTURE完了→時刻に対応するregister write/満了通知→FM-CHANNEL-CLOCK→pure getter→CAPTURE-ALL。低level APIとして外部eventをCLOCKとCAPTUREの間へ挿入する自動検出は行わない。

## prepareと解除

固定ymfmの [engine_timer_expired](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1507-L1535) はTimerAかつCSM modeでCH3へKEYON_CSMを設定し、modifiedへCH3をORする。この条件はtimer IRQ enableから独立している。27上位が00/40/C0ならCSM通知を生成せず、80だけで有効。80もCH3特殊周波数を選ぶ。

[operator.prepare](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L427-L437) はnormalとCSMの論理和をapplied keyとしてedge処理し、**その後**CSM liveを消す。同じapplied keyでedgeがなくてもCSMは消す。normal sourceは保持する。CSM liveの消費そのものはmodifiedを立てない。

そのためengine経路では「次の1tickでCSM KEY OFF」という固定パルスにしない。次のdirty prepare、またはclean4097tick目のperiodic prepareでnormal sourceだけが再評価される。TimerAの再通知はdirtyを立てるので、そのprepareでも合成キーがONなら新しいedgeにはならない。normal KEYがONのslotはCSM消費後もONを保つ。

mode exitの書込みは新規CSM通知を無効にするが、既に保存したCSM liveを消さない。mode80で通知→mode0 write→clockの場合、そのprepareは未消費CSMを適用してから消費する。次のprepareでnormalキーだけになる。mode変更だけで位相や通常KEY源をresetしない。

低level `FM-EG-PREPARE` / `FM-OPERATOR-CLOCK` は呼出しごとにprepareする契約なので、2回連続で呼べば1回目でCSMを適用・消費し2回目でnormal sourceだけを評価する。engineのdirty/cadenceと同じ時系列を得る入口は `FM-CHANNEL-CLOCK`。内部 `FM-EG-KEY-EDGE` は検証済み引数でのedge適用helperである。

CSM処理の翻訳はymfm BSD-3-Clause派生。対象Forthファイルの著作権・条件・免責全文を保持する。独自配置/APIはMIT、C++は検証専用でruntimeにリンクしない。

## 実行結果

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`、Zig0.17.1/C++14 O2で検証した。

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-csm.fs
python scripts/check-fm-csm.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

新単体 **112 checks, 0 failures**。dirty bitのOR/他channel保持、TimerB/不正引数の全context不変、全4slot liveと通常KEY分離、normal/CSM union、clean4097tick解除、同じキーの再通知、mode exit未消費保持、IRQ enable両値、SSG拒否時live保持、warm reset消去を確認した。旧CSM拒否を解除したため既存channel試験は82、CH3試験は42へ更新した。

原本C++ probeはprotected prepare count/dirty、公開operator/channel saved state、engine.outputを直接読む。wrapperへCSM合成や周波数対応表を再実装しない。8profileはALG/FB各0〜7、normal mask0/2/15、IRQ enable有無を組み合わせ、各5000tick。最初の通知後は4097clean tickを通し、再通知、normal mask変更、TimerB、mode exit未消費、C0での通知無効、IRQ enable切替、ignored writeによるprepare、warm resetを含む。

各tick100整数は時刻、prepare前のcount/dirty/12CSM live、prepare後のEGcounter/count/dirty/raw出力、全12operatorのattenuation/stage/applied key/normal source/CSM live/raw32位相、全3channelのfeedback older/newer/in。**40000tick・4000000整数exact**。getter前後の全context不変も確認する。原本一致に加え、tick10での全CSM消費、tick4106までのON/tick4107でのnormal復帰、mode exit時のpending保持、C0非発火、TimerB非dirty、IRQ enable非依存を独立した境界条件として要求する。

別に実ym2203.generateを同じ明示event列で駆動し、72clock更新/4clock保持、time0のevent先、DAC後出力を比較した。**8profile×90000frame=720000frame exact**。SSG出力は原本側で全て0を要求し、Forthは全3FM channelのraw和へ整数DAC roundtripを適用する。遅延補正、位相探索、振幅正規化、許容差は使わない。normal mask0の初期未発音区間はゼロ、CSM区間は非ゼロ、warm reset後の末尾はゼロを要求する。

全state/native列をForthで2回生成しexact再現を確認した。state4変造とnativeの1整数変造/4clockずらしの計6負例を各profileで拒否し、総数48。出力は `.work/fm-csm/` のinput、生成Forth、oracle/forth時刻列、result.jsonのみ。result.jsonに固定参照SHA、実compiler/command、Sigma版/hash、全入力sourceと8profile別canonical/output hashを記録する。Python標準libのみ、`--help`と原本10ファイルsnapshot verifyも確認した。

通常回帰もstate2429/prepare297/attack73/decay45/release116/phase79/tables67343/operator24/channel82/CH3 42/OPN3726が成功。旧EG1610716行exactと8負例、旧prepare624000整数exactと3負例、旧channel2583549 scalar行・15固定wave・2synthetic native列もexactで旧canonical/PCM hashを維持した。数値条件は [FM_RUNTIME.md](FM_RUNTIME.md) と [FM_CHANNEL.md](FM_CHANNEL.md)。

この結果は明示満了通知からFM内部状態・波形までの比較である。TimerAの実期限/再設定/status/IRQをForth側で実行した試験、考えられるすべてのeventの網羅、SSG-EG、実機、host audio/resampling、Linux/macOS実行は未検証。


2590ではモード全16遷移を含む指定因子4096組とcadence/共有ラッチ代表列を追加し、4239600整数・763128 native frame exactを確認した。対象と網羅の限界は [FM_CH3_MODES.md](FM_CH3_MODES.md)。2599の8profileとcanonicalは保持している。
