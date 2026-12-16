# OPN front timedbus（2630）

`src/audio/opn-timed-bus.fs` はfront側のOPN bus、TimerA/B、MAX native位相providerを接続する独立MIT glue。CPUのI/O markerまでtimer/status/BUSY/位相を進める。front timerのIRQ observerは必ず0で、PICやschedulerへ通知しない。backend journalと本体IRQへの接続は2631/2632で行う。

front FM contextはraw register・共有latch・通常KEY/CSM shadowの保持用で、operator/EGをclockしない。**front FMをPCM生成へ使ったりbackendへ丸ごとcopyしたりしない。** 例えばphaseのnative countが進んでもfrontのoperator phaseは0のまま、CSM shadowは未消費で残り得る。実音声側の進行は後続の独立backendの責任。

## BindingとAPI

`PC88-OPN-TIMED-BUS` vocabulary。callerは別領域のFM、OPN、OPT、OPHを用意する。coldの順は `fm timer OPT-INIT` → `fm opn OPN-INIT` → `phase OPH-INIT` → `opn timer phase bus OTB-INIT`。GPIOはbind前の原OPN setter、またはbind後のOTB setterで設定できる。

`/OTB`=192byte（固定Sigmaの8byte CELL、2674で拡張）。先頭6CELLのself mark/OPN pointer/timer pointer/phase pointer/guard/generation、journal hook/metadata12CELL、非公開WORK phase48byteを持つ。WORKはpublic呼出終了時に常に0へ清掃する。2630の旧96byte領域は使用せず、新しい/OTBでcallerが再確保する。raw保存状態の旧配置との互換は対象外。/OPN=104byteは変更しない。

| API | 意味 |
| --- | --- |
| `OTB-INIT ( opn timer phase bus -- )` | 既存componentを借用しbind。componentをcold resetしない。新bus世代0、再bindは世代+1 |
| `OTB-ADDRESS! ( value now bus -- )` | 期限/旧scale位相を先に進め、addressとprescaleを反映。valueは8bit正規化 |
| `OTB-DATA! ( value now bus -- )` | 現addressへwrite。timer0x24..27はOPT-WRITEへ一度だけ委譲 |
| `OTB-STATUS@ ( now bus -- byte )` | nowまでのsticky timer flagsとBUSYを返す |
| `OTB-DATA@ ( now bus -- byte )` | nowまでsourceを進めてSSG/GPIOまたは既存FM readback0を読む |
| `OTB-WARM-RESET ( now bus -- )` | 先行期限を処理し、timer/FM warm resetとbus-only SSG/status clear。address/prescale/BUSY/callback/phaseを保持 |
| `OTB-ADVANCE ( now bus -- )` | sourceを進めOPN NOWもnowへcommit。GPIO callbackは呼ばない |
| `OTB-INPUTS! / OTB-OUTPUTS! ( port-a-xt port-b-xt bus -- )` | component整合と再入guardを検査し、既存callback setterへ委譲。時計・registerを進めずcallbackも実行しない |
| `OTB-JOURNAL! ( owner reserve-xt publish-xt abort-xt bus -- )` | journal内部接点を登録。[予約/公開/取消契約](OPN_JOURNAL_HOOKS.md)。初期状態は未設定 |
| `OTB-OPN@ / OTB-TIMER@ / OTB-PHASE@ / OTB-GENERATION@` | `( bus -- value )`、pure診断getter |

実OPH contextは必須で、elapsed/dividerや無操作providerへのfallbackはない。OPNとOPTは同じFMを借用し、各context/bus/FM領域は非重複。全3scaleが一致し、bind時NOWが一致し、provider ticks>=timerのlast ticksを要求する。sample処理済みの同時刻はbindしない。front timer observerが非0、timer guard active等の不整合も拒否する。

**bind中は原OPN/OPT/OPHのmutable API・raw cell・内部partsを直接操作しない。** 設定変更はOTB setter、I/O/時刻はOTB経由に限定する。純粋getterの診断は許可するが、原OPN-STATUS@/DATA@もNOWを更新するためOTBを迂回して使わない。out-of-band変更の意味論を保証せず、すべての改変を検出できるという主張もしない。cold machine resetは全componentを整え直してから再bindし、後続journalが世代を更新する。

## 入力clockとns

runtime APIのnowは3993600Hzの**入力chip clock整数**。標準MAINも同率なので、将来のMAIN glueはCYCLESをそのまま渡す。front APIでnsへの往復変換をしない。

2631でns queueへ載せる際は既存 `T>NS` のfloorを使い、payloadに元chipclockを保持する。72clockはfloorで18028nsだが、そのnsを安全horizonとしてfloor逆変換すると71clock、ceil逆変換なら72となる。したがってqueue stampからfloorで元markerを再生成してはいけない。safe horizonと既知event markerの復元は別の処理で、後者は元payloadを使う。

phaseはgrid点strictly < nowを処理し、sample@nowはまだ含まない。timer期限<=nowはbusより先。address prescale変更も、旧scaleでの期限/過去sample計数を終えてから行う。sample後の同時刻へ戻る操作や、OPN NOWだけを見てsource NOWを巻き戻す呼出しは拒否する。

## commitと例外

通常処理は次の順序。

1. bus/component/時刻を検査。DATAはBUSY期限も先にpreflight。
2. providerをWORKへcopyし、WORK上でBEFORE(now)をpreflight。
3. 実OPTをnowまで進め、statusをOPNへ同期。
4. OPT成功後にWORKの位相を実OPHへcommit。
5. address/data/read/warmを行い、必要なBUSY/NOW/statusをcommit。
6. GPIO output observerを呼ぶ。

DATA0x24..27はOPT-WRITEがadvance→FM-WRITE→timer-modeを所有する。先に原OPN-DATA!やFM-WRITEへ渡さない。他のSSG/FM writeは分離したOPN-DATA-APPLYを呼び、BUSY/NOWをfinishしてからGPIO outputを通知する。warmはOPT-WARM-RESETでFMもresetし、その後OPN-BUS-WARM-RESETでbusだけをclearするためFMを二重resetしない。

- 基本引数、BUSY overflow、WORK phase preflight失敗なら実componentは変更しない。
- timer advance途中のreload overflowでは既に完了したexpiry/status/CSM shadowを保持する。失敗expiryは未消費、実OPHの予測値は未commit。OPN statusは完了OPT状態へ同期し、bus NOWは未更新。
- GPIO input throwなら先行OPT/OPH進行とstatusを保持し、bus NOWは旧値。GPIO output throwならlatch/FM、BUSY、NOWまでcommit済み。
- 失敗後も各source NOWのmaxを守る。bus NOWが古くても、既に進んだtimer/providerより過去へ再アクセスしてはいけない。

全I/O/WARM/ADVANCEをbus guard下でCATCHし、元errorを保ってguardとWORKを清掃する。GPIO callbackから同じbusの変更/I/O/再bind/再設定は-9151で変更前拒否、pure getterは可。callback stackは原busと同じくinput `( now opn -- byte )`、output `( value now opn -- )`。外部作用はrollbackできない。自動retry/resetはせず、callerが状態を調べ、callback修復やsource再初期化・再bindを明示的に行う。命令途中resumeの安全性をこのmoduleから保証しない。

新errorは-9150（bus/binding不整合）、-9151（再入）。2674で-9152（journal poison）、-9153（hook登録不正/owner排他）、-9154（reserve返値契約違反）を追加した。componentの-9011、-9103、-9141/-9142、-8840等は由来を保って伝播する。ポインタが有効な割当領域であることはcallerの責任。

## 原OPN APIの保全

`opn-io.fs` は公開APIと `/OPN`=104byteを維持し、内部にOPN-DATA-DEADLINE/APPLY/FINISH、OPN-BUS-WARM-RESETを分離した。内部partsは検証済み引数を前提とし、単独で外部から呼ばない。bind中の直接呼出しは禁止。従来のuntimed OPN-DATA!は同じpartsを元の順で使い、latch/BUSY/NOW後のGPIO callback契約も保つ。

`MAIN-OPN-TIMED-ATTACH ( bus -- )` は、OC journal ownerが設定済みのfront busをMAIN44/45へ登録する。以降の実CPU I/O markerはMAIN CPU cyclesから取得し、OUT44/45はOTB journalへ予約・公開、IN44/45はOTB経由で時刻を進めて読む。直接接続の`MAIN-OPN-ATTACH ( opn -- )`も残る。両接続は同時に使わない。

実CPU OUT試験では、OUT44がCLK7でfront addressを選び、scheduler配送後にbackendへreplayされること、OUT45がCLK18でdataをbackend FMへ反映することを確認した。driverはhealthyのまま、5 checks成功。既存bus1701、MAIN864、memory bank37 checksも成功。

## 実行結果

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/opn-timed-bus.fs
python scripts/check-opn-timed-bus.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。単体 **685 checks, 0 failures**。status/BUSY境界、TimerBの72clock/count1、oldmodeでのCSM期限処理後mode0反映、値変更時の旧period reload、scale変更、GPIO正常/throw、全public再入とsetter再設定拒否、warm、binding/alias/provider必須、世代overflow、time/ns丸め、timer部分失敗後とprovider先行fixtureの過去marker拒否を検査した。

検証専用 `tests/audio/reference/timed-bus.cpp` はactual ym2203を使い、timer deadlineと4clock sampleを古い順に進める。timerとsample同時刻ならtimer先、sampleはI/O時刻未満だけ生成する。MODE0..255×3scale=768case、GPIO方向全256値を通し、**26881行×32=860192整数exact**。C++/Forthとも2回一致し、11種類の状態変造を拒否した。

32値は連番/clock/返値、status+BUSY、address、scale、BUSY期限、両timer期限、内部chip IRQ線、sample index、累積FM ticks、timer raw36..39、SSG raw16値。native FM countは実generateから取得し、elapsedから推定しない。front FMのEG/CSM消費状態はnative operatorと比較せず、GPIO callback内のcommit/例外方針は人工単体試験で確認する。public save_restoreのcache invalidationもあるため、この採取器はPCM比較ではない。

canonical SHA256は `3f2b43cc39437c6b288db3891285cae2e600b29cb04cd8d09cd8bbbae966f7bb`。`.work/opn-timed-bus/result.json` に固定ymfm SHA、実compiler/command、Sigma版/hash、全入力source/生成物hashと未実施範囲を記録する。Zig0.17.1/C++14 O2、標準Pythonのみ。原本10fileはsnapshot verifyし、変更しない。生成物は同じ.work配下だけに置く。

backend journal/PIC、MAIN実接続、PCM/実機/Linux/macOSは未検証で、今回のfront単独の成功として記録する。

## 2674：journal hook追加

ADDRESS/DATA/WARMだけに、phase予測→reserve→先行timer→RAW_STARTED→raw commit→publish→PUBLISHED→GPIOの内部接点を追加した。STATUS/DATA read/ADVANCEにraw journalを作らない。予約の通常拒否では実componentを進めず、hookの予期しないthrowや公開後のGPIOthrowは元errorと予約metadataを保持してpoisonにする。hook未設定時のGPIOthrowは従来契約を維持する。詳細とcallback stackは [OPN_JOURNAL_HOOKS.md](OPN_JOURNAL_HOOKS.md)。

固定Sigma0.15.3の単体は、2630由来685項目を保持した上で **1701 checks, 0 failures**。hook未設定の原本比較は再実行し、上記 **26881行/860192整数exact、2回再現、11負例** とcanonical hashが同一だった。比較器の/OTB確保はsymbolicなので変更不要。これはhook接続そのものをnative ymfmと比較した結果ではなく、旧bus意味論の回帰である。

/OTBを使う既存source/test/scriptを検索し、呼出側は全てsymbolic確保であることを確認した。固定値96の単体期待と本書の現行sizeを更新した。controllerのslot予約/E配送は2675/2676、backend driverは2664、PICは2632であり、このhookだけでは予約イベントは生成しない。
