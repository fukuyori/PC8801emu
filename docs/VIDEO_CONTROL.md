# CRTC clock再設定の基盤

`src/video-clock.fs`の`VC-SHADOW!`と`VC-REBASE`は、時刻付きCRTC設定を受けるための基盤API。独自Forth実装（MIT）であり、MAMEのC++を転載・逐語翻訳していない。今回2595はclock stateまでを扱う。pending snapshot pool、MAIN OUT observer、future MAIN IN40のpending設定選択は2596/2597で接続する。現在はOUTだけではclockは変わらない。

## 点滅counterの採用根拠

固定[MAME upd3301.cpp::reset_fifo_vrtc](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L214)はcursor/attributeを別々にincrementし、B/2Bとの等号一致時だけ0へ戻してphaseを反転する。[RESET parameter1](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L319)はBを更新するが、両counterを初期化しない。geometry再計算・device clock変更もcounterを初期化しない。この挙動を採用する。実機の測定結果ではない。

`CURSOR-COUNT`と`ATTR-COUNT`はVE有効の配送frame末尾ごとに独立して進む。保存Bを変更してもcounter/phaseを保持し、合計frame数からphaseを計算し直さない。VE無効中は両方凍結する。`BLINK-FRAMES`は診断用合計であり、独立counterの代用品ではない。

Bを短縮し、既存counterが新しい一致値を超えた場合も、moduloや強制resetを加えない。例としてB=64で20 frame進めてB=16へ変えるとcursor count=20は以後16と一致せず、cursor phaseを保持する。一方attr countは32で一致し、独立して反転する。これは参照ソースの等号条件に従う互換方針。C++の整数overflowを再現せず、signed64上限でTIME-RANGE-ERRORによりsourceを停止する。

比較対象のQUASI88（ローカル参照Git `19898729564def241def40c663c4d78759dad203`、`src/crtcdmac.c`）はRESET parameter処理から`frameskip_blink_reset()`を呼ぶ。この初期化方針は今回採用していない。

## APIと適用時刻

| API | 契約 |
|---|---|
| `VC-SHADOW! ( ve mask B clock -- )` | VEを真偽へ正規化、mask=0..3、B=16/32/48/64を検査して保存。走査snapshot、event、phase/counterは保持 |
| `VC-REBASE ( timing ve mask B clock -- )` | active source専用。VT snapshotをコピーし、新原点のframe0 Vblankから予約。index/edge/配送levelを0へ戻し、保存設定を更新 |

両APIはCPU-RUNNING中と対象clock自身のcallback中を拒否する。準備済みschedulerの別event callbackからは使用できる。`VC-START`は引き続きscheduler実行外で初期開始するAPIであり、REBASEはinactive clockを暗黙に開始しない。

REBASEはframe/Vblank合計、点滅counter/phase、frame sink、発生/適用診断、世代を保持する。TEXTの現在phaseも変更しない。RESET/START等のVE/mask更新にはSHADOWを使い、geometry/monitor rate更新の時だけREBASEする接続を後続で行う。

実行外は新origin >= SCHED-NOWを要求する。scheduler callback内はorigin >= SCHED-LAST-AT（現在配送中eventの発生時刻）を要求する。命令粒度で適用が遅れた通知は、originが適用NOWより前でも受理し、登録期限を通常のqueue順でcatch-upする。通知より過去のoriginは拒否する。SCHED-EVENTの最終配送key検査も維持し、過去や同時刻の逆順登録を許可しない。

同じ時刻の旧class0 Vblankとclass1再設定は旧edgeが先に配送される。REBASEで既存IRQ pendingを消さない。MAIN OUT markerより前の旧edgeを消さないため、後続poolは適用eventまで直接REBASEせず保留する必要がある。既に完了したstatus readを遡って修正できない[命令単位の制約](NOTIFICATIONS.md)も維持する。

## 原子性・世代・失敗

REBASEは引数・関連context・次期限を検査し、新eventの登録成功後に旧eventを取消して新snapshotを公開する。queue満杯、serial枯渇、期限overflow、順序違反等で登録に失敗すれば、旧clock、TEXT、旧eventをそのまま保持する。満杯時は旧slotを先に空けて処理を続けない。登録後のclock更新にはcallback実行や追加event登録はない。

GENERATIONは初回INITで0、認識済みclockの再INITとSTART成功ごとに1増える。REBASE/SHADOW/STOPは世代を変えない。後続pending通知は世代とSTOP-REQUESTを使って失効を判断する予定であり、今回pool処理は未実装。世代上限ではINIT/STARTを変更前に拒否するが、STOPによる予約取消しは引き続き可能。

この原子性は設定APIの失敗に対するもの。配送callbackでcounter overflowやsink例外が発生した場合は、既存[clock失敗契約](VIDEO_CLOCK.md)に従いinactive/event0/BUSY解除で元エラーを伝え、完了済み副作用は巻き戻さない。

## 検証

固定Sigma 0.15.3（`.work/sigma-fixed/bin/sigma.exe`）で次を実行する。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/clock.fs
```

control 90 checks、既存clock 4209 checks成功。B変更前後の独立counter/phase、短縮時の等号条件、VE凍結、15→24 rate再原点化、frame/sink/世代保持、遅配と同時刻class順、満杯/serial枯渇/次期限overflowでclock/TEXT/queue全体保持、無効引数、CPU/自己callback拒否、世代/独立counter上限停止を確認した。長期counter試験は人工CPU時刻のcatch-upであり、全frameを実CPUで実行した測定ではない。実ROM・実機波形・自動I/O再設定は未検証。
