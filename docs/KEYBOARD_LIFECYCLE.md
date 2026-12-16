# キー入力の所有解除（2727、親2724の途中段階）

`src/keyboard-lifecycle.fs` は独自MITのForth helper。既存KI/KIP/KIO/KN/KH/HWを借用し、実行体や既存moduleを変更しない。

`KL-INIT ( pump io window lifecycle -- )` はcaller-owned全zero領域を使う。`/KL=104byte`。input/front/backend/host/native/pump/io/window、KI世代、stage/busy/errorを保持する。同じ借用先・世代、idle、全busy、各領域とlifecycleの非重複を変更前に検査する。検索順・CURRENT・BASEは正常ロード後に復元する。

`KL-DEARM ( lifecycle -- )` は以下の順で停止する。

1. KI/KIP/KIO/KN/KH/HWのリンク、世代、busy、idleを検査する。FAILEDのKI/KHも解除できるよう、通常のREADY検査を流用しない。
2. 全used KI slotについてowner/generationと、実queueのID/xt/payload/time/class/deviceを検査し、used数とKI COUNTの一致を確認する。lost ID・未登録callback・破損recordは変更前に拒否する。
3. SCHED-STOP、pump MODE0、各自pendingのE-CANCEL=TRUE確認とKI-FREE、自KIO/KIの解除、KI READY=falseを行う。成功時stage=2。世代は変更しない。

foreign eventは取り消さない。port/sinkのforeign hookとforeign global bindingを上書きしない。KI-BINDINGが自身を指さない場合は、hostのKI-SINKも自分のものと推測せず復元しない。自身のinput内の借用metadataだけを解除する。

DEARMはmatrix・host held/count・かな/Capsを変更しない。KI/KHの元FAILED・errorも残す。これは後続warm helperが別途snapshotを取得するための停止入口であり、warm仕様が既知held保持であるという意味ではない。window close後にnative queueをdrainする処理は行わない。

事前検査拒否は全state保持。実処理開始後に予期しない取消等の失敗があれば、成功済みprefixを巻き戻さず、元errorをlifecycleに保存して再throwする。stageは完了にしない。未知IDを取消成功と扱う既存KI-RESET/KI-CANCELはこのhelperで使用しない。

## 未実装

cold入力OFF、HW-CLOSE、close失敗時の明示retry、global E-RESET後のcold-abandonは2728。DEARMにlostID/世代破損がある場合、通常解除を成功扱いにせず、この専用cold-abandonへ引き継ぐ。現時点でcold終了全体の完成とはしない。

## 検証

固定Sigma0.15.3 SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`、Windows PowerShell。

```powershell
& .\.work\sigma-fixed\bin\sigma.exe tests/keyboard/lifecycle.fs
```

174 checks、0 failures。正常解除・再解除、FAILED/error保持、foreign event/hook/binding保持、全6queue identity破損、lostID保持、busy/CPU/SCHED実行中、世代不一致、constructor重複/aliasの変更前拒否、7種類のlive pointer破損をcached referenceで検出を検証した。人工状態とqueueを使う試験で、GUI実操作やnative queue入力・window終了の実測ではない。

メインで最終stack検査を追加した175 checksを両cwdから成功確認した。既存keyboard11本9622 checksも成功。cold終了・reset再構築はこの子の完了条件へ含めない。
