# OPN immutable slot / scheduler replay（2680・2681）

`src/audio/opn-control.fs` はcaller-ownedな16slotとscheduler予約の独立MIT glue。2680で予約・公開・取消coreを作成し、2681でOTBのtrusted hooksと固定OC-FIREによるbackend replayを接続した。OC-INITだけではhookを登録せず、OC-ATTACHで明示接続する。自動native/timer driverはまだなく、callerが未処理native点を手動で進める。

## 配置と初期化

`PC88-OPN-CONTROL` vocabulary。callerは初回zero初期化した `/OC` bytesを確保する。Sigmaの8byte CELLで `/OC`=2848byte、header20CELL=160byte、16slot×168byte。2708でdriver tupleを4CELL追加したため、旧2816byteのlive contextを再利用しない。frontend OTB/backend OBは借用し、埋込み/コピーしない。

| header | 内容 |
| --- | --- |
| mark/front/backend/generation | selfと借用pointer、非wrap controller世代 |
| front-generation/backend-epoch/backend-generation | bind時のsource identity |
| sequence/ready/guard | 最後の公開sequence、core READYまたはSTOPPED、再入guard |
| poison/error/error-clock/error-sequence/error-event | fault診断 |
| active-slot | CANCEL失敗位置の診断用pointer |
| driver-owner/plan/commit/abort | trusted OPN driver登録。全zeroは従来manual経路 |

slotの先頭12CELLはowner/controller generation/front generation/backend epoch/backend generation/state/event ID/popped flag/stamp/original CLK/sequence/dispatch xt。続く72byteは [OB record](OPN_BACKEND.md)。初期slotは全byte0（FREE）。POPPED flagは実scheduler配送のID/class/device/stampとqueueからの取出しを検証した後だけ1にする。APPLYINGはbackend適用中、FAULTはその適用が失敗した状態。

`OC-INIT ( front backend control -- )` はscheduler readyかつidle、両CPUの実markerとSCHED-NOWが0であることを要求する。front/backは別領域で、OC全体とも非重複。front OTBはjournal未bind/非poison/guard非active、backend OBは非DIVERGED/guard非activeとする。backend GPIO/IRQ observerは既存OB契約どおり0。

cold値はNOW0、phase index/ticks/next grid0、scale6、OPN address/BUSY/status/SSG raw0、timer停止/deadline−1/status/IRQ/lastticks0、backend sequence0である。FMのraw256byteとlatch/counter等は0だが、**FM-MODIFIED=7、各operator attenuation=1023、stage=RELEASE4** が実RESETの非zero default。validatorはこの実sourceのcold像とchannel/operator予約領域0も検査する。FMの全stateをfrontからbackendへcopyして整合させることはしない。

既存OCの再INITでは保留slot0、guard0、新front generationが旧値より大きいこと、新backend `(epoch,generation)` が辞書順で大きいことを要求し、controller generationも+1する。同identityでsequenceを0へ戻さない。世代overflowは事前拒否する。cold constructorは外部queueを清掃しない。

## APIと責任範囲

| API | 契約 |
| --- | --- |
| `OC-INIT ( front backend control -- )` | cold借用contextを構築。OTB hookをbindしない |
| `OC-RESERVE ( operation value address CLK dispatch-xt control -- token error )` | 信頼controller用予約core。成功slot token/0、通常拒否0/error |
| `OC-ATTACH ( control -- )` | cold状態を再検証しOTBへ固定3hookを登録。READY=2 |
| `OC-DRIVER! ( owner plan-xt commit-xt abort-xt control -- )` | 内部接続。all-zeroまたは全値非zeroのtuple。既登録と同じtupleだけ再設定可能 |
| `OC-DRIVER-OWNER@ ( control -- owner )` | pure owner getter |
| `OC-PUBLISH ( slot control -- )` | RESERVED→COMMITTED、公開sequenceを1進める。raw commit後に呼ぶ内部接点 |
| `OC-ABORT ( slot control -- )` | RESERVEDのevent取消を証明してslotをFREEへ。sequenceは消費しない |
| `OC-CANCEL ( control -- )` | scheduler/CPU idleで全保留eventを検査して取消。READYをfalseへしSTOPPEDで終了 |
| `OC-SLOT ( index control -- slot )` / `OC-USED ( control -- count )` | 0..15の診断slotと使用数 |
| `OC-FRONT@ / OC-BACKEND@ / OC-GENERATION@ / OC-SEQUENCE@` | `( control -- value )` pure getter |
| `OC-READY? / OC-POISONED? / OC-ERROR@ / OC-ERROR-CLOCK@ / OC-ERROR-SEQUENCE@ / OC-ERROR-EVENT@` | `( control -- value )` pure fault診断 |

driver登録中はprivate health checkerが新raw予約前とFIRE時にowner/identity/ACTIVE/poisonを確認する。owner0は従来manual経路として常にhealthy。未開始driver・driver故障・CANCEL後は予約を拒否し、健康判定自体はstateを変更しない。`OC-DRIVER-STOP!` はOD内部からだけ呼ぶsticky停止通知で、初発error/clock/eventを保持してschedulerを止める。CANCELでも同epochのraw予約を再開させない。

RESERVE/PUBLISH/ABORTはtrusted内部接点であり、任意consumerへ公開するraw I/O APIではない。単独coreのcallerは実source marker・operationを渡し、原CLKの単調順とraw commit前後の順を守る。dispatch-xtは有効な実行tokenを指定し、その寿命をslotが解放されるまで維持する。ATTACHEDでは固定hook adaptersから呼び、dispatch-xtに固定OC-FIREを使う。consumerが内部coreを迂回して人工recordを追加する契約ではない。

sourceのidentityと整合は各予約/公開で検査する。front ownerは未bindの0、または同controlだけを許す。ATTACHEDでは固定3hook xtとowner一致も確認する。原OTB setterを迂回した変更や別consumerによるslot/queueの直接変更は禁止。recordとsourceを呼出し中に外部threadから変更しない。

## 予約と公開

operationはOB-ADDRESS=1、DATA=2、WARM=3。value/addressは正規化済みbyte、DATA以外のaddressは0、WARM valueは0。元CLKから `T>NS` floorを計算し、slotとOB recordの両方へ保存する。CLK72は18028nsとなるが、recordには72を保持し、stampの逆floor71へ置き換えない。

未公開RESERVEDは1件だけ許す。last published sequence+1を次recordへ設定し、FREE slotを確保した後、`SCHED-EVENT(stamp,E-CPU-NOTIFY,device0,dispatch-xt,slot)` を登録する。slotには実event ID、xt、stampを固定する。E登録で失敗したら仮slotを全byte0へ戻す。

ring16件満杯、共有E128件満杯、event serial枯渇、scheduler順序不正、時刻/入力不正は通常errorとして0/errorを返す。正常な容量不足でpoisonを立てず、front/backendを変更しない。変更前のcontext不正・STOPPED・再入はTHROWで拒否する。

PUBLISHはsource/slotの各世代、recordのowner/epoch/generation/sequence/CLK/stampとslotの対応を検査し、event IDに対応するqueue recordが同じslot/xt/stamp/class1/device0であることを確認する。正常ならstateをCOMMITTEDへし、control sequenceを進める。reserve時点ではsequenceを進めないので、ABORT後の次予約は同じsequenceを使える。

PUBLISH自体はfront rawを実行しない。OTB trusted publish接点からraw commit後に呼び、GPIO observerより前に完了させる。既存front/backend FM contextの全copyは行わない。

## 取消とslot寿命

ABORTはRESERVEDだけを対象にする。queueをscanしてevent IDを探し、payload/xt/stamp/class/deviceがslotの記録と一致した後、E-CANCELがTRUEを返したことを確認してFREEへする。COMMITTEDをABORTしてrawを失う経路は許さない。

CANCELは最初にSTOPPEDにし、全slotのidentityと全eventの取消根拠を検査してから取消を実行する。他機器eventは対象にしない。全取消成功後もSTOPPEDのままで、同じsequence列へ継続しない。新source identityのcold再INITが必要である。

E-CANCEL=FALSEを、既に配送されたはずだと推測してFREEへしない。event ID不在、異なるpayload/xt/stamp/class/device、slot世代不一致ならpoisonと元errorを残し、不確定slotを保持する。2681のOC-FIREで正しく取出し済みと証明したPOPPED slotだけは、該当IDがqueueに存在しないことを再確認して明示CANCELで解放できる。backend適用失敗recordを再送する経路ではない。

unknown eventのfault後は、保留slotが残るためOC-INITでも上書きできない。callerが実行を止め、machine全体のqueueをE-RESETで確実に清掃した上で、旧contextを診断後に破棄し、新しいzero初期化contextとcold sourceを構築する。queueが生きたままOC領域をERASEして再利用してはいけない。

## エラーとfault

−9165 OC-STATE-ERROR、−9166 OC-ARGUMENT-ERROR、−9167 OC-POISON-ERROR、−9168 OC-REENTRY-ERROR、−9169 OC-PAYLOAD-ERRORを使用する。E-FULL/SERIAL/SCHED-ORDER/TIME等は由来のcodeを保つ。

通常RESERVE拒否は非poison。PUBLISH/ABORT/CANCELでslot/event整合が崩れた場合は元errorを保存してpoisonにし、guardを解除する。source、slot、queueの完了済み変更を自動rollbackしない。CANCELは事前に全proofを確認するが、予期しない途中failureも自動再試行しない。source identityが予約前に変わった場合は通常予約を拒否し、sourceへ戻す操作やcopyを行わない。

poison後もpure getterと明示CANCELによる診断・取消を利用できる。その他mutable APIは拒否する。frontがpoisonの場合、次のOC mutable APIは元front error/CLK/公開sequenceを診断へ転記し、OCもpoison/STOPPEDにする。idle側で検出した場合もSCHED-STOPを無条件に要求し、後続CPU instructionが配送前に進むことを防ぐ。frontで公開済みのrecordを取消したり、再送したりしない。

## 2680の検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-control.fs
```

固定Sigma0.15.3、実行版SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。**173 checks, 0 failures**。

cold default、coldでないraw/dirty/attenuation/BUSY/CPU marker拒否、全領域alias、2つのsource identity更新、pure getter全context保持、slotとrecord、予約時sequence不変/公開時更新、abort後再予約、16ring満杯、128E満杯、serial枯渇、class順拒否、source generation変更、CLK72保持、record sequence変造、未公開二重予約、guard再入、取消proof、unknown cancel false、tamperしたevent保持、STOPPEDとpoisonを検査した。

serial枯渇fixtureはtest内でE-LAST-SERIALを明示注入して検証後に戻す。自然な実行でserialを巻き戻すAPIではない。2680のcore試験ではsourceのraw/phase/FM時間を進めず、dispatch回数0だった。2681の実配送試験は次節へ記録する。backend native点を高速計数だけで飛ばしたり、実際の原本波形を生成したりしていない。

OTB/OBの既存APIは変更しない。実hook/配送は2681で接続し、追加統合境界2676、native/timer driver2664、原本比較2665、PIC2632、SSG/host PCM2359へ分離している。

既存回帰はOTB1701、OB5071、events216、notifications70項目が成功した。既存sourceに変更は加えていない。

## 2681：OTB接続とscheduler配送

`OC-ATTACH` はscheduler/CPU idle、保留slot0を要求する。未ATTACH時は、両CPU実marker/SCHED-NOW/OC sequenceが0、front/backendのcold状態がINIT後も保たれていることを再検証する。INIT後にunhooked rawを書いた場合は、その履歴を失ったままattachしない。既ATTACHEDで保留0の同値attachはbinding確認だけで戻る。別ownerへの移譲は既存OTB契約どおりcold再構築が必要である。

READYの数値は1=unattached core、2=ATTACHED、0=STOPPED。OC-READY?は従来どおりboolean。固定3hookの登録順はreserve/publish/abortであり、callbackのstackは [OPN_JOURNAL_HOOKS.md](OPN_JOURNAL_HOOKS.md) のとおり。

- reserveは元operation/value/selected-address/CLKを受け取り、OC-FIREを固定dispatch xtとしてslot+E eventを事前予約する。
- publishはOTBのRAW_STARTED段階と元metadataが予約slotと一致することを確認し、COMMITTEDへ公開する。
- abortはOTBのRESERVED段階と元metadataを確認し、取消proofを持つ未公開slotだけを解放する。

private `(OC-BINDING-CHECK)` DEFERはForthの定義順の前方参照を解くためだけに使い、file loadの最後に固定checkerへ初期化する。publicな実行時差替えAPIではない。固定checkerはowner/3hook xtとATTACHEDの各slotのdispatch xtがOC-FIREであることを確認する。

### OC-FIREの順序

schedulerのcallback stackは `( occurrence-ns slot -- )`。CPUを実行せず、次の手順を行う。

1. SCHED-RUNNING=true、CPU-RUNNING=false、slot owner/controller generation/front generation/backend identity、SCHED-LAST-ID/AT/CLASS/DEVICE、元stamp、slotのevent ID/dispatch、POPPED=0を確認する。同じIDがqueueにまだ残る場合も拒否する。
2. この実取出しproofが成立した場合に限りPOPPED=1とする。CPU inlineや直接の人工OC-FIRE呼出しはproofを作れない。
3. controller READY/poisonとfront poison、ATTACHED、固定hook binding、現在source identityを確認する。COMMITTEDであること、slot/OB recordのowner/epoch/generation/sequence/元CLK/stamp、operation/value/addressの構造を検査する。元CLKをnsから逆算しない。
4. APPLYINGへしてOB-REPLAYを一度だけ呼ぶ。正常適用後にslotを全byte0へ戻す。OB sequenceが成功済みの証拠となる。

recordのpayloadをcallerが直接書き換えるAPIは提供しない。ここでのimmutable契約はcallerもslot/recordを無断変更しないことを前提とし、任意のプロセスメモリ改変を安全に扱う機構ではない。

取出し後の失敗ではeventは自動再登録しない。元errorを保持してcontrollerをpoison/STOPPEDにし、SCHED-STOPも要求する。APPLYING中の失敗はFAULTとして保持する。取出しproof後、source不整合やfront poisonで適用前に止まった場合はCOMMITTEDを保持する。knownPOPPED=1でも、raw適用成功を意味しない。

front GPIOthrowは既にOTB側でPUBLISHED/tokenを保持している。次のOC mutationまたは配送でfront poisonを検出し、元GPIO errorをOC診断へ保存する。COMMITTED recordをbackendへ適用しない。純粋getterでの診断後、全chainの明示cold復旧を必要とする。

### native更新と未実施範囲

自動FM/timer driverはまだない。callerはOC-FIREでraw@Tを適用する前に、未処理NEXT-NATIVE<Tを手動OB-NATIVE-STEPで完了する。同時刻Tはrawを先、native stepを後にする。原本に必要なFM clockを高速BEFOREの計数だけで飛ばさない。

実試験ではraw@0の12recordをSCHED-RUNで配送してからnative0を手動処理し、raw@72の2recordを配送してからnative72を手動処理した。未処理native0を残してraw@1を配送する負例はOB-ORDER-ERRORを保持して停止した。これは自動driverやhost PCMの実装ではない。

2681追加後は **244 checks, 0 failures**。2680の173項目を維持し、実OTB reserve/publish→SCHED配送→OB replay→解放、GPIO observerがfront1回/backend0回、実ring/E満杯のfront全state保持、source epoch/generation/record epoch/LASTID破損、knownPOPPED取消、cold attach再検証、GPIOthrow後COMMITTED保持、人工directFIREと実CPU OUT inlineからの偽造拒否を検査した。

独立C++原本とのjournal統合比較、原本波形、実機、host音声は未実施。後続2665等の範囲と区別する。

2681の既存回帰はOTB1701、OB5071、MAIN864、IO3726、events216、notifications70項目が成功した。

idle側のfront poison検出でSCHED-STOPPED=trueとなり、通常SCHED-RUNが全recordを未配送のまま残すことも確認した。さらに試験で明示SCHED-CONTINUEした負例でも、poisoned ownerがCOMMITTEDをbackendへ適用しない。これは自動再開や復旧成功を意味しない。

## 2676：独立したjournal境界試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-control-boundaries.fs
```

開始時のrepositoryは `f826c8c`、controller runtimeは2681の `905fd60`。新しい独立suiteを作成し、固定Sigma0.15.3（上記実行版hash）で **1010 checks, 0 failures**。runtimeは変更せず、以下を実OTB→OC→scheduler→OB経路で検査した。

| 対象 | 独立した期待/確認 |
| --- | --- |
| 同CLKのADDRESS/DATA/WARM/ignored/prescale | 14recordを別々に保持し、最終sequence14、address2D、scale6、warm前SSG/frequencyは0、ignored B8も0。最後のDATAがscale2なのでBUSY終端64を保持 |
| 2contextのinterleave | 同class1/device0/CLK0へ交互登録。各backend sequence4、SSG値3/4へ独立更新。最終SCHED-LAST-IDは最後の実予約IDに一致 |
| clean rejection | ring16、共有E128、serial枯渇、同時刻class逆行。front FM/OPN/OPT/OPH/OTB、OB、OC、E全byte/count/serialをsnapshot比較して保持 |
| trusted reserve/publication THROW | 予約を確保した後にthrowした場合はRESERVED/eventを残す。実公開後のthrowではCOMMITTEDを残し、OTBはRAW_STARTEDとして不確定returnを記録。元errorを次OC診断へ伝える |
| preRAW timer failure / abort | 人工timer scale破損で元−9100を発生させ、実abortでevent取消/slot解放、sequence0、未消費期限0/phase index0保持。abortの実取消後THROWでも主errorを置換せず、OTBはRESERVED/tokenとpoisonを保持 |
| GPIO observer THROW | 実公開後の元−7793、PUBLISHED/token、COMMITTED recordを保持。idle側検出でglobal停止し、通常RUNでqueueを消費しない |
| recordの破損 | 有効な確保領域にあるowner/GEN/sequence/stamp/CLKを変造し、実配送で適用前拒否。実POPを確認済みのslotは明示CANCELで解放可能 |
| source identityの変更 | front GEN、backend epoch/GENを変更し、旧recordを適用せずpoison/COMMITTED保持 |
| stale ID / queue proof | 古いevent ID、外部取消で不在となったeventを既配送と推測しない。unknown falseはslotを保持する |
| dispatch key | 実queueのclass/device/時刻を変造し、SCHED-LAST情報との不一致を拒否。known-POPPEDを立てない |
| 元CLK/floor stamp | CLK72=18028nsを確認し、逆floor71へ置換せずOB NOW72で適用。raw後のmanual native72でticks1→2を確認 |
| CPU inline / reset lifetime | 実CPU OUT callbackからの直接FIREは拒否し、known-POPPED=0/実eventを保持。全machineのqueue清掃とcold構築後は新eventだけを適用 |

trustedhook例外は**private fieldへ人工proxyを注入したfault fixture**である。proxyはOCの本来の固定hookへ一時的に戻して実予約または公開を完了した後、意図的にTHROWする。public setterで稼働中hookを再bindできる契約ではない。abort fixtureも人工的にtimer scale/期限を変更して例外境界を作っており、通常ハードウェア入力でその状態になると主張しない。元throw、保持slot、guard/WORK清掃、停止を別々に検査する。

破損fixtureは生存する確保region内のmetadataを対象にし、任意pointerの安全なdereferenceまで検証したものではない。serial最大値も明示注入の境界試験で、自然経過による枯渇の実行や実行時のserial巻戻しではない。取消不能slotの破棄はglobal queueを明示清掃し全cold構築した後だけに行う。

native更新はcallerが明示OB-NATIVE-STEPで行い、同時刻はraw先→native後。自動timer/native予約（2664）、原本C++統合比較（2665）、PIC、SSG/host PCM、実機音声、Linux/macOS実行はこの試験に含まない。単体のForth glue検証と実機・原本波形一致を区別する。

2676の回帰は既存controller244、OTB1701、OB5071、events216、notifications70項目が成功した。新boundary suiteは2回実行して同じ1010項目成功を確認した。runtimeに修正が必要な不一致は見つからなかった。
