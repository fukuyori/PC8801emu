# キー入力の所有解除とcold終了（2727・2728）

`src/keyboard-lifecycle.fs` は独自MITのForth helper。既存KI/KIP/KIO/KN/KH/HWを借用し、実行体や既存moduleを変更しない。

`KL-INIT ( pump io window lifecycle -- )` はcaller-owned全zero領域を使う。`/KL=112byte`。input/front/backend/host/native/pump/io/window、KI世代、stage/busy/error、旧sinkを保持する。同じ借用先・世代、idle、全busy、各領域とlifecycleの非重複を変更前に検査する。検索順・CURRENT・BASEは正常ロード後に復元する。

`KL-DEARM ( lifecycle -- )` は以下の順で停止する。

1. KI/KIP/KIO/KN/KH/HWのリンク、世代、busy、idleを検査する。FAILEDのKI/KHも解除できるよう、通常のREADY検査を流用しない。
2. 全used KI slotについてowner/generationと、実queueのID/xt/payload/time/class/deviceを検査し、used数とKI COUNTの一致を確認する。lost ID・未登録callback・破損recordは変更前に拒否する。
3. SCHED-STOP、pump MODE0、各自pendingのE-CANCEL=TRUE確認とKI-FREE、自KIO/KIの解除、KI READY=falseを行う。成功時stage=2。世代は変更しない。

foreign eventは取り消さない。port/sinkのforeign hookとforeign global bindingを上書きしない。KI-BINDINGが自身を指さない場合は、hostのKI-SINKも自分のものと推測せず復元しない。自身のinput内の借用metadataだけを解除する。

DEARMはmatrix・host held/count・かな/Capsを変更しない。KI/KHの元FAILED・errorも残す。これは後続warm helperが別途snapshotを取得するための停止入口であり、warm仕様が既知held保持であるという意味ではない。window close後にnative queueをdrainする処理は行わない。

事前検査拒否は全state保持。実処理開始後に予期しない取消等の失敗があれば、成功済みprefixを巻き戻さず、元errorをlifecycleに保存して再throwする。stageは完了にしない。未知IDを取消成功と扱う既存KI-RESET/KI-CANCELはこのhelperで使用しない。

## cold終了と明示再試行（2728）

`KL-CLOSE ( lifecycle -- )` は必要ならDEARMを実行し、cold所有検査、SCHED-STOP、front/backend全キーOFF、host held/countとnative snapshot作業領域の清掃、HW-CLOSEの順に進む。stage=3はcold OFF済み・close未完了、stage=4はclose成功。close例外ではHW-OWNERを保持し、guardを解除して元errorを再throwする。同じKL-CLOSEを明示的に呼び直せる。再試行成功は正常returnし、過去の初発errorはKL-ERROR@で読める。新たなerrorで初発errorを上書きしない。

foreign sink、foreign KI/KIO binding、foreign HW ownerが残る場合は、cold clear前に所有エラーで拒否する。foreign所有のhost/frontは清掃せず、HW-CLOSEにも進まない。既に完了したDEARMのprefixは保持する。利用者が所有関係を解決してから明示再試行する。これは未完了のcold OFFを完了と扱う動作ではない。

## global queue清掃後のcold-abandon

`KL-ABANDON ( lifecycle -- )` は通常取消の代用ではない。SCHED idle・STOP済み・全queue空を必須とし、登録済みcallbackがもう配送されない状況で、cached借用先からinput/pump/ioを解除し、未使用になったslot metadataを破棄する。lostIDやlive pointer破損時に、E-CANCEL成功と創作せず明示cold再構築へ進む専用入口である。

input内のfront/backend/host pointer、pumpのinput pointer等を追わず、KLに保存した既知領域だけを操作する。借用領域自身のmagicとbusyは検査する。通常DEARMが拒否する破損sourceを無条件に信用する入口ではない。KIのFAILED/元errorを保持し、元errorがなければKL-ABANDONED（−9355）を診断へ残す。成功時stage=2となり、cold CLOSEまたは別途明示cold初期化へ進める。自動CONTINUEはしない。global E-RESET後の他controllerの保存ID/所有を整える責任はmachine側に残る。

自KI-BINDINGかつ現在のhost sinkがKI-SINKと一致するときだけ、KLに保存した旧sinkを復元する。KL-INIT時、nativeが自KIへ接続済みならKI>OLD-SINKを保存し、それ以外なら現在のKH>SINKを保存する。破損inputのOLD-SINK値をabandon時に利用しない。foreign sink/global bindingは保持する。

旧104byteの生contextはhot流用できない。sourceを再compileし、callerは新しい/KLで領域を再確保する。stage2以降のKL-INITは引き続き許可し、warm helperのKI-INIT→新世代のKI-ATTACH後に新旧sinkを再cacheできる。

window close後のnative queue drain、warm snapshot再取得と再接続は本moduleで行わない。GUI実操作・3OSのclose実測は別途残る。

## 検証

固定Sigma0.15.3 SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`、Windows PowerShell。

```powershell
& .\.work\sigma-fixed\bin\sigma.exe tests/keyboard/lifecycle.fs
```

174 checks、0 failures。正常解除・再解除、FAILED/error保持、foreign event/hook/binding保持、全6queue identity破損、lostID保持、busy/CPU/SCHED実行中、世代不一致、constructor重複/aliasの変更前拒否、7種類のlive pointer破損をcached referenceで検出を検証した。人工状態とqueueを使う試験で、GUI実操作やnative queue入力・window終了の実測ではない。

メインで最終stack検査を追加した175 checksを両cwdから成功確認した。既存keyboard11本9622 checksも成功。cold終了・reset再構築はこの子の完了条件へ含めない。

2728追加後は262 checks、0 failures。cold OFF全16row、FAILED診断保持、close例外2回→明示retry成功、owner/guard/初発error保持、foreign host/front/owner拒否、STOPとqueue空のabandon条件、7種類の破損live pointer・破損OLD-SINK値を使わないcold解除を人工fixtureで検証する。windowはHW-NATIVE-CLOSEをmockにしており実GUIは開かない。

2728の最終専用262 checksをrepo直下とtests cwdで成功確認。既存keyboard11本9622 checksも再実行し、全て終了コード0・0 failures、未知ワード/再定義警告なし。
