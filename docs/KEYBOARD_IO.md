# MAINのキーボード入力ポート

`src/keyboard-io.fs`の`PC88-KEYBOARD-IO`は、MAIN IN00..0Fを[KI backend行列](KEYBOARD_CONTROL.md)へ接続する独自Forth実装（MIT）。2677の範囲はport接続と所有権まで。native/HOST-INPUT pump、HOST-CLOCKの変更、Shift/CTRL対応は含まない。

## APIと借用

callerは`/KEYBOARD-IO`（19cells、64bit Sigmaで152byte）を、KI context・front・backendと重ならない領域へ確保する。借用KI/backendはdetachまで有効に保つ。

| API | 契約 |
|---|---|
| `KIO-INIT ( input binding -- )` | SCHED-IDLE必須。KI READY/backendと全領域を検査してbindingを初期化。接続中bindingの消去は拒否 |
| `KIO-ATTACH ( binding -- )` | SCHED-IDLE必須。新bindingを全検査後、旧bindingを解除し、MAIN IN00..0Fの旧handlerを保存して接続。単一binding |
| `KIO-DETACH ( binding -- )` | SCHED-IDLE必須。現在のbindingの場合だけ、自分のwrapperが残る各portを旧handlerへ復元。別ownerのreplacementは保持 |
| `KIO-MAIN-IN ( port -- byte )` | 内部wrapper。低8bitの00..0Fをrowとしてbackendを読む。frontは参照しない。範囲外の直接呼出しは拒否 |

KI世代はATTACH時に保存する。KI-RESET中はREADY=falseで読出し拒否し、再INITで世代が変わった後も明示ATTACHまで読出しを拒否する。借用先を自動で新世代へ追従しない。

同じbindingへのATTACHは接続を再設定するが、最初に保存した旧handlersは保持する。IO-RESETはMAIN tableを消去するため、**IO-RESET後は明示的にKIO-ATTACH**する。再ATTACH後のDETACHは元の保存先へ戻す。別ownerが置換したportも明示再ATTACHでは再取得するため、その所有者との調整はcallerが行う。

別bindingへの交換は新bindingが無効なら旧table/ownerを変更しない。成功時は旧bindingを条件付きで解除してから、実際のtableを新bindingの保存先へ取り込む。古いbindingに対する遅れたDETACHは現在のbindingを解除しない。

## 読出しとCPU状態

MAIN CPUの上位port byteは無視し、たとえばAB02もrow2を読む。初期値と未使用rowはFF、押下bitはactive-low。行列を読む操作でKI slot/sequence/pendingやKBを更新しない。MAIN OUT、MAIN IN10..FF、SUBの全IN/OUTは変更しない。HOSTのCLOCK/RTC-SEED/INPUT/FRAME/PCMも置換しない。

接続・解除・初期化はCPU/scheduler実行中には行わない。内部wrapperは通常のMAIN CPU callbackとして使う。CPU実行中にSUBからMAIN wrapperを直接呼ぶ誤接続も拒否する。read handlerからCPUを選択・再帰実行したり、イベントを先行配送したりしない。

future frontが押下済みでも、イベント未配送ならCPUは古いbackendを読む。[命令粒度の制約](NOTIFICATIONS.md)は残る。人工試験ではMAINのIN marker7T=1752nsと同時刻のpressを登録し、先に完了したINはFFを返す。後から1752ns eventを配送しても過去のR.Aは修正せず、次のINがFDを返す。同時刻通知の保存は全bus同時順序保証ではない。

エラーは−9315 `KIO-STATE-ERROR`（null/magic、接続中消去、世代不一致、SUB誤接続）、−9316 `KIO-ARGUMENT-ERROR`（領域重複、wrapperへの範囲外port）。実行中mutationはSCHED-STATE-ERROR、KIのFAILED/READY不正等は元エラーを伝える。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/io.fs
```

固定Sigma0.15.3で90 checks、0 failures。16row/上位port alias/active-low/未使用FF、反復readの全KI/backend保持、MAIN他port/OUT・全SUB table・HOST全callback不変、owner復元と他replacement保持、IO-RESET再attach、別binding交換と無効交換の非破壊性、実MAIN/SUB INとcontext切替、future front非混入・既済IN遡及不可、active CPU/scheduler再入guard、KI reset世代を人工試験した。実ROM boot、実host入力pump、実機電気的タイミングの検証ではない。
