# OPN driver予約とtimer/native配送（2718・2719・2722・2765・2766）

`src/audio/opn-driver.fs` は独自MITのForth glue。設計は [OPN_DRIVER_DESIGN.md](OPN_DRIVER_DESIGN.md)。固定Sigma・vendor原本を変更しない。

## 現在の範囲

2718ではcold constructor、初期native0の予約、取消と実event proofを実装した。header24CELL（末尾1CELLはregistry link）、OPH scratch48byte、12CELL payload4bankで `/OD=624`。2719でtimer/nativeの各2bank計画・交換を追加した。各kindのQUEUEDは最大1本。候補は旧予約とは別bankへ作り、変更しないkindでは旧bankを保持する。

`OD-INIT ( control driver -- )` はidle、実OC-ATTACHED、pending0/sequence0、backendとphaseのcold状態、両CPUとSCHED-NOW0、初回driver全zeroを検査する。driverとOC・OB・front OTB/OPN/OPT/OPH/FMの重複を拒否する。sourceをresetしない。成功後、OCへownerとPLAN/COMMIT/ABORT xtを登録する。同じtupleの再設定だけを許し、owner変更・解除はcold再構築までできない。既存contextを再初期化するには予約なし・取消済みと新OC generationが必要。

driverは`OD-START`後だけhealthyとなり、timer/nativeを開始する前のfront raw予約は拒否される。OCはowner0なら従来manual経路を維持する。登録driverの停止・故障・CANCEL後はsticky停止通知を受け、frontの新raw予約を拒否する。health照合はregistryでownerの有効性を先に確認し、cached identityだけを読むpure判定。OD-CANCELは元予約の取消後、controllerへ停止理由`OD-STATE-ERROR`を記録してからregistryを解除する。callback faultではdriverの初発error/CLK/IDをcontrollerにも伝える。controllerに先に記録済みのerrorは上書きしない。

moduleはロード前の検索順・CURRENT・BASEを保存し、正常ロード後に復元する。caller独自vocabularyとHEXのロード試験を行う。

live driverは内部連結registryへ登録する。driver同士の領域重複、同じOC/OBを二つのdriverへ貸すことと、登録中contextの再INITを拒否する。callerは登録中の領域を解放・上書きしてはいけない。pending generationは負値と上限の両方を変更前に拒否する。通常はCANCEL成功時にregistryから外し、失敗時は残す。global reset後の明示放棄には後述のOD-ABANDONを使う。callbackは入力payloadをdereferenceせず、registry内driverの固定4bankアドレスとの一致でownerを見つける。

`OD-START ( driver -- )` はnative CLK0/stamp0をclass2/device0に1件だけ予約する。容量・serial・scheduler順序・pending generation上限を変更前に検査する。payloadはowner、driver/OC/backend identity、kind、pending generation、元CLK、stamp、event ID、state、期待indexを保持する。E-ADD成功後にQUEUEDを公開する。

`OD-CANCEL ( driver -- )` は全予約のidentityとqueue内のID/xt/payload/stamp/class/deviceを確認して自身のeventだけ取り消す。失敗時はbankとqueueを保持してpoison/STOP、元errorとCLK/IDを残す。成功時もSCHED-STOPし、同epoch STARTを拒否する。通常pauseのSTOP/CONTINUEとは異なる。

`OD-IRQ-OBSERVER! ( xt driver -- )` はdriver所有のIRQ edge通知を設定する。observerは`( line chipclock driver -- )`で、OD-INIT後かつscheduler idle時に設定する。通知はbackend OPT IRQのedgeだけを、raw replay/timer deliveryと予約commitの後に渡す。同じlevelの重複通知はない。backend OPTのIRQ observerは引き続き0でなければならず、このowner通知経路とは別である。通知内で例外が出た場合、既commit状態はrollbackせずODのsticky fault/STOP経路に記録する。

`OD-DAC@`、`OD-POISONED?`、`OD-ERROR@`、`OD-ERROR-CLOCK@`、`OD-ERROR-ID@` はpure診断。`OD-NEXT-TIMER@` はtimer停止時−1、`OD-NEXT-NATIVE@` は予約proof付きの元CLKを返す。

## callback接続状況

2765でnative、2766でtimer callbackを接続した。−9329 OD-NOT-CONNECTED-ERRORは互換用の定数定義だけを残し、現callbackには未接続停止経路がない。不整合や予測失敗では元errorとPOPPED bankを保持してpoison/STOPする。direct callbackは全保持で拒否する。source identity故障を実POP後に検出した場合も予約を黙って失わず、元errorとIDを保持して停止する。known-POPPED bankは明示CANCELで解放できるが、source identity不整合の自動修復はしない。

2708の2769でtuple binding/health/STOP連絡まで実装した。OC-FIRE内のPLAN→OB-REPLAY→COMMIT/ABORTと実raw連動は未接続で、後続2770で結合する。host PCMは対象外。timer/native自動配送は接続済み。

2770の2771で`OD-RAW-PREDICT ( operation value address at driver -- timer-at native-at index )`を追加した。live OPTはコピー・実行せず、A/B期限、FM timer register、scale、OPH scratchからraw反映後の最早timerと次native/indexをpureに予測する。class0時刻で処理済みでない期限が残る場合は拒否する。ADDRESSのprescale選択、DATA 39のtimer start/stopとTimer B初回位相、WARMの停止を扱い、現在期限の保持と非timer DATAのno-opも検査する。driver scratchは成功時に消去し、例外時は公開wrapperが清掃して元errorを再送出する。

2769で`/OC`を2848byteへ拡張し、header20CELL/slot先頭160byteとした。OD-INITがtrusted tupleを固定登録し、同tupleだけの再設定を許可する。owner registryとcached OC/OB identity、ACTIVE/poisonを読むprivate pure health checkerはdriver未開始・故障・取消済みをfalseとし、owner0のmanual modeはtrueを保つ。新raw予約前とFIRE時に検査する。OD-CANCEL成功・driver callback faultはOCへsticky STOP/errorを通知し、初発診断を保持する。停止後はOD-STARTを許さず、OCの次raw予約も拒否する。

## 検証

固定Sigma0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）、PowerShellで実行。

```powershell
& .\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-driver-reservations.fs
```

2769のbinding/health/停止境界は、`opn-control.fs` 245、`opn-control-boundaries.fs` 1010、`opn-driver-reservations.fs` 899、`opn-driver-lifecycle.fs` 2379、`opn-driver-delivery.fs` 8615、`opn-driver-boundaries.fs` 1992 checksで各0 failures。計15140 checksをtests/audioとrepository rootの両方から実行し、未知語・再定義warningなし。active/idle/unregistered ownerのpure health、tuple不変・部分tuple拒否、STOP後ADDRESS/DATA/WARM拒否、event/serial/backend/sequence不変を含む。OC-FIREの自動交換・replayの確認は2770に残る。

2771の`opn-driver-raw-plan.fs`は112 checks、0 failures。ADDRESS 45/46/47のscale遷移、Timer A/B開始停止、Timer B初回phase、現期限維持、WARM、別DATA no-op、無効引数と未処理class0期限を確認する。成功予測と拒否時にdriver/backend/queueの全byteおよびevent serial/countが不変で、data stackも空になる。既存OPN回帰6本と合わせた両cwd実行結果はHANDOFFを参照。raw予測のOC-FIRE接続は次段2772で行う。

197 checks、0 failures。624byte、cold、初期native0、全6queue identity、取消、foreign event保持、capacity/serial/order事前失敗、再入、context/backend alias・dirty状態、実POPの未接続停止・source identity故障を確認した。旧実装の早期owner/activepointer検査では実POP後にSTOPも診断も残らないことを旧検査の再現fixtureで確認し、修正後はowner欄0・activepointer−1でも既知bankのIDと元errorを保持して停止することを確認した。activepointerが0へ壊れた場合も固定bankの残存stateから孤立予約を検出し、取消・registry解除を拒否する。範囲外の取消pointerはdereference前に拒否し、診断にも固定bank内の値だけを使う。foreign eventからの偽FIREは全保持で拒否する。実ROM・host音声・独立ymfm比較は未実施。

新規moduleをtest経由で一段深くincludeすると固定Sigmaのinclude深さ上限へ達するため、この試験では先に `opn-control.fs` をロードしてからdriverをロードする。通常buildや固定実行体の制限を変更していない。

上記197項目の担当報告後、メインで実POP serialによる元bankの特定を常に優先するよう補強した。既知の別FREE bankへqueued payloadが壊れた場合も誤ったbankを変更しない。**最終206 checks**をroot/tests両cwdで再実行し、既存OB5436、OC244・境界1010も0 failures、未知ワード・再定義警告なし、最終DEPTH0を確認した。

source identity変更後のCANCELは引き続き拒否されregistryを保持する。2722でglobal queue清掃後の公開OD-ABANDONを追加した。通常の取消と明示放棄は別契約であり、内部OD-UNREGISTERを外部復旧APIとして呼ばない。

実POPはE-POPPEDのxt/payload/serialとSCHED-LASTから認識する。payload IDが壊れた場合は既知bankアドレスを使い、event payload pointerが壊れた場合はregistryの固定bankを旧IDで逆引きする。未知payload pointerは読み取らない。診断IDは実POP serialを保存する。同bankの本物予約がqueue内に残る偽callbackは全保持で拒否する。payload ID−1、queue payload−1を実POPする試験と、OD-FIRE自身を使う偽eventの試験も成功した。

## 2719：2bank予約計画と交換

以下は2707/2708の予測・配送部から使うtrustedな内部予約coreであり、最終driverの自動接続APIではない。

| word | 契約 |
| --- | --- |
| `OD-PLAN ( timer-clk-or-minus1 native-clk native-index od -- )` | 旧予約proofと候補範囲・順序・容量・serial・generationを確認し、別bankへ候補を用意 |
| `OD-COMMIT ( od -- )` | 実queueと候補を再検査し、旧取消→新追加→active pointer切替 |
| `OD-ABORT ( od -- )` | 未公開state3・ID0の候補だけを清掃、旧予約を保持 |

header17/18CELLが候補pointer、19が計画flags（bit0 timer変更、bit1 native変更、bit2計画あり）、20がexact追加数。/OD624とpayload12CELLは維持する。stateはFREE0、QUEUED1、取消確認済み/POPPED診断2、未公開候補3。timer停止の候補pointerは0となる。

候補CLK/indexは、将来のphase scratch/scalar予測側が計算して渡す。coreはOPT/FMをclockせず、raw予測・prescale等の位相法則を独自に再実装しない。indexはuint32範囲を検査し、timerはindex0のみ。nativeのCLKが同じでもindexが異なれば交換する。変更なしのkindはevent ID・bank・pending generationを維持する。

旧予約は全identity/実E recordを確認する。header active pointerで見つからない非FREE bankや、FREE bankを参照する未確認のOD eventも拒否し、取消確認前のbank再利用を防ぐ。候補を用意する前の新しい範囲・capacity・serial・order拒否は旧予約と全borrowed byteを保持する。一方、ACTIVE source/既存proofの故障はdriverをpoison/STOPし、元errorを診断へ残す。

必要容量は `E-COUNT - 確認済み取消数 + 新規追加数`。serialは取消で戻らないため、exact追加k（0..2）について `E-LAST-SERIAL <= TIME-MAX-k` を検査する。k0ならserial MAXでも成功する。pending generationも変更するkindだけ+1し、負値とoverflowを事前拒否する。

順序基準はSCHED-LAST-AT/CLASS/DEVICEであり、SCHED-NOWより前というだけでは拒否しない。late callbackではNOW100000ns、LAST raw18028nsの後にnative72CLK=18028ns class2を予約できる。PLAN/COMMIT/ABORTはCPU非実行・OD guard非再入を要求するが、正規SCHED callbackやOC guard=1から使える。OD-SOURCEは既存OC-SOURCE-CHECKを使い、OC-MUTABLEは呼ばない。START/CANCELの公開lifetime入口は引き続きidle必須。

PLAN/COMMITはSCHED-READYも確認する。not-readyへ変わったCOMMITでは旧取消前に停止し、候補と旧予約を残す。ABORTは予約を追加しないためnot-readyでも未公開候補だけを清掃できる。

COMMITはsource/全旧予約/候補のidentity・pending generation・元CLK/stamp・order・net容量・exact serialを再確認する。全取消が成功するまで旧bankを再利用せず、全新E-ADDが成功するまでactive pointerを切り替えない。途中失敗で旧新bank・候補・IDを消さず、poison/STOPし、guardを清掃する。後続エラーで初発errorを置き換えない。外部OD-PLANの予約交換対象はQUEUED旧bankに限る。2765で正規OD-FIRE内だけのknown-POPPED後継予約を追加した。

PLANが残っている状態のCANCELは変更前にOD-STATE-ERRORで拒否する。callerが明示OD-ABORTした後でCANCELする。ABORTは同kindの固定bank・未公開state3・ID0・非activeを先に確認し、公開済みeventを消すcleanupとしては使わない。予期しない途中追加失敗でcandidateがQUEUEDになった場合、勝手にFREEにせず診断用に保持する。source破損やglobal reset後のregistry解放には、後述のOD-ABANDONを使用する。

## 2719の検証

最終846 checks、0 failures。専用試験は旧bankの全byte不変、両kindのbank交互再利用、kind各1event、CLK72→18028ns/CLK73→18279nsの独立期待値、同CLK/index差の交換、k0 serial MAX・k1/k2 exact上限、net容量127→128成功/128→129拒否、全127foreign payloadの独立照合、COMMITまでのqueue変更再検査、candidate owner破損、実旧ID取消後のproof失敗とmetadata保持、late callback/SCHED内/OCguard1、timerの未接続停止を検証する。

front FM/OPN/OPT/OPH/OTB、OC、OBの全byteを計画・交換前後で比較し、予約coreが音源状態を変更しないことを確認する。巨大CLKとgeneration/serial境界は値注入の人工試験であり、自然時間まで実行した結果ではない。実clock更新・原本ymfm結合・host音声は引き続き未実施。
専用846 checksをroot/tests両cwdで再実行し、全て終了コード0・0 failures、未知ワード/再定義警告なし。既存OB5436、OC244、OC境界1010も成功。git diff --checkは指摘なし。

独立レビューで、COMMITの変更なしkindがpointer一致のみを再確認し、保持予約の順序を再検査しない欠落を修正した。旧コードではnative0保持のPLAN後にLAST-AT=1へ進めたCOMMITが終了コード0相当で成功することを、再現出力 0 で確認した。修正後は保持予約にもstamp/class/deviceのSCHED-ORDER-CHECKを行い、過去occurrence・同時刻class/device逆行では候補・旧queueを保持してpoison/STOPする。timerのみ変更してnativeを保持する場合も対象。LAST raw0 class1→保持native0 class2は合法で、NOW100000より前でも新eventを追加せず保持する。最終905 checksを両cwdで再実行し0 failuresを確認した。

## 2722：global reset後のowner-side放棄

`OD-ABANDON ( od -- )` は通常取消を成功扱いにするAPIではない。SCHED-IDLE（CPU/SCHED非実行）、正しいself marker、OD guard非busy、registry登録、**SCHED-STOP済みまたはSCHED-NOTREADY**、**全E-COUNT=0**を全て変更前に確認する。自eventに限らずforeign eventが1件でも残ると拒否する。global reset成功後はREADY/非STOPへ戻るため、明示STOPしてから実行する。global reset失敗のNOTREADY状態でも実行でき、終了時はSTOPとなる。

OC/OB/source pointerを一切dereferenceせず、driver自身の固定4bank・OPH scratch・plan fields・active pointerを清掃してregistryを解除し、READY0/POISONとする。壊れたactive/candidate pointerや未知IDを辿らず、E-CANCELも呼ばない。初発ERRORが非0ならPOISON bitにかかわらず元error/CLK/IDを保持する。初発errorがなければ−9325 OD-ABANDONED、CLK−1/ID0という専用診断を記録し、取消成功や配送完了のIDを創作しない。unregistered状態への繰返しABANDONは変更前に拒否する。

旧OC/OB/frontの内容、他controllerの保存IDやready状態は修復しない。registryの他driverを解除せず、list unlinkに必要な前driverのLINKだけを更新する。旧sourceの生存・再初期化・破棄はmachine側が各ownerの契約に従って調整する。全queue空だけで他controllerまで復旧したという意味ではない。

放棄後は旧driver領域を破棄できる。同じ領域を再利用する場合、既存OD-INITのcold条件と新OC generation/backend identityを引き続き要求する。GENとcached identityは放棄時に保持し、同source identityでのSTARTや再INITを再開経路にしない。新cold epochでOC/OB/frontをそれぞれ明示再構築してからOD-INIT/STARTする。sourceが壊れたままでも使える診断は、driver自身だけを読むOD-ERROR@/ERROR-CLOCK@/ERROR-ID@/POISONED?に限る。OD-DAC@やNEXT getterは旧sourceへアクセスするため、その状態では呼ばない。

専用試験 `tests/audio/opn-driver-lifecycle.fs` は2280 checks、0 failures。reset成功/initializer失敗NOTREADY、STOP/queue空/guard/self/registry条件、全固定bank/scratch清掃、known-POPPED・未知ID・plan/candidate放棄、sourceとactive/candidate pointer−1を辿らない解除、初発error保持、全borrowed byte不変、foreign eventの拒否、foreign registry保持、新cold epoch再構築と旧ID非再利用を検証する。試験のglobal resetとsource再構築は人工fixtureであり、実GUIやhost音声の再起動を確認した結果ではない。

メインも2280 checksをroot/tests両cwd、予約905/OB5436/OC244/境界1010を再実行して0 failures、未知語・再定義警告なしを確認した。独立レビューでも事前検査・固定領域のみの清掃・診断保持・registry解放の整合を確認した。

## 2765：実POP後のnative配送

header21CELLをprivateなPOP bank能力として使用し、22CELLは後続OC接点用に留保する。/OD624を維持する。正規OD-FIREはregistryと実E-POPPED/serial/class/device/queue消失を確認した後だけOD guardを保持し、旧bankをSTATE2としてprivate pipelineへ渡す。public OD-PLAN/COMMITはguard中へ再入できず、外部からPOPPED bankを使えない。

nativeの元CLKまでdriver専用OPH scratchをBEFOREして期待INDEXを照合する。現在のbackend INDEXを直接比較しない。たとえばnative0後のbackend INDEXは1だが、native72直前の期待INDEXは18である。scratch SAMPLE後にNEXT-NATIVEと次の期待INDEXを予測し、全旧proof・容量・serial・generation・範囲・順序をbackend処理前に検査する。old timer pointerはrange/実予約proof確認後にだけ参照し、OPTの将来期限と一致することを確認する。期限<=native元CLKが未処理ならtimer配送を飛ばして計数せず拒否する。

実POP済み旧bankは取消数へ数えず、E-CANCELも呼ばない。新たに取り消すQUEUED bankだけをnet容量へ算入する。実POP証明の済んだbankの反対側へ候補を作り、OB-NATIVE-STEPを元CLKで一度呼ぶ。実後phaseと予測scratchの全bodyを比較し、成功時だけ後継予約をCOMMITする。backendがFMをclockする本体を再実装せず、既存FM-CHIP-STEP/CLOCK→DAC→CAPTUREを使う。

成功・失敗の両方でguard/POP能力/scratchを清掃する。副作用前の予測失敗ではbackend全byteを保持する。実FMの途中例外ではOB-DIVERGEDと既commit phase/元errorを保持し、driverもpoison/STOP、元CLKと実POP IDを保存する。未公開候補を勝手にFREEにせず、再配送・自動再試行しない。復旧はmachineの全queue清掃とOD-ABANDONを含む明示cold再構築による。

専用 `tests/audio/opn-driver-delivery.fs` は8066 checks、0 failures。128回の実native配送を独立direct FM-CHIP-STEPの整数DACと全FM byteで照合し、native0/72以降の期待INDEX・CLK→ns floor・1kind1件・held DACを確認した。満杯queueでは実POPが空けた1枠で後継を予約し、全127foreign payloadを独立照合した。serial/phase ticks/pending generation上限拒否でbackend不変、timer pointer−1のproof拒否、FM途中例外のphase commit保持・初発error保持・guard清掃も検証する。late NOW100000nsから6件の実native POPを進め、元CLK360まで一度ずつ処理し、次CLK432を保持することも確認した。

旧予約試験の「native未接続停止」fixtureは後継serial枯渇に置き換えた。実POP済みbankを保持して停止し、backend不変・明示取消/放棄できるという受け入れの意味は維持する。2765時点のtimer未接続試験は、2766でOPT期限不一致のPROOF停止へ置き換えた。timer/scalar reloadは2766で接続し、全prescale/wrap等の総合境界は2767で確認し、OC自動交換は2708に残る。実ROM・host音声・独立ymfm oracle比較は未実施。

メインでdelivery8066/予約905/lifecycle2280をroot/tests両cwd、OB5436/OC244/境界1010/OPH29017をrootから再実行し全て0 failures、未知語・再定義警告なし。独立レビューでも正規POP能力、処理前検査、native一回実行、実phase照合、失敗時の初発診断とguard/scratch清掃を確認した。全prescaleとuint32 wrapの総合受け入れは2767に残す。

## 2766：timer配送と副作用のないreload予測

実timer POPのprivate guard内で、最初に全旧予約proofを確認する。cached pointerやheaderのtimer/native pointerは範囲・identity・実event証明前にdereferenceしない。OPTの最早期限とpayload元CLKが一致し、OB-TIME-CHECKが未処理nativeを飛ばさないことを確認する。

A/Bの現在期限をscalarとして読み、期限が元CLKと等しいtimerだけをA→B順でOT-A/B-CLOCKSとOT-DEADLINEによりreload予測する。TimerBのreloadではfirst=falseとし、最初の位相減算を再適用しない。OPTをコピーしてADVANCE/WRITE/WARM等を実行する予測は一切行わない。次最早期限は元CLKより後でなければ拒否する。

OPH scratchはBEFORE(元CLK)だけを実行し、sampleを消費しない。次native CLK/indexが現在のimmutable native予約と一致することを確認する。元CLKと次nativeが同じ場合も未消費のまま維持する。全ns/range/order/serial/generation/net容量検査と候補作成を終えてからOB-ADVANCE-TOを一度呼び、実A/B両期限と予測値、実phase全bodyとscratchが一致した後だけ予約をCOMMITする。

A/B同期限は1件のclass0 eventで既存OPTがA→B両方を処理する。status/内部IRQ/CSMをcommitするがFMをclockせず、同CLKのnativeはclass2で後に実行する。GPIO/OPT IRQ observer非0やbusy componentを許可する契約変更はない。OD所有のIRQ edge通知はcommit後に別APIから行う。予測で防げるrange/serial等の失敗はexpiry前に拒否し、backend全byteを保持する。試験のために禁止observerを導入し、存在しないpartial observer経路を作ることはしない。

専用delivery試験は8723 checks、0 failures。offgrid TimerAの73→145、phase INDEX19/next-grid76、held DACとCSMの保持→native144で消費を検証した。TimerBは初回1081（ticks1の位相減算）→reload2233（完全1152周期）を独立期待値で確認。A/B同時1152は次両期限2304・status3・IRQ1・native ticks16/CSM未消費をclass1 probeから確認し、その後native1152が17回目として一度だけ進む。新owner通知はoffgrid CLK73で確定後に1回だけ発火し、observer例外では-7777とCLK73・timer statusのcommit済み状態を保持する。

class1 probeは人工backend rawを適用し、trusted予約coreで明示交換するfixtureであり、未実装のOC driver hookを使った試験ではない。自動OC raw交換は2708に残る。serial/generation枯渇、期限不一致、禁止observer、busy、native保存ID欠落/範囲外pointerの実POP負例では、backend全byte不変・元error/CLK/ID保持・STOPとguard/scratch清掃を確認した。全prescale/wrapと結合境界は2767で追加した。自然時間での長時間運転は別途残る。

メインでもdelivery8615/予約905/lifecycle2280をroot/tests両cwd、OB5436/OC244/境界1010/OPH29017/OPT249/OTB1701をrootから再実行し、全て0 failures・未知語/再定義警告なしを確認した。独立レビューでもscalar予測、同CLKの未消費native、実期限/phase一致と失敗診断の整合を確認した。

## 2767：prescale・wrap・配送順と故障境界

新規 `tests/audio/opn-driver-boundaries.fs` は1992 checks、0 failures。scale6/3/2の実native cadenceを独立した72/36/24 CLK表とdirect FM-CHIP-STEP全byte/DACで照合する。9組のscale遷移ではraw class1が同CLKの旧nativeを取り消す場合と、そのまま保持して一度だけclockする場合を確認した。scale3選択のaddress46はscale6時だけ作用する既存OPN契約に従い、scale2→3は45→46の選択列を使う。46単独ではscale2を保持し、予約ID/serialも増やさない試験を含む。

uint32 INDEX4294967292とphase ticks100をCLK0へ注入したfixtureでは、末尾nativeの次は全scaleでCLK16のwrap index0となる。次の通常nativeはscale6/3/2でCLK88/52/40。期待値はOPH-NEXT-NATIVEの戻り値から生成せず、既知整数を使用する。これは数十億stepを自然実行した結果でも、その時点の実FM音色履歴を再現した結果でもない。

late NOW100000nsでも、同CLK72でclass0 timer→class1人工raw→class2 nativeのstatus/CSM/ticksを順に観測し、その後のnative catch-upも一度ずつ進むことを確認した。class1は人工backend rawとtrusted coreの明示予約交換であり、OC自動hookではない。非0のDACに到達後のSTOPではbackend/driver/queue/両CPUとstep/event数を保持し、CONTINUEで保持nativeを一度だけ配送する。

同CLKのtimerが最後のserialを使用して成功した後、nativeの後継serial/generation予測が失敗するfixtureでは、成功済みstatus/reload/CSM/phase/held DACを巻き戻さず、nativeをclockせず元error/CLK/実native IDを保持してSTOPする。STOP後の再RUNと明示CANCELでもprefixは保持する。満杯queueでtimerとnativeが各々の実POP枠を再利用し、全126foreign payloadを独立表で保持することも確認した。

foreign xtからの偽FIREと、timer処理後に挿入した偽OD-FIREは、本物native予約を保持して拒否する。一方、前からqueueにある別IDのOD-FIREが自bankを参照している場合、先行する本物timerの全旧proof監査がsource破損として停止する。これらを同じ正常状態として扱わない。

### 発見修正：CANCEL時の追加queue参照

旧コードでは、上記の別ID OD-FIREを残してproof停止した後にCANCELすると、保存IDだけを取り消し、別callbackを残してbankをFREE・registry解除していた。再現時の `E-COUNT @ . DRIVER OD-REGISTERED? .` は **`1 0`** だった。取消済みとみなせないcallbackが残るため、予約coreのqueue参照監査をhelperへ分離し、CANCELも全取消前に自固定bankを参照するOD-FIRE全recordを確認するよう修正した。異なるID/xt/payload/stamp/class/deviceの参照はPROOF/STOPとし、bank/registry/queueを保持する。callerが自分の偽eventを明示取消した後は正規CANCELできる。通常のPOPPED診断清掃は引き続き可能。

CANCEL失敗診断もnative bank0固定から、固定4bank内の安全な診断選択へ変更した。bank交替後の旧診断は **ID0/CLK0** となることを再現し、修正後は生きているnative bank1の実ID/CLK72を保持することを確認した。未知header pointerを診断取得のためにdereferenceしない。既存初発errorがあればその診断を維持する。

OC driver接続、独立ymfm原本とのdriver統合比較、host PCM、実ROM、実機音声・3OS GUI、自然時間の長時間運転はこの結合試験の対象外。

メインで新規boundaries1992とdelivery8615/予約905/lifecycle2280をroot/tests両cwd、OB5436/OC244/境界1010/OPH29017/OPT249/OTB1701をrootから再検証し、全て0 failures・未知語/再定義警告なし。root全10本は計51449 checks。独立レビューでも全取消前のqueue監査、POPPED清掃の維持、安全な診断取得と新境界の整合を確認した。

## OC raw後の自動予約交換（2772）

OC-FIREはCOMMITTED slotとbackendを検証した後、driver所有時にraw OBR recordで`OD-FIRE-PLAN`を呼び、候補予約を用意してから`OB-REPLAY`を実行する。成功した場合だけ`OD-COMMIT`し、slotを解放する。owner0は従来のmanual replay経路を通る。recordのOB pointerからOD-REGISTRYを照合してdriverを特定し、記録をbackend検証してからscalar予測とtrusted planを行う。

OB-REPLAYが失敗した場合は`OD-ABORT`を呼び、ABORT側の例外は抑えて最初のOB errorを再送する。OC-FIREはAPPLYING slotをFAULTにし、controllerをpoison/STOPする。`tests/audio/opn-driver-raw-replay.fs`で実OTBのADDRESS45→ADDRESS39→DATA1、timer/native後継、時刻順序拒否、queue容量拒否、停止driver拒否を検証する。失敗注入ではrawからOD候補を計画した後、replay hookでbackendのaddressを変更し、元のOB-DIVERGED-ERROR、未更新sequence、ABORT済み候補の解放を確認する。

2772関連の音声8試験は合計15,333 checks、0 failures。実ROM、host音声、実機音声はこの検証に含まない。

## 2709：prescale・WARM・例外境界

2709の受け入れでは `opn-driver-boundaries.fs`、`opn-driver-delivery.fs`、`opn-driver-reservations.fs`、`opn-driver-raw-plan.fs`、`opn-driver-raw-replay.fs` を固定Sigma 0.15.3でPowerShellから実行した。tests/audio cwdで合計11,699 checks、全5本が0 failures。未知ワード・再定義warningも出なかった。

boundary試験はprescale 6/3/2それぞれ32段を進め、各段のDACとFM全byteを独立したFM部品の直接clock結果と照合する。3×3のprescale遷移、CLK72/36/24の独立期待値、uint32 index wrap、Timer Aの同CLK CSMとclass0 timer→class1 raw→class2 native順、timer成功後のnative失敗prefix、満杯queue、held DACのSTOP/CONTINUEも確認する。wrapはindex値の注入であり、43億段を自然に実行した試験ではない。

raw plan試験はADDRESS45/46/47、WARM、Timer A/Bの開始・停止とB初回phaseを検査し、予測がbackend/driver/queue/serialを変更しないこと、無効引数や未処理期限で全状態を保持して拒否することを確認する。raw replay試験は実OTBのADDRESS45→ADDRESS39→DATA1をOC-FIRE経由で再生し、後継timer/native予約、順序・容量拒否、replay失敗時の元error保持と候補ABORTを確認する。

同一CLKでtimer・人工raw event・nativeを観測する順序試験はschedulerのraw callbackからbackend journalを再生する境界試験であり、OTBの実ポート書込みをその同一callbackで行う結合までは確認していない。実OTB結合は別のraw replay試験で確認した。実ROM、host PCM、実機音声、自然時間での長時間運転、独立ymfm原本との全体比較は未実施で、後者は2665の範囲。
