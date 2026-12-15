# 不変キー通知とbackend行列

`src/keyboard-control.fs`の`PC88-KEYBOARD-CONTROL`は、論理KB-ID通知をschedulerで独立backend KBへ適用する独自Forth実装（MIT）。2669は低水準ADD、KH observer、明示marker、取消し/resetまで。native/HOST-INPUT pumpとMAIN IN00..0Fは2670。[時刻設計](KEYBOARD_TIMING.md)のnative受信marker式も、ここでは計算しない。

## メモリとAPI

callerは初期化済みfront/backend `/KEYBOARD`と、相互に重ならない`/KEYBOARD-CONTROL`を保持する。新controlはERASEして渡す。controlは146cells（64bit Sigmaで1168byte）、16件×8cellsのslotを含む。INITでpointerを持たないKBだけをcloneし、運転中のfront→backend copyは行わない。

| word | 契約 |
|---|---|
| `KI-INIT ( front backend input -- )` | SCHED-IDLE必須。全領域検査後baseline clone。再INITはpending0/busy0/未attach。世代更新、FAILED解除、marker=-1、新時刻epoch |
| `KI-ADD ( time id pressed input -- event-id )` | 非負time、supported KB-ID、pressedはboolean化。class1/device0。front非変更 |
| `KI-MARK! ( time input -- )` | KH sink用の非負markerを明示。時刻計算・イベント消費はしない |
| `KI-ATTACH ( host input -- )` | 実行外。KH frontとcontrol frontが同じpointer、front/backend同状態を要求。旧sinkを保存し単一binding |
| `KI-DETACH ( input -- )` | 実行外。まだ自分のsinkなら旧sinkを復元。他owner置換は保持。FAILED KHでもbusyでなければ解除可能 |
| `KI-CANCEL ( event-id input -- flag )` | 実行外。自分のused slotだけ取消し、成功時はedge欠落としてFAILED/STOP。未知・古いIDはFALSE |
| `KI-RESET ( input -- )` | 実行外。detach、自分の全event取消し、世代更新、READY=false。front/backendの再cloneとKH FAILED解除はしない。次にINIT必須 |
| `KI-FAILED? / KI-PENDING / KI-LAST-ERROR` | 各`( input -- value )`。busy/FAILED中も診断可能 |
| `KI-BACKEND@ ( input -- keyboard )` | 有効backendを返す。CPU port接続は2670 |

公開ADDのpreflight失敗はcontrol全体・front/backend・queue・event serialを保持する。SCHED-EVENT成功までslotをusedにしない。local16件/global128件の満杯は別々のerror。時刻を黙って補正せずSCHED-ORDER-CHECKを通す。

一般schedulerと異なり、このadapterは**同contextの登録timeを単調非減少**とするroot決定を採用した。equalは可、未来eventの逆順登録もclean reject。issued sequenceと配送順が一致するため、callbackではlast processed sequenceの次であることも確認する。2contextは別stream。

## 世代・配送・取消し

slotはowner/used/generation/sequence/event ID/time/KB-ID/pressedを持ち、登録後は配送・取消しまで不変。初回INITはgeneration1/sequence0。再INITとRESETは世代を進め、sequenceを巻き戻さない。INITはlast processed sequenceを現在issuedへ揃え、issued time=-1として新epochを作る。RESETはREADY=falseにするだけで新epochを使用可能にしない。generation/sequenceはTIME-MAXで加算前に拒否。event IDはE-ADDのserialでありsequenceとは別。

内部callback KI-FIREはused、SCHED-LAST-ID、owner、世代、連番、time、backend magicを検査する。再利用slotへの古いIDは適用しない。現在IDに対する世代・連番不整合はerror。backendのKB-KEY!だけを呼び、ID/time/SCHED-LAST-APPLIED/sequenceを診断へ保存してslot解放。同時刻両edgeも別recordで、CPUがその間を観測する保証はない。

callerはslot/contextを直接変更せず、backendを通常配送以外で更新しない。試験のmagic/generation変更は人工故障注入である。借用host/control/backendはdetachとpending取消しまで維持する。

## observerと失敗

KH observerはfrontcommit後である。ATTACH中は保存した旧observerを二重に呼ばず、KIへ置き換える。最初のKH event前にKI-MARK!が必要。marker未設定もpostcommit errorになる。

sinkのfull/order等は元errorをKIへ保存しFAILED/SCHED-STOP→再THROWする。KHもFAILEDを保持する。frontは更新済みで、欠けたedgeをbackendへ推測適用しない。snapshot差分の途中失敗も同じ。SCHED-CONTINUEだけで入力chainを復旧しない。

callback失敗はpop済み。失敗slotを一度だけ解放してID/time/sequence/元errorを保存しFAILED/STOP。後続eventは保留し、自動retryや二重適用はしない。一般schedulerの例外仕様は変更しない。

復旧は実行外でKI-RESET→callerによるKH/native/front/backend再初期化→KI-INIT→profile/marker/observer再設定。SCHED-RESET initializerはRUNNING=trueなので、SCHED-IDLEを要求するKI-RESETを内側から呼ばない。global reset前に入力detach/cancel、global reset完了後にKI-INIT/再attachする。

エラー：−9310 state/busy/binding/配送不整合、−9311 引数・領域・KB-ID、−9312 local full、−9313 generation/sequence overflow、−9314 stream登録時刻逆行。TIME/SCHED/E/KBのエラーは元値を伝播。取消しで意図的にedgeを欠落させた場合は−9310を診断へ保存する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/control.fs
```

固定Sigma0.15.3で165 checks、0 failures。clone/2context、未来backend非変更、異時刻・同時刻両edge、class/device/ID、stream逆順拒否、public不正・局所/全体満杯の全state保持、KH postcommit full/order失敗、owner復元/他置換保持、cancel/reset/stale slot ID、故障generation/sequence/backend、再入とoverflowを人工試験した。native実操作、HOST-INPUT/CPU port統合の試験ではない。
