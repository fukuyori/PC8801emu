# キー通知時刻とCPU行列の接続契約

2668の設計文書。2669で[不変通知/backend](KEYBOARD_CONTROL.md)を実装した。実在APIと2669範囲は同文書を参照。本書のnative/HOST pump名は2670用API案で、まだ存在しない。採用方針と実装済み範囲を区別する。ROMや実入力内容をfixtureへ取り込まない。

## 既存APIから分かる範囲

- [keyboard-native.fs](../src/keyboard-native.fs)のKN-POLLはKEY-EVENT由来のscan/kindをKHへ渡す。resyncは32byte snapshotをKH-SNAPSHOT!へ渡す。**rawイベントの実発生timestampは公開されない**。[固定Sigma入力契約](KEYBOARD_HOST.md)もscan/kindだけである。
- [keyboard-host.fs](../src/keyboard-host.fs)のKH-SINK! observerは`( id pressed host -- )`。frontのheld/count/matrixを更新した後に呼ぶ。observerがTHROWするとfrontを巻き戻さずKHのFAILED/LAST-ERRORを保持する。snapshotは全frontを更新した後に差分edgeを通知するため、複数edgeの途中失敗も起こり得る。
- [host.fs](../src/host.fs)のHOST-INPUTは`( now-ns -- time code pressed present )`。空時も4結果。HEADLESS-ADD-INPUTは非負codeを保存し、同時刻登録順を保持するが、codeをKB-IDと定義・検査しているわけではない。この接続adapterでcodeを**supportedなPC88 KB-ID**と定義する。ASCII、Unicode、Sigma scanを渡さない。
- [scheduler.fs](../src/scheduler.fs)のSCHED-EVENTはreadyと配送順を検査してからE-ADDする。順序は`(time,class,device,serial)`。callbackは`( at payload -- )`で、呼出し前にSCHED-LAST-ID/AT/APPLIEDを保存する。THROWしたcallbackはpop済みで自動再試行しない。
- [events.fs](../src/events.fs)の全体容量は128。E-CANCELはevent IDで取消し、E-RESETでもserialを巻き戻さない。slot addressだけでイベントの同一性を判定しない。

## 時刻をどう付けるか

native入力はhostから**受信したときの仮想marker**をcallerが明示する。poll開始前に一度固定し、そのpollで得た全aggregate edgeへ同じmarkerを付ける。HOST-CLOCKやOS wallclockをエミュレーション時刻として代入しない。MAINの現在cycles、SUBの現在cycles、SCHED-NOWが常に等しいとは扱わない。

採用したnative専用受信markerの選択規則は、scheduler実行外でrefreshした後の

```text
max(SCHED-NOW, SCHED-LAST-AT + 1)
```

とする。初期LAST-AT=-1なら下限は0。NOWは非負、LAST-ATは初期値-1または非負であることと加算結果を受信前に検査する。LAST-AT=TIME-MAXなら加算せずoverflow error。NOW=TIME-MAX等も、その回の受信・後続の単調時刻進行を安全に行えない境界として受信前に拒否する。この規則は既に同時刻class2やdevice1のcallbackまで進んだ後にclass1/device0を遡って追加することを避ける。1nsは実キーの継続時間を意味しない。これは**native受信markerを選ぶために採用したcaller方針**であり、公開された入力時刻を補正する機能ではない。marker検査が失敗した場合はKEY-EVENTを消費しない。

明示時刻付きの登録APIとHOST-INPUTから得た時刻は変更しない。非負時刻とSCHED-ORDER-CHECKを通し、過去・同時刻逆順ならそのままerrorを返す。SCHED-NOWより過去でも最後に配送したkey以後の入力は既存schedulerが遅配として受理し得る。発生時刻とSCHED-LAST-APPLIEDの差を診断に残す。勝手に「今」へ移すことはしない。HOST-INPUTを未来まで先読みするかはcallerの明示now引数で決める。

同じpoll中のpressとreleaseは別々の不変recordとして保存する。しかし同じtimestampで連続配送されればCPUが中間状態を読める保証はない。短打を延ばすための架空timestamp、1命令保持、最低押下時間は追加しない。resyncは現在snapshotの差分通知であり、失われた過去edgeの時刻・順序・持続時間は復元しない。

## frontとbackendを分離する

native KHが更新するfront行列は、host入力源を集約した最新状態。CPUが読むbackend行列は、schedulerが配送を完了した状態である。**MAIN IN00..0Fはbackendだけ**を読む。未来のfrontを参照してpending通知を飛び越えない。SUBの全handler、MAINの他port/OUTは維持する。

HEADLESS経路も`(time, KB-ID, pressed)`という同じ論理edgeへ正規化する。nativeのReturn/KPEnter集約はKH側で済ませる。HEADLESS codeは既に論理IDなので架空のphysical scanへ逆変換しない。重複状態の入力はmatrixを変えないが、press/release別recordの順序を合成・省略してはならない。

初版の入力chainはnativeかHEADLESSのどちらか一方を入力源として選ぶ方針を採用する。両者を同時に別sourceとして同一キーへ混ぜるsource-count仕様は設けない。切替はscheduler実行外、全front/backend all-up、pending0で行う。HEADLESS側のfront更新を担うadapterも同じ論理edgeとbackend通知を扱い、KHのper-scan countへ直接細工しない。

初期化時にチェック済みfront KBの基準状態を別backendへcloneできる。ただし新規マシン起動・明示的入力chain再初期化の境界に限定し、運転中のfront→backend全面copyでqueueを迂回しない。KB自体にはpointerがなく、KB-CHECK後の/KEYBOARDコピーで独立状態になる。KH/native/通知contextはpointerや借用先を持つため、その全体MOVEをclone APIにしない。front/backend/context領域は相互に重ねない。

## 不変slotとAPI案

caller所有の通知contextに固定16slotを埋め込む。1slotはowner、used、generation、sequence、event ID、time、KB-ID、pressedを持つ。登録後は配送または明示取消しまでpayloadを変更しない。同contextのKI-ADD時刻は直前登録時刻以上（equal可）とする追加決定により、issued sequenceと配送順を一致させる。未来時刻の逆順ADDもpreflight clean rejectとなる。eventはclass1（CPU通知）、device0（MAIN入力先）へSCHED-EVENTで登録する。ここでdevice0はhostがMAIN CPU上で発生したという意味ではなく、通知先を表す接続方針である。

| API案 | 契約 |
|---|---|
| `KI-INIT ( front backend input -- )` | 実行外。独立KBを検査しbaselineをclone。既存pendingを黙って捨てず、先に明示reset/cancelを要求 |
| `KI-ADD ( time id pressed input -- event-id )` | 明示timeを変更せず、全引数/容量/順序/overflowを検査して1edgeを登録。frontを書き換えない低水準入口 |
| `KI-NATIVE-POLL ( marker limit native input -- consumed )` | markerを固定してKN-POLL。borrowed KHとfrontが一致することを先に検査し、postcommit sinkでKI-ADDへ接続 |
| `KI-HOST-INPUT ( now limit input -- consumed )` | HOST-INPUTのcodeをKB-IDとして検査し、返されたtimeで通知。空時は停止、limit付きで無制限drainしない |
| `KI-CANCEL ( id input -- flag )` | 自分のIDだけ対象。運転中の片edge取消しは整合性を壊すのでchainをFAILEDにし、再初期化を要求 |
| `KI-RESET ( input -- )` | 実行外。自分の全eventを取消し、世代更新。front/native/backendを揃えるcaller初期化手順の一部 |
| `KI-FAILED? / KI-PENDING / KI-LAST-ERROR` | callback中も読める診断。最終成功/失敗time、sequence、event IDも保持する |

slot16件を超えた場合は無言で捨てずerror。全体E-QUEUEが先に満杯でも同じ扱い。登録失敗時は未登録slotをusedとして公開せず、event/sequenceの成功診断を更新しない。generation/sequenceのsigned上限到達も加算前に拒否する。世代は明示resetで進め、sequenceは単調に保つ。event IDはE-ADDのserialを用いる。

配送callbackはused、owner、generation、slotに保存したIDとSCHED-LAST-IDの一致を確認する。reset前の古い世代、再利用前の古いIDから新slotを適用しない。payloadをlocalsへ取り込んでからbackendへKB-KEY!し、成功診断とslot解放を行う。callback内でCPU-RUNやscheduler再入はしない。入力context/backendの寿命はpending解放とhook解除までcallerが保持する。

## 失敗と所有権

native sinkのqueuefull/order errorはfrontcommit後に起こる。backendへ一部edgeだけ届いた状態を成功と扱わない。元errorを保存して通知chainをFAILEDへし、SCHED-STOPを要求、元errorを再THROWしてKH/KNにもFAILEDを残す。以後の入力mutationとbackend配送は拒否する。snapshot差分通知の途中失敗も同じで、front全更新済みを巻き戻したとは称しない。

HOST-INPUTは返した時点でproviderからrecordが消費されている。後段登録が失敗した場合も入力を読み直せると仮定せず、同じchain停止へ進む。公開KI-ADDの引数・順序・容量等のpreflight failureは、caller/frontが未commitならqueue/context無変更のclean rejectとしてよい。KH sink由来は既にfrontがcommitされており、HOST-INPUTのpop後にinvalid time/codeやfull/order failureが判明した場合もevent消費済みなので、chain FAILED/SCHED-STOPを必須とする。元FIFOの復元や自動retryはしない。これらを公開ADDのclean rejectと区別する。

callback適用失敗は当該eventがpop済み。元errorと失敗IDを保存し、slotを二重適用しない状態へ解放してFAILED/STOP、後続を適用しない。一般schedulerにfault latchを追加するのでなく、入力chain自身が失敗を保持する。SCHED-CONTINUEだけで再開してはならない。

復旧はscheduler停止→入力hook解除→自分の保留eventを取消し→KH/KN/front/backend/通知contextを明示再初期化→profile/observer/MAIN handlerを再接続する。新snapshot採用だけで未配送edgeが再送されると主張しない。KI-RESETはSCHED-IDLE必須なので、RUNNING=trueのSCHED-RESET initializer内から呼ばない。global reset前にdetach/cancelし、完了後にKI-INIT/再attachする。SCHED-INIT単独はqueueを消さないため入力resetの代用ではない。

KH-SINK!/MAIN IN00..0Fの接続は旧xtを保存し、解除時はまだ自分のwrapperの場合だけ復元する。別ownerによる置換を上書きしない。単一bindingの再接続は旧contextを検査・解除してから行い、古い借用先を参照し続けない。HOST-INPUTを呼ぶためにそのDEFERを置換する必要はない。HOST-CLOCK/RTC-SEED/FRAME/PCM、SUB handler、MAIN他portは変更しない。IO-RESET後は明示reattachする。

## 後続の受入試験

2669では同時刻両edge/異時刻順/16slot満杯/全体queue満杯/過去時刻拒否、reset世代・slot再利用・stale ID、backend cloneと2context分離、登録失敗時無変更、postcommit失敗とcallback失敗の停止・診断を人工試験する。

2670では実MAIN IN命令で00..0F/high port decodeとbackend専用読出し、future frontを過去INへ漏らさない列、HEADLESSのKB-ID検査とexact timestamp、native固定marker、Return alias、owner復元/他置換保持/IO-RESET再attach、SUBとHOST他callback不変を試験する。採用したnative NEXTstampについてclass2同時刻後、初期-1、NOW/LAST-ATのTIME-MAXと受信前拒否を固定する。

配送はmin CPU時刻の命令境界で行われる。timestamp順に配送しても、既に実行したMAIN INを遡及修正できないという[既存制約](NOTIFICATIONS.md)は残る。rawイベントの実timestampがない点と、このCPU命令粒度の制約は別問題である。
