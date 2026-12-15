# OPN TimerA/B standalone core（2620、親2615）

`src/audio/opn-timer.fs` は入力chip clockを単位としてTimerA/Bの走行・期限・sticky status・IRQ状態とTimerAのCSM通知を実装する。外部IRQ observerは2621で接続した（[OPN_TIMER_IRQ.md](OPN_TIMER_IRQ.md)）。CPU/scheduler/bus接続は2607側の後続であり、今回のmoduleは単独coreである。

固定参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。ライフサイクル処理を整数Forthへ翻訳した部分はBSD-3-Clause派生で、原著作権・条件・免責全文をsource先頭に保持。caller-owned配置/APIはproject MIT。C++は検証専用でruntimeにリンクしない。

## APIと所有

`PC88-OPN-TIMER` vocabulary。callerは別々の領域に `CREATE fm /FM ALLOT` と `CREATE timer /OPT ALLOT` を確保し `fm timer OPT-INIT` を呼ぶ。contextはCELL整列、借用FMを含めcallerが生存期間を管理する。`/OPT`=11CELL（固定Sigmaの8byte CELLで88byte）、選択中機器のglobalは持たない。

| API | 契約 |
| --- | --- |
| `OPT-INIT ( fm timer -- )` | cold初期化。now=0、scale6、status/IRQ/last ticks=0、両期限=-1。借用FMへFM-RESETを実行 |
| `OPT-ADVANCE ( now timer -- )` | <=nowの全期限を古い順に処理。同時ならA→B。最後にtimer.now=now |
| `OPT-WRITE ( value reg now total-fm-ticks timer -- )` | reg=0x24..0x27（十進36..39）。入力検証後advanceし、FM-WRITEとtimer-mode更新を所有 |
| `OPT-SCALE! ( scale now timer -- )` | scale2/3/6。advanceを旧scaleで終えた後にscaleを更新。既存期限を動かさない |
| `OPT-WARM-RESET ( now timer -- )` | advance後にFM-WARM-RESET、status/IRQ=0、両期限を取消。scale/外部FM ticksとFMのEG/prepare countは保持 |
| `OPT-IRQ-OBSERVER! ( xt timer -- )` | observer登録/差替え、0で解除。quiet attachとcallback契約は [OPN_TIMER_IRQ.md](OPN_TIMER_IRQ.md) |
| `OPT-NOW@ / OPT-SCALE@ / OPT-STATUS@ / OPT-IRQ@ / OPT-LAST-FM-TICKS@` | `( timer -- value )`。副作用のない診断getter。IRQは0/1、statusは0..3 |
| `OPT-DEADLINE@ ( timer-number timer -- due )` | number0=A、1=B。-1は停止、それ以外は絶対chip clock期限 |
| `OPT-NEXT-DUE ( timer -- due )` | 両期限のうち早い方、両停止なら-1 |

**OPT-WRITEがtimerレジスタ書込み全体を所有する。bus側は0x24..0x27を先にFM-WRITEしてはいけない。** 期限==書込み時刻では旧mode/旧valueで満了・reloadを終えてから新しいレジスタを反映する必要がある。既存OPN-DATA!のFM分岐との二重書込みを避け、2607でこの経路を接続する。warm resetもOPT-WARM-RESETのadvanceが旧mode/旧valueを必要とするため、bus側でFMを先にresetしない。

getter自身は時刻を進めない。外部driverはstatus読出し前にも必要なOPT-ADVANCEを行う。内部helper（OPT-FIRE、OPT-ADVANCE-INNER等）は検証済み引数・有効contextを前提とする実装用wordで、外部APIとして直接呼ばない。

配置cell0..10はself mark、FM pointer、now、scale、status、IRQ、IRQ-XT、guard（2620で予約し2621で使用）、期限A、期限B、last successful WRITEの外部total FM ticks。IRQ-XT/guardはcoldで0にする。2620時点ではobserver入口/呼出しはなかったが、2621で追加した。guardが非ゼロなら変更APIは-9102で拒否する。手動guardによる全変更入口の拒否/pure getter許可は単体で確認し、実callback再入/例外試験は2621の [OPN_TIMER_IRQ.md](OPN_TIMER_IRQ.md) で確認した。

## 原本に合わせたライフサイクル

- [update_timer](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1476-L1499)：停止中のloadでだけ初期期限を予約。load=0で停止し、load=1のままでは既存期限を再予約しない。B初回だけtotal FM clocks低4bitを周期から引く。
- [engine_timer_expired](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1507-L1535)：満了時にenable bitが立っていれば対応statusをORし、TimerAならIRQ enableとは独立してCSM通知する。満了したtimerはその期限時刻から再予約し、B reloadには初回位相補正を付けない。
- [engine_mode_write](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1567-L1605)：raw27反映、bits4/5のstatus解除、B→Aのload/stop。無効なタイマーIRQ enableへの変更だけでは既存sticky statusを消さない。
- [engine_check_interrupts](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1544-L1557) と [OPN constants](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h#L125-L132)：OPNのSTATUS_IRQは0で、statusに専用IRQ bitを追加しない。IRQ線はstatus(A|B)!=0。27 enable bitsは満了時のflag設定を制御し、既存flagをmaskする用途ではない。

周期・overflow算術は既存 [TIMER_TIME.md](TIMER_TIME.md) のOT-A-VALUE/OT-A-CLOCKS/OT-B-CLOCKS/OT-DEADLINEを再利用する。値やscaleを変えてもrunning期限は変更せず、次reloadで新しい値を採用する。期限と同時刻のscale変更では期限処理を先に終えるため、そのreloadは旧scale、さらに次のreloadで新scaleとなる。

外部total FM ticksはWRITEごとに明示する非負の累積回数で、前の成功WRITEより小さい値は拒否する。elapsed clock/dividerから推定しない。raw engineの8bitカウンタと同じ低4bitだけをB初回周期に使うが、driverが渡すfull counterはwarmで保持する。FMの位相/EG clockをこのcoreが自動で進めることはない。FM driverと満了通知/CSM prepareの時系列接続は2607側で扱う。

原本 [reset](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1218-L1239) はconstructorのcold初期化とは異なり、prescale/total clocks/env counter/prepare countを代入しない。OPT-WARM-RESETはこの保持を守り、FM-WARM-RESETへdelegationする。cold OPT-INITは新しい時間原点とscale6へ戻す。

## エラーとcommit範囲

- byte/register/timer番号/scaleの不正は-9100、有効なself mark/FM pointerを持たないcontextは-9101。ポインタが実際に割当て済みの領域を指すこと・領域間の非重複はcallerの責任。
- 負time/負FM ticks・期限overflowは共通TIME-RANGE-ERROR (-8840)。timeまたは明示FM ticksの逆行は-9103。
- 基本引数はadvanceより先に検証し、不正なら状態を変更しない。
- 各expiryは次reloadの期限をpreflightしてからnow/status/CSM/期限をcommitする。overflowならそのexpiryは未消費、旧期限と既存状態を保つ。
- mode writeはadvance後、開始するB/A両期限をpreflightしてからraw FM/mode/status/期限をcommitする。片方のoverflowで他方だけ開始することはない。

公開呼出全体のrollbackではない。先に成功したexpiryやnowへのadvanceは、後段のmode preflightが失敗しても維持する。signed64の時刻上限で連続reloadを表現できなくなった場合は-8840となり、reload不能の期限自体は残る。上限前に停止するなどcallerが時間境界を扱う必要がある。

外部IRQ observerとguard/例外commitは2621で追加した。そこで既にcommitしたeventや外部副作用をrollbackできるとは扱わない。例外後に再実行すれば常に安全という契約や自動retryは設けず、callerが状態/外部作用を確認して修復・再同期する必要を明記した。

## 検証

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/opn-timer.fs
python scripts/check-opn-timer.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、Zig0.17.1/C++14 O2で実行。新単体249項目はcold/warm、A/B同時満了、sticky IRQ、IRQ-disabled CSM、値/scale変更、同時刻expire→mode/scale、B全初回位相、入力拒否、両開始preflight、expiry reload overflow前の全context不変を確認する。

固定原本を実行する検証専用 `tests/audio/reference/timer.cpp` で次を採取した。

| 対象 | 組合せ |
| --- | --- |
| 全A値×scale | 1024×3=3072 |
| 全B値×scale×初回FM phase | 256×3×16=12288 |
| raw mode27 | 0..255全byte。load/enable/reset/CSMの各bitを含む |
| 代表長期/境界 | running中の値・scale変更、期限一致のscale/mode reset、warm保持、1回のadvanceで多数reload |

**128016行×41=5248656整数exact**、独立した期限/flag/IRQ/CSM/保持条件124940件。Forth列を2回生成してexact再現、status/IRQ/scale/A期限/B期限/FM ticks/CSM liveの7変造を拒否した。canonical SHA256は `d95752eda8571c52de7636a8683294ff32c2bee05e1c55c0a3d6fdcc432dd4f0`。

41整数はnow、status、IRQ、scale、両期限、原本running2flag、外部FM ticks、raw36..39、FM modified、全12CSM live、全12normal KEY、EG counter、prepare count、原本total FM clocks低8bit。原本のm_timer_runningとhost期限を別々に採取し、Forthの期限=-1による走行表現を照合する。新coreはFM clockを進めないため、この列のCSMは未消費live状態までである。

原本のFM total clocksはprobeで外部指定値の低8bitを設定する。これは別FM driverが渡す累積回数を再現するための検証用注入で、timeからcounterを推定した試験でも、実YM2203.generateを回した音声波形比較でもない。周期/走行/status/CSMの計算自体は変更していない原本engineが実行する。overflowのproject範囲契約はForth単体で検査し、原本やhardwareのoverflow挙動としては主張しない。

生成物は `.work/opn-timer/` のinput、生成Forth、原本/Forth時刻列、result.jsonだけ。参照SHA、実compiler/command、Sigma版/hash、入力source/生成物のhashを保存する。CLI --helpと原本10ファイルsnapshot verifyを確認する。2620で未実施だったIRQ observerのedge通知・再入/例外は [OPN_TIMER_IRQ.md](OPN_TIMER_IRQ.md) で追試した。CPU/scheduler/bus、実機、Linux/macOSは未検証。
