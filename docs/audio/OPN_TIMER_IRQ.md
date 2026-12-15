# OPN Timer IRQ observerと例外境界（2621）

`src/audio/opn-timer.fs` にIRQ observerを接続した。固定原本とedgeの時刻/値/順序を照合し、callback中に見える状態と例外後のcommit範囲は本プロジェクトの契約として別に検査する。周期/期限/status coreは [OPN_TIMER.md](OPN_TIMER.md) の5248656整数の基準を保持する。

## 登録・cold・warm

`OPT-IRQ-OBSERVER! ( xt timer -- )` で登録/差替え、xt=0で解除する。callbackのstackは `( line chip-clock timer -- )`、返却値なし。xtはcallerが有効な実行tokenを渡す。

登録/差替え/解除自体はquietで、現在のIRQ状態を擬似edgeとして通知しない。attach時はcallerが `OPT-IRQ@` を読み、外部CPU/IRQ線の初期状態を明示的に同期する。IRQ線は0/1で、変更があったeventだけ通知する。

cold `OPT-INIT` は新規構築としてobserverを消去し、旧observerへのLOW通知を出さない。既存contextを再構築して外部線がHIGHのままなら、その線の解除/再同期もcallerの責任。warm `OPT-WARM-RESET` はobserverを保持し、旧IRQがHIGHならFM reset・両timer取消・status/IRQ=0をcommitした後でLOWを通知する。

## event単位のcommitとguard

IRQが変わる各expiry、mode write、warm resetをcommitしてからobserverを呼ぶ。expiry callbackは再予約済み期限・設定済みCSM live・sticky status/IRQ・event時刻を参照できる。mode callbackは新mode・両deadline・解除後のstatusを、warm callbackはFM reset後・両deadline取消後の状態を参照する。

固定ymfmの [engine_timer_expired](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1507-L1535) はstatus更新に伴う同期IRQ callbackをCSM設定/reloadより先に呼ぶ。その中間状態へcallbackを入れる原本順序と、**eventの全commit後にobserverへ公開する本プロジェクトの契約**を混同しない。nativeと一致させる対象はedgeの時刻/値/順序。callback内のsnapshotと例外後状態は人工試験で契約を確認する。

ADVANCE/WRITE/SCALE/WARMはguard=1で内部処理をCATCHし、成功/例外ともguard=0へ戻す。例外ではCATCHが復元した入口引数を個数に従って除去し、元のerrorをそのままTHROWする。内部helper OPT-PROTECTや*-BODYは外部から呼ばない。

callbackから同じtimerのADVANCE/WRITE/SCALE/WARM/INIT/observer登録解除を呼ぶと、状態変更前に-9102。pure getterは許可する。guardはcontextごとなので、別のtimer contextへの変更は許可する。これはpublic APIの契約で、timerのraw cellや内部helperを直接書き換えてguardを回避する呼び方は対象に含めない。

## 例外後に残る状態

- A/B同期限でAのHIGH observerがthrowした場合、Aのstatus・IRQ・CSM・reloadは全てcommit済み。NOWはその期限、Bの旧期限も同じNOWで未消費のまま残る。
- WRITE/SCALE/WARMの事前advance中にobserverがthrowした場合、完了expiryを保持し、後続write/scale/resetは未実行。NOWはcallback event時刻で止まり、要求された最終時刻まで進んだとは扱わない。
- mode writeのLOW callbackがthrowした場合、新mode・last ticks・取消期限・status/IRQはcommit済み。warm LOW callbackのthrowでもFM reset・取消・status/IRQはcommit済み。
- observerの登録自体は失敗後も保持し、自動で解除/置換しない。元のerrorを変更しない。

公開呼出全体や外部作用のrollbackは行わない。observerが外部へ行った作用は取り消せないため、無条件に同じ呼出しを再実行すれば安全という意味ではない。callerはIRQ getter・NOW・残期限・raw mode等を確認し、observerの解除/修復と外部線の再同期を行った上で、続行するかを判断する。実装は自動retryしない。

## 人工試験

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/opn-timer-irq.fs
```

固定Sigma0.15.3で **186 checks, 0 failures**。quiet attach/replace/detach/cold、warm observer保持、callback内のguard/pure getterと全commit snapshot、同じWRITE内の同時刻HIGH→LOW、A/B tieでのA throw後B未消費、事前advance throwとmode/warm commit後throw、SCALEの未実行、元error維持・guard復旧・stack平衡を確認した。全6種のpublic mutator再入を実callbackから試し、timer/FM全context不変を検査する。別contextへの変更と、別contextのobserverまで入ってthrowした際の両guard復旧・両完了event保持も確認する。

試験でのobserver errorは-9198という独自sentinelで、productionのerror割当ではない。observerのログ/回数という外部作用がthrow後も残り、callerによる明示解除後の続行が完了IRQを再通知しないことも確認する。これは試験用の復旧手順であり、自動retry契約ではない。

## 原本とのedge比較

```powershell
python scripts/check-opn-timer.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

既存128016行×41=**5248656整数exact**、独立条件124940件・再現2回・7状態変造拒否を保持。canonical `d95752eda8571c52de7636a8683294ff32c2bee05e1c55c0a3d6fdcc432dd4f0` の変化をcheckerが失敗にする。

同じ入力で原本 `ymfm_update_irq` とForth observerの **30947 edge** をexact比較し、Forthを2回生成して一致を確認した。全A/B値・scale・初回B phase・全mode byteのsticky statusから生じるHIGH/LOWの完全列である。値変造・1clockずらし・欠落・重複の4負例を拒否。edge canonical SHA256は `fdfb1d833b71b7a049bb962ce239a105e4309ba0534aaec65acda9d401be0920`。

追加のsingle-call境界列は **16状態行×41整数と6 edge** を原本へexact比較し、各2回のForth再現と計2変造拒否を確認する。期待edgeは `(72,HIGH),(72,LOW),(108,HIGH),(108,LOW),(132,HIGH),(204,LOW)`。期限一致のWRITE内でのHIGH→mode clear LOW、A/B同期限に重なるwarm reset内でのHIGH→LOW、複数満了後のscale変更と次reloadを含む。

出力は `.work/opn-timer/`。既存state/inputに加えirq.fs、irq-oracle/forth.txt、boundary-input/state/irq列とhashをresult.jsonへ記録する。固定参照SHA、Sigma版/hash、実compiler/command、原本/入力source/生成program hashを保持する。固定Sigma0.15.3のhashは [OPN_TIMER.md](OPN_TIMER.md) と同じで、Zig0.17.1/C++14 O2、標準Pythonのみ。原本10ファイルをsnapshot verifyした。

このnative比較でもFM total clocksは外部指定値を原本へ注入し、elapsed clockから推定しない。callbackのthrow/reentryはプロジェクト契約の人工試験であり、原本が同じ例外復旧を行うという主張ではない。CPU/scheduler/bus接続、実機、host audio、Linux/macOSは未検証。
