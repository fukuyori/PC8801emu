# OPN immutable slot core（2680）

`src/audio/opn-control.fs` はcaller-ownedな16slotとscheduler予約の独立MIT core。予約・内部公開・取消を実装した段階であり、**OTBへhookを登録しない**。実際のbackend replay callback、SCHED-LAST-ID検査、配送後release、front GPIO失敗との統合は2681以降で接続する。人工dispatch xtを登録する単体試験は配送せず、取消までを検証する。

## 配置と初期化

`PC88-OPN-CONTROL` vocabulary。callerは初回zero初期化した `/OC` bytesを確保する。Sigmaの8byte CELLで `/OC`=2816byte、header16CELL=128byte、16slot×168byte。frontend OTB/backend OBは借用し、埋込み/コピーしない。

| header | 内容 |
| --- | --- |
| mark/front/backend/generation | selfと借用pointer、非wrap controller世代 |
| front-generation/backend-epoch/backend-generation | bind時のsource identity |
| sequence/ready/guard | 最後の公開sequence、core READYまたはSTOPPED、再入guard |
| poison/error/error-clock/error-sequence/error-event | fault診断 |
| active-slot | CANCEL失敗位置の診断用pointer |

slotの先頭12CELLはowner/controller generation/front generation/backend epoch/backend generation/state/event ID/popped flag/stamp/original CLK/sequence/dispatch xt。続く72byteは [OB record](OPN_BACKEND.md)。初期slotは全byte0（FREE）。POPPED flagとAPPLYING/FAULT stateは後続2681用であり、このleafでは配送側から更新しない。

`OC-INIT ( front backend control -- )` はscheduler readyかつidle、両CPUの実markerとSCHED-NOWが0であることを要求する。front/backは別領域で、OC全体とも非重複。front OTBはjournal未bind/非poison/guard非active、backend OBは非DIVERGED/guard非activeとする。backend GPIO/IRQ observerは既存OB契約どおり0。

cold値はNOW0、phase index/ticks/next grid0、scale6、OPN address/BUSY/status/SSG raw0、timer停止/deadline−1/status/IRQ/lastticks0、backend sequence0である。FMのraw256byteとlatch/counter等は0だが、**FM-MODIFIED=7、各operator attenuation=1023、stage=RELEASE4** が実RESETの非zero default。validatorはこの実sourceのcold像とchannel/operator予約領域0も検査する。FMの全stateをfrontからbackendへcopyして整合させることはしない。

既存OCの再INITでは保留slot0、guard0、新front generationが旧値より大きいこと、新backend `(epoch,generation)` が辞書順で大きいことを要求し、controller generationも+1する。同identityでsequenceを0へ戻さない。世代overflowは事前拒否する。cold constructorは外部queueを清掃しない。

## APIと責任範囲

| API | 契約 |
| --- | --- |
| `OC-INIT ( front backend control -- )` | cold借用contextを構築。OTB hookをbindしない |
| `OC-RESERVE ( operation value address CLK dispatch-xt control -- token error )` | 信頼controller用予約core。成功slot token/0、通常拒否0/error |
| `OC-PUBLISH ( slot control -- )` | RESERVED→COMMITTED、公開sequenceを1進める。raw commit後に呼ぶ内部接点 |
| `OC-ABORT ( slot control -- )` | RESERVEDのevent取消を証明してslotをFREEへ。sequenceは消費しない |
| `OC-CANCEL ( control -- )` | scheduler/CPU idleで全保留eventを検査して取消。READYをfalseへしSTOPPEDで終了 |
| `OC-SLOT ( index control -- slot )` / `OC-USED ( control -- count )` | 0..15の診断slotと使用数 |
| `OC-FRONT@ / OC-BACKEND@ / OC-GENERATION@ / OC-SEQUENCE@` | `( control -- value )` pure getter |
| `OC-READY? / OC-POISONED? / OC-ERROR@ / OC-ERROR-CLOCK@ / OC-ERROR-SEQUENCE@ / OC-ERROR-EVENT@` | `( control -- value )` pure fault診断 |

この段階のRESERVE/PUBLISH/ABORTはtrusted内部接点であり、任意consumerへ公開するraw I/O APIではない。callerは実source marker・operationを渡し、原CLKの単調順とraw commit前後の順を守る。dispatch-xtは有効な実行tokenを指定し、その寿命をslotが解放されるまで維持する。このleafでは人工xtを使ってscheduler配送を行わない。未完成のreplay callbackやhook adapterをfrontへ登録していない。

sourceのidentityと整合は各予約/公開で検査する。front ownerは未bindの0、または同controlだけを許す。後続2681は固定hook xtとowner排他を追加する。原OTB setterを迂回した変更や別consumerによるslot/queueの直接変更は禁止。recordとsourceを呼出し中に外部threadから変更しない。

## 予約と公開

operationはOB-ADDRESS=1、DATA=2、WARM=3。value/addressは正規化済みbyte、DATA以外のaddressは0、WARM valueは0。元CLKから `T>NS` floorを計算し、slotとOB recordの両方へ保存する。CLK72は18028nsとなるが、recordには72を保持し、stampの逆floor71へ置き換えない。

未公開RESERVEDは1件だけ許す。last published sequence+1を次recordへ設定し、FREE slotを確保した後、`SCHED-EVENT(stamp,E-CPU-NOTIFY,device0,dispatch-xt,slot)` を登録する。slotには実event ID、xt、stampを固定する。E登録で失敗したら仮slotを全byte0へ戻す。

ring16件満杯、共有E128件満杯、event serial枯渇、scheduler順序不正、時刻/入力不正は通常errorとして0/errorを返す。正常な容量不足でpoisonを立てず、front/backendを変更しない。変更前のcontext不正・STOPPED・再入はTHROWで拒否する。

PUBLISHはsource/slotの各世代、recordのowner/epoch/generation/sequence/CLK/stampとslotの対応を検査し、event IDに対応するqueue recordが同じslot/xt/stamp/class1/device0であることを確認する。正常ならstateをCOMMITTEDへし、control sequenceを進める。reserve時点ではsequenceを進めないので、ABORT後の次予約は同じsequenceを使える。

このleafのPUBLISHはfront rawを実行しない。2681のOTB trusted publish接点からraw commit後に呼び、GPIO observerより前に完了させる。既存front/backend FM contextの全copyは行わない。

## 取消とslot寿命

ABORTはRESERVEDだけを対象にする。queueをscanしてevent IDを探し、payload/xt/stamp/class/deviceがslotの記録と一致した後、E-CANCELがTRUEを返したことを確認してFREEへする。COMMITTEDをABORTしてrawを失う経路は許さない。

CANCELは最初にSTOPPEDにし、全slotのidentityと全eventの取消根拠を検査してから取消を実行する。他機器eventは対象にしない。全取消成功後もSTOPPEDのままで、同じsequence列へ継続しない。新source identityのcold再INITが必要である。

E-CANCEL=FALSEを、既に配送されたはずだと推測してFREEへしない。event ID不在、異なるpayload/xt/stamp/class/device、slot世代不一致ならpoisonと元errorを残し、不確定slotを保持する。このleafには配送済み証明を作るcallbackがないため、POPPED flagを使った解放は実装しない。後続2681が取出し時のSCHED-LAST-IDとsource identityを確認して初めてその経路を追加する。

unknown eventのfault後は、保留slotが残るためOC-INITでも上書きできない。callerが実行を止め、machine全体のqueueをE-RESETで確実に清掃した上で、旧contextを診断後に破棄し、新しいzero初期化contextとcold sourceを構築する。queueが生きたままOC領域をERASEして再利用してはいけない。

## エラーとfault

−9165 OC-STATE-ERROR、−9166 OC-ARGUMENT-ERROR、−9167 OC-POISON-ERROR、−9168 OC-REENTRY-ERROR、−9169 OC-PAYLOAD-ERRORを使用する。E-FULL/SERIAL/SCHED-ORDER/TIME等は由来のcodeを保つ。

通常RESERVE拒否は非poison。PUBLISH/ABORT/CANCELでslot/event整合が崩れた場合は元errorを保存してpoisonにし、guardを解除する。source、slot、queueの完了済み変更を自動rollbackしない。CANCELは事前に全proofを確認するが、予期しない途中failureも自動再試行しない。source identityが予約前に変わった場合は通常予約を拒否し、sourceへ戻す操作やcopyを行わない。

poison後もpure getterと明示CANCELによる診断・取消を利用できる。その他mutable APIは拒否する。coreはまだfront GPIOthrowやOTB RAW_STARTEDを観測するhookを持たず、その失敗を統合して止める処理は2681の範囲である。

## 2680の検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-control.fs
```

固定Sigma0.15.3、実行版SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。**173 checks, 0 failures**。

cold default、coldでないraw/dirty/attenuation/BUSY/CPU marker拒否、全領域alias、2つのsource identity更新、pure getter全context保持、slotとrecord、予約時sequence不変/公開時更新、abort後再予約、16ring満杯、128E満杯、serial枯渇、class順拒否、source generation変更、CLK72保持、record sequence変造、未公開二重予約、guard再入、取消proof、unknown cancel false、tamperしたevent保持、STOPPEDとpoisonを検査した。

serial枯渇fixtureはtest内でE-LAST-SERIALを明示注入して検証後に戻す。自然な実行でserialを巻き戻すAPIではない。sourceのraw/phase/FM時間はこの試験で進めず、dispatch回数0である。backend native点を高速計数だけで飛ばしたり、実際の原本波形を生成したりしていない。

OTB/OBの既存APIを変更せず、実hook/配送は2681、統合境界2676、native/timer driver2664、原本比較2665、PIC2632、SSG/host PCM2359へ分離している。

既存回帰はOTB1701、OB5071、events216、notifications70項目が成功した。既存sourceに変更は加えていない。
