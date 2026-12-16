# OPN driver予約基盤（2718、親2706の途中段階）

`src/audio/opn-driver.fs` は独自MITのForth glue。設計は [OPN_DRIVER_DESIGN.md](OPN_DRIVER_DESIGN.md)。固定Sigma・vendor原本を変更しない。

## 現在の範囲

2718ではcold constructor、初期native0の予約、取消と実event proofを実装した。header24CELL（末尾1CELLはregistry link）、OPH scratch48byte、12CELL payload4bankで `/OD=624`。後続2719でtimer/nativeの2bank計画・交換を実装する。現時点ではnative bank0だけを使用し、timer予約はなく、両bank交換の完成とは扱わない。

`OD-INIT ( control driver -- )` はidle、実OC-ATTACHED、pending0/sequence0、backendとphaseのcold状態、両CPUとSCHED-NOW0、初回driver全zeroを検査する。driverとOC・OB・front OTB/OPN/OPT/OPH/FMの重複を拒否する。sourceをresetしない。既存contextを再初期化するには予約なし・取消済みと新OC generationが必要。

moduleはロード前の検索順・CURRENT・BASEを保存し、正常ロード後に復元する。caller独自vocabularyとHEXのロード試験を行う。

live driverは内部連結registryへ登録する。driver同士の領域重複、同じOC/OBを二つのdriverへ貸すことと、登録中contextの再INITを拒否する。callerは登録中の領域を解放・上書きしてはいけない。pending generationは負値と上限の両方を変更前に拒否する。CANCEL成功時だけregistryから外し、失敗時は残す。callbackは入力payloadをdereferenceせず、registry内driverの固定4bankアドレスとの一致でownerを見つける。

`OD-START ( driver -- )` はnative CLK0/stamp0をclass2/device0に1件だけ予約する。容量・serial・scheduler順序・pending generation上限を変更前に検査する。payloadはowner、driver/OC/backend identity、kind、pending generation、元CLK、stamp、event ID、state、期待indexを保持する。E-ADD成功後にQUEUEDを公開する。

`OD-CANCEL ( driver -- )` は全予約のidentityとqueue内のID/xt/payload/stamp/class/deviceを確認して自身のeventだけ取り消す。失敗時はbankとqueueを保持してpoison/STOP、元errorとCLK/IDを残す。成功時もSCHED-STOPし、同epoch STARTを拒否する。通常pauseのSTOP/CONTINUEとは異なる。

`OD-DAC@`、`OD-POISONED?`、`OD-ERROR@`、`OD-ERROR-CLOCK@`、`OD-ERROR-ID@` はpure診断。`OD-NEXT-TIMER@` は現在−1、`OD-NEXT-NATIVE@` は予約proof付きの元CLKを返す。

## 未接続callback

2707までFM callbackは未接続。実POP proof成功後は **−9329 OD-NOT-CONNECTED-ERROR** でpoison/STOPし、POPPED bankを診断用に保持する。FM/OPT/OPHを進めず、後継eventを創作しない。direct callbackは全保持で拒否する。source identity故障を実POP後に検出した場合も予約を黙って失わず、元errorとIDを保持して停止する。known-POPPED bankは明示CANCELで解放できるが、source identity不整合の自動修復はしない。

この中間driverをOCの自動hookへbindしない。raw配送・timer/native clock・予約交換・host PCMの実装済みという意味ではない。

## 検証

固定Sigma0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、PowerShellで実行。

```powershell
& .\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-driver-reservations.fs
```

197 checks、0 failures。624byte、cold、初期native0、全6queue identity、取消、foreign event保持、capacity/serial/order事前失敗、再入、context/backend alias・dirty状態、実POPの未接続停止・source identity故障を確認した。旧実装の早期owner/activepointer検査では実POP後にSTOPも診断も残らないことを旧検査の再現fixtureで確認し、修正後はowner欄0・activepointer−1でも既知bankのIDと元errorを保持して停止することを確認した。activepointerが0へ壊れた場合も固定bankの残存stateから孤立予約を検出し、取消・registry解除を拒否する。範囲外の取消pointerはdereference前に拒否し、診断にも固定bank内の値だけを使う。foreign eventからの偽FIREは全保持で拒否する。実ROM・host音声・独立ymfm比較は未実施。

新規moduleをtest経由で一段深くincludeすると固定Sigmaのinclude深さ上限へ達するため、この試験では先に `opn-control.fs` をロードしてからdriverをロードする。通常buildや固定実行体の制限を変更していない。

上記197項目の担当報告後、メインで実POP serialによる元bankの特定を常に優先するよう補強した。既知の別FREE bankへqueued payloadが壊れた場合も誤ったbankを変更しない。**最終206 checks**をroot/tests両cwdで再実行し、既存OB5436、OC244・境界1010も0 failures、未知ワード・再定義警告なし、最終DEPTH0を確認した。

この中間段階ではsource identity変更後のCANCELは拒否されregistryを保持する。global queueを清掃しただけではregistry解放も完了しない。旧driverを生かしたまま停止し、内部OD-UNREGISTERを外部復旧APIとして呼ばない。global reset後の公開解放手順は後続のlifetime実装で追加する。未完了の復旧経路をcold再構築可能と扱わない。

実POPはE-POPPEDのxt/payload/serialとSCHED-LASTから認識する。payload IDが壊れた場合は既知bankアドレスを使い、event payload pointerが壊れた場合はregistryの固定bankを旧IDで逆引きする。未知payload pointerは読み取らない。診断IDは実POP serialを保存する。同bankの本物予約がqueue内に残る偽callbackは全保持で拒否する。payload ID−1、queue payload−1を実POPする試験と、OD-FIRE自身を使う偽eventの試験も成功した。
