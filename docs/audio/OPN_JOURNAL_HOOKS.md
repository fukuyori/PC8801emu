# OPN journal予約・公開・取消hook（2674）

[front timedbus](OPN_TIMED_BUS.md) のADDRESS/DATA/WARMへ、後続journal controller用の内部接点を追加した。controller本体、slot ring、scheduler event配送、backend呼出しはまだ実装していない。循環includeを避け、OTBはopaque ownerと3つの実行tokenだけを借用する。runtime glueは独立MITであり、ymfmにjournal APIがあるという主張ではない。

## 登録とowner排他

`OTB-JOURNAL! ( owner reserve-xt publish-xt abort-xt bus -- )`。未設定は4値すべて0。新規登録は4値すべて非0とする。部分的な登録は−9153。xtが実行可能か、ownerが生存するかはcallerの責任である。

一度bindした後は、同owner・同3xtの完全同値登録だけを許す。別owner、同ownerのxt差替え、all0への解除も拒否する。未配送slotの有無をOTBは推測しない。所有移譲は、controllerが保留queueを清掃し、全入力chainをcold初期化した後、新しいOTB generationで再登録する。guard中の登録・再登録・解除は−9151、poison中は−9152。

同一busはsingle owner/single threadで操作する。reserve/publish/abortはcontroller内部の信頼接点として登録し、任意consumerへ通知するobserverに使わない。信頼接点という分類は、throwしないことの実行時保証ではない。予期しないthrowは下記のfault契約で扱う。source CPU/MAINの認可は将来controller/MAIN glueが行い、OTBが別CPUを暗黙に発生元として扱うことはない。

bind中は原OPN/OPT/OPH mutable API・raw cellを迂回して操作せず、callbackからscheduler dispatchや別consumerによるraw event消費を起こさない。純粋getterは利用できる。

## サイズと状態

2674で/OTBは96byteから **192byte** に拡張した。先頭6CELLとgenerationのoffsetは維持し、その後に以下の12CELLを置き、WORK48byteはoffset144から始まる。callerは/OTBで再確保する。旧96byte領域を新APIへ渡してはいけない。/OPN104byteは変更していない。

| field | 内容 |
| --- | --- |
| JOWNER / JRESERVE / JPUBLISH / JABORT | ownerと3xt |
| JPHASE / JTOKEN | envelope段階とopaque予約token |
| JOPERATION / JVALUE / JADDRESS / JCLOCK | operation、正規化済み8bit value、DATA選択address、元chip CLK |
| POISON / ERROR | sticky faultと主error |

operationは `OTB-J-ADDRESS`=1、`OTB-J-DATA`=2、`OTB-J-WARM`=3。DATA以外のselected addressは0、WARMのvalueは0。DATAのaddressはraw write前の現在addressを固定する。valueは元CPU入力を255 ANDして記録する。clockはnsへ丸めず、元chip clockを保持する。

phaseは `OTB-J-IDLE`=0、`OTB-J-RESERVING`=1、`OTB-J-RESERVED`=2、`OTB-J-RAW-STARTED`=3、`OTB-J-PUBLISHED`=4。正常成功時はphase/token/operation/value/address/clockを0へ戻す。poison時は診断用に保持する。WORKとguardはfault時も清掃する。

## Callback stackと返値

| hook | stackと契約 |
| --- | --- |
| reserve | `( bus -- token error )`。成功は非0token/0error。通常拒否は0token/非0error |
| publish | `( bus -- )`。予約slotをCOMMITTEDへ公開する内部操作 |
| abort | `( bus -- )`。raw開始前の予約を取消す内部操作 |

hookはbusからownerとmetadataを取得する。tokenはopaque cellであり、OTBからdereferenceしない。通常reserve拒否はcontrollerがslot/eventを残さず返す契約で、OTBはそのerrorをそのまま返してpoisonにしない。成功tokenが0、またはtokenとerrorが両方非0なら−9154でpoison。reserveがTHROWした場合はtokenを返せていないため、controller自身がpending診断を保持する必要がある。

publishは通常経路で割当て、queue追加、容量判断、外部callbackを行わず、先に確保したslotの公開に限定する。2675ではこれを内部の検証済みstoreとして実装する。OTBのxt接口から任意の実装が登録できることと、controller実装のこの契約は区別する。

## 処理順と公開点

1. bus/guard/poison、DATAのBUSY期限、source時刻、WORK phaseの予測を事前検査する。ここでは実componentを進めない。
2. metadataとRESERVINGを設定しreserveを呼ぶ。通常capacity拒否なら実componentを保持し、metadata/WORKを清掃して戻る。
3. RESERVED後にOPTの先行期限を処理し、成功後にWORK位相をcommitする。
4. 最初のraw処理直前にRAW_STARTEDを立てる。ADDRESSのaddress store、DATAのOPT-WRITE/SSG/FM write、WARMのresetへ進む。
5. address/scale、またはDATAのlatch/FM/timerとBUSY/NOW/status、またはWARM stateを全commitした後、publishを呼ぶ。
6. publishの正常return後にPUBLISHEDへする。DATAのGPIO output observerはその後に呼ぶ。
7. public callの正常終了時にmetadataを清掃する。

rawの前にreserveを終えるので、front成功return後のqueue追加に依存しない。GPIOthrow時も公開済みrecordを失わない。STATUS/DATA read/ADVANCEとcallback setterはraw予約を行わない。読出しによるfront timer進行をbackendで再生する必要がある設計にせず、backend timer/native driverは別に自律走行させる。

ADDRESSの公開はaddressとOPT/OPH scale同期の後。DATA0x24..27は従来どおりOPT-WRITEがFM writeも所有し、二重適用しない。WARMはOPTによるFM resetとOPN bus-only resetの後。原OPNの公開APIは変更していない。

## 例外とpoison

| 失敗位置 | 契約 |
| --- | --- |
| 通常preflight / reserve `(0,error)` | rawなし。実component保持、metadata清掃、非poison |
| reserve THROW / 不正返値pair | RESERVINGと取得できたtoken/metadataを保持しpoison。外部予約副作用を推測してabortしない |
| RESERVED後、RAW_STARTED前の先行timer等のthrow | abortを呼ぶ。成功したらmetadata清掃、元errorを伝播。既完了timer/status/CSM等は従来どおり保持 |
| abort THROW | 元のcomponent errorを主errorとして保持しpoison。RESERVED/tokenを残す。abort側の詳細はcontrollerの診断責任 |
| RAW_STARTED後、publish完了前のthrow | 予約をabortせず、元errorとRAW_STARTED/tokenを保持しpoison |
| publish正常後のGPIOthrow | 元GPIO errorとPUBLISHED/tokenを保持しpoison。公開済みrecordを取消さない |

publishが外部slotを更新してからTHROWした場合も、OTBはその成功を断定せずRAW_STARTEDを保持する。controllerはslotの実状態と合わせて診断する。公開を再実行したり、rawを再送したりしない。RAW_STARTEDは保守的な境界であり、直後のcomponent事前検査がthrowしてraw変更がなかった場合でも、自動的に未開始へ戻さない。

abort自体も信頼接点だがthrow可能性を虚偽に排除しない。abort失敗時に発端errorを置き換えない。hookの外部作用、GPIO、先行timer expiryの完了をrollbackしない。

poison後は全I/O/ADVANCE/設定変更を−9152で拒否する。callerは停止し、front/controller/backend/queueを含む全chainをcold初期化し、新しいgenerationでbindし直す。単なるOTB hook解除や自動retryで回復したとは扱わない。OTB-INIT自体は外部queueを取消さないため、callerが先に清掃する責任がある。

hook未設定時のGPIOthrowは従来契約を維持し、journal poisonは立てない。hook付きでもraw予約のないinput GPIO/read失敗をraw公開失敗として扱わない。既存source NOWの部分進行を診断し、安全な命令resumeを保証しない。

## Pure diagnostics

`OTB-JOURNAL-OWNER@ / PHASE@ / TOKEN@ / OPERATION@ / VALUE@ / ADDRESS@ / CLOCK@` はそれぞれ完全名に `OTB-JOURNAL-` prefixを付けた `( bus -- value )` getter。`OTB-POISONED?` と `OTB-ERROR@` もpureである。

これらはself markerだけを検査し、componentが部分的に不整合でもfault情報を読める。通常のcomponent pointer getterは従来の整合検査を行うため、不整合時に失敗する場合がある。任意の不正process pointerを安全に読める保証ではない。

## 実行結果と残作業

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-timed-bus.fs
python scripts/check-opn-timed-bus.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。単体 **1701 checks, 0 failures**。旧685項目を保持し、operation/value/address/CLK、byte正規化、全3raw成功、read非予約、owner排他、通常拒否の全component保持、reserve THROW/返値pair、publish前後のthrow、preRAW timer部分失敗とabort成功/失敗、RAW_STARTED後overflow、公開後GPIOthrowの保持/poison/guard cleanupを追加した。

hook無しのactual ym2203比較は **26881行/860192整数exact、C++/Forth双方2回再現、11負例**。canonical hashは `3f2b43cc39437c6b288db3891285cae2e600b29cb04cd8d09cd8bbbae966f7bb` で旧結果と同じ。固定vendor sourceは `7c14828549bcfc0fde5347aa32518eb25386d68b`。比較器は/OTBをsymbolic確保するため変更不要だった。

source/test/scriptの全/OTB参照を検索し、固定96byteを使うcallerがないことを確認した。旧sizeの単体期待と現行文書を更新した。新192byte領域のsourceとのoverlap検査は/OTBを使うため拡張後の末尾も対象になる。

controllerの予約slot/E配送は2675、統合境界は2676、自動native/期限driverは2664、原本統合比較は2665、PICは2632、SSG/host PCMは2359。このtaskのmock成功は、それらの実装完了や実機音声の確認を意味しない。
