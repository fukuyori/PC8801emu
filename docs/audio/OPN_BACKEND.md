# OPN backend owner / immutable replay（2662・2705）

`src/audio/opn-backend.fs` は独立MITのruntime glue。caller-owned領域にFM/OPN/OPT/OPHを埋め込み、ADDRESS/DATA/WARMの人工recordを一度ずつ再生する。native FM更新は手動APIで明示し、未処理の更新を飛ばす呼出しを拒否する。[接続設計](OPN_BACKEND_DESIGN.md)のうちbackend context/replay/core stepの実装であり、scheduler予約・front journal hook・MAIN/PIC・host PCMは含まない。

## 領域と初期化

`PC88-OPN-BACKEND` vocabulary。callerは `/OB` bytesの有効でCELL整列した領域を確保し、**初回は全byteを0にして** `epoch generation ob OB-INIT` を呼ぶ。Sigmaの8byte CELLでは `/OB`=2408byte。

| offset | 内容 |
| --- | --- |
| 0..11 CELL | self mark、epoch、generation、最後の成功sequence、NOW、held DAC、guard、DIVERGED、元error、error CLK、error sequence、予約CELL |
| 96 | `/FM`=2024byteの専用FM |
| 2120 | `/OPN`=104byteの専用bus |
| 2224 | `/OPT`=88byteの専用timer |
| 2312 | `/OPH`=48byteの専用phase |
| 2360 | `/OPH`=48byteの内部WORK phase |

OPN/OPTは埋込みFMへbindし、外部front contextと共有しない。coldではphase/ticks/sequence/NOW/held DACは0、scale6、両timer停止、GPIOとIRQ observerは0。constructorはOPTを介してFMをresetし、OPNとOPHもcold初期化する。

再INITではguard中を拒否し、新しい `(epoch,generation)` を辞書順で前回より大きくする。epochを増やす場合はgenerationを0へ戻せる。同じidentityのままsequenceを0へ戻し、stale recordを再受理しない。値は非負signed64で、wrapを行わない。再INITによる外側scheduler/journalの取消しは2663以降のcontrollerの責任である。

埋込みself pointerを含むため、contextのbyte copyで動作中ownerを複製・移動しない。front FMの丸ごとcopyも禁止。診断getterが返すpointerは読み取り用であり、稼働中に原component mutable APIやraw cellを直接変更しない。fixtureの注入だけは試験用と明記する。

## Replay record

`/OB-RECORD`=9CELL=72byte。callerが次のfieldを用意し、OB-REPLAYの間は内容を変更しない。recordとOB全領域の重複を事前拒否する。OB自身はrecordへ書き込まない。

| offset定数 | 内容 |
| --- | --- |
| `OBR>EPOCH` / `OBR>GENERATION` | backend初期化identity |
| `OBR>SEQUENCE` | 最後の成功sequence+1。初回1 |
| `OBR>OPERATION` | `OB-ADDRESS`=1、`OB-DATA`=2、`OB-WARM`=3 |
| `OBR>VALUE` | 正規化済みbyte0..255。WARMは0 |
| `OBR>ADDRESS` | DATAの選択address0..255。それ以外は0 |
| `OBR>CLOCK` | 元chip CLK。MAINと同率3993600Hz |
| `OBR>STAMP` | `CLK MAIN-HZ T>NS` に一致するfloor ns |
| `OBR>OWNER` | OB自身のpointer。将来の外側journal controller ownerとは別 |

元CLKをnsから逆算しない。CLK72のstamp18028nsから逆floorすると71になるが、replayでは72を使う。元CLK→nsがsigned64範囲を超えるrecordは変更前に拒否する。

このleafのrecordにはscheduler ID/slot state/pending generationは含めない。2663の外側immutable journal payloadに持たせ、外側でstaleをfilterする。filterされずOBへ到達したowner/epoch/generation/sequence/addressの不整合は入力列破損としてDIVERGEDにする。

## API

| API | 契約 |
| --- | --- |
| `OB-INIT ( epoch generation ob -- )` | 新cold identityで埋込み全stateを初期化 |
| `OB-REPLAY ( record ob -- )` | 一件のADDRESS/DATA/WARMを再生。正常時だけsequenceを進める |
| `OB-ADVANCE-TO ( at ob -- )` | timer期限と非native gridだけを進める。native==atは未消費、native<atは拒否。held DAC/sequence不変 |
| `OB-NATIVE-STEP ( at ob -- signed16 )` | 次native点だけを1回進め、DAC後の値を保持して返す |
| `OB-DAC@ ( ob -- signed16 )` | 現held DAC。時間/FMを進めない |
| `OB-NOW@ / OB-EPOCH@ / OB-GENERATION@ / OB-SEQUENCE@` | `( ob -- value )`、成功済み境界の診断 |
| `OB-DIVERGED? / OB-ERROR@ / OB-ERROR-CLOCK@ / OB-ERROR-SEQUENCE@` | `( ob -- value )`、fault後も読み取り可 |
| `OB-FM@ / OB-OPN@ / OB-TIMER@ / OB-PHASE@` | `( ob -- pointer )`、埋込み領域の読み取り用診断 |

表にないOB-PLAN/OB-ADVANCE/OB-PROTECT等は内部helperであり、guardやWORKの事前条件を外部から迂回して呼ばない。2705で追加したpublic OB-ADVANCE-TOはこれらを検証・guard下で呼ぶwrapperであり、内部OB-ADVANCEを無保護に公開API化したものではない。

全mutable呼出しでGPIO入力/出力4callbackとOPT IRQ observerが0であること、FM pointer/scaleの整合を確認する。backendでGPIO入力を再取得せず、GPIO output observerやPIC通知を再実行しない。read/statusの時刻付きAPIは提供せず、診断はpure getterまたは読み取り専用fieldを使う。

## rawとnative更新の境界

raw@Tの前に `NEXT-NATIVE < T` がある場合は−9162で変更前拒否する。callerが先にそのnative点をOB-NATIVE-STEPで処理する。NEXT-NATIVE==Tならrawを先に適用でき、その後同時刻sampleを処理する。同じTのrawは呼出し順に複数回適用できる。

OPH-BEFOREで飛ばす区間はnative点を含まないことを先に確認する。高速計数でFMをclock済みとみなさず、巨大なnative loopもこのmodule内では実行しない。既にsample@Tを処理した後のraw@T、同じnativeの二重処理、指定した次native以外のstep、時刻逆行を拒否する。

raw/advance/stepでWORK phaseを作り、OPH-BEFOREと、stepの場合はOPH-SAMPLEまで事前計算する。次grid+4/ticks overflowも実component変更前に拒否する。WORKは成功・失敗どちらでも全byteを0へ清掃する。

実行順は次のとおり。

1. OPTで期限<=Tを処理し、OPN statusを同期する。A/B同期限は既存OPTのA先。
2. OPT成功後にWORK phaseのself mark以外を実OPHへcommitする。
3. rawならrecordを適用する。timer0x24..27はOPT-WRITEがadvance→FM-WRITE→modeを一度だけ所有し、それ以外はOPNのraw commit部分を使う。ADDRESSはscaleも同期する。WARMはOPTによるFM resetとOPN bus-only resetで二重resetを避ける。
4. native stepならFM-CHIP-STEPを一度だけ呼び、CLOCK→DAC→CAPTUREを完了する。held DACを更新する。
5. 成功NOWと、rawならsequenceをcommitする。

TimerA@T→mode exit@T→sample@Tでは、旧modeの期限で立ったCSM liveをmode exitで捨てず、sampleのprepareで消費する。標準scale6のraw@72-before-sampleはticks1、sample72後はticks2。TimerBの初回補正へこの明示ticksを渡す。

held DACはnative更新まで保持し、raw/getterは変更しない。warmはphase/index/ticks/scaleとFMのEG counter/prepare countに加え、直前のheld DACを保持する。固定ymfmの `ym2203::reset` はm_last_fmをclearせず、constructorだけがclearすることを原本で確認した。次のnativeではreset後FMから新しいDACが得られる。

## エラー、guard、DIVERGED

| code | 意味 |
| --- | --- |
| −9160 `OB-STATE-ERROR` | null/self、埋込みpointer/scale、非0 GPIO/IRQ observer等の整合不正 |
| −9161 `OB-ARGUMENT-ERROR` | record null/領域重複、op/value/address/stamp、constructor identity不正 |
| −9162 `OB-ORDER-ERROR` | 未処理native、raw-after-sample、非次点step、時刻逆行 |
| −9163 `OB-DIVERGED-ERROR` | 入力列のidentity/sequence/selected-address不整合、既DIVERGEDへのmutation |
| −9164 `OB-REENTRY-ERROR` | guard中のmutation/再INIT |

構造/時刻/phase予測の事前不正では実stateを変更せず、DIVERGEDを立てない。TIME-RANGE-ERRORなど下位部品の事前範囲エラーは元codeで伝える。入力列のowner/epoch/generation/sequence/DATA selected-address不一致は、raw変更前でもDIVERGED/error/CLK/sequenceだけを記録して停止する。

実component変更開始後のthrowは、元errorをそのまま保存・伝播し、DIVERGEDをstickyにする。guardを解除し、WORKを清掃する。例えばOPTで一回目のexpiryが完了し次reloadがoverflowした場合、そのstatus/CSM/期限/NOWを保持し、失敗expiryを未消費のまま残す。OPN statusは完了OPT状態へ同期する。実OPHの予測値はtimer成功前にはcommitしない。

phase commit後のFMエラーなら進んだphaseを巻き戻さない。成功NOW/sequenceは旧値のことがあり、各source NOWとerror診断を合わせて読む。getterはcontext不変で、fault後も使える。失敗slotの取消し/保持は将来controllerの責任である。

自動retry、warmによる自動修復、frontからのstate copyは行わない。新しいidentityで明示cold再INITし、外側controller/queueも合わせて再構築する。単なるfront/backendの時刻差をDIVERGEDと判定しない。

## 検証結果と限界

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-backend.fs
```

固定Sigma0.15.3、実行版SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。2662時点の試験は **5071 checks, 0 failures**。2705追加後の結果は次節に記録する。

- cold/2owner分離、record不変、GPIO/IRQ無し、SSG raw latch、prescaleとwarm保持。
- 12operator・SSG-EG有効patchで1024native tickをdirect FM-CHIP-STEPとDAC・全FM byte状態で照合。これは既存Forth部品の接続回帰であり、独立原本oracleではない。
- normalとCH3 mode40/80/C0の4slot FNUM、normal KEY保持、TimerA CSMとmode離脱の同時刻順。
- raw@72とTimerB初回位相、全3prescaleの手動step、native以外だけのfastskip。
- 非zero held DACのwarm保持、次nativeでのreset後出力、pure getterによる全context不変。
- null/領域/op/byte/stamp/identity/sequence/address/時刻/再入の拒否、stickyと非stickyの区別、cold世代更新。
- 次grid overflowの変更前全context保持。FM sequence errorのpartial phase commit、timer reload overflowの先行expiry/CSM保持とguard/WORK cleanup。

最後のoverflow/sequence試験は内部fieldを明示注入した人工fault fixtureであり、自然時間でそこまでnative出力を走らせた結果ではない。

既存回帰はfm-chip3007、fm-channel80、fm-ssgeg93、fm-csm118、fm-prepare297、opn-phase29017、opn-timer249、opn-timed-bus685項目が成功した。原本ymfmは `7c14828549bcfc0fde5347aa32518eb25386d68b` の既存component実装を参照する。

このtaskでは独立C++原本とのbackend統合波形比較を実施していない（2665）。自動native/期限予約は2664、immutable queue/front hookは2663、MAIN/PICは2632、SSG発音/host PCMは2359。実機・実音声・Linux/macOS動作も未検証。

## 2705：public timer-only advance

`OB-ADVANCE-TO ( at ob -- )` はMUTABLE/TIME/WORKの事前検査を通してから、OPT期限<=atを処理し、成功後に非native gridのOPH計画とOPN/OB NOWをcommitする。/OB=2408byteと全既存APIを維持する。新error codeや外部callbackを追加しない。

NEXT-NATIVE<atはFMをclockせずに計数だけ飛ばす危険があるため変更前拒否する。NEXT-NATIVE==atは未消費で許し、`ADVANCE-TO(T) → raw@T → NATIVE-STEP(T)` と進められる。同じADVANCE-TO(T)の繰返しもsample未処理なら許す。sample@T後の同Tへのadvance/rawは拒否する。

held DAC、raw sequence、native FM tickを増やさない。timer期限のCSM live/status/IRQは既存OPTの意味どおり変わるので、timer eventがあっても全FM byteが不変とは扱わない。phase/EG clockとDACの計算は次の明示native stepだけで行う。入力clockは整数であり、17/73のような4clock grid外も扱う。

追加した365項目を含め、固定Sigma0.15.3で **5436 checks, 0 failures**。

- advance0でnative0を未消費に保ち、native0後のadvance17で全NOW17/index5/next-grid20/ticks1、audible held DACと全native FM state/sequenceの不変を確認。同Traw後、advance72→native72でticks1→2になる。
- A/Bを同時刻1152に設定し、advanceでstatus3/IRQ1・両reload2304・CSM liveをcommitし、mode exitのraw後にnative1152でCSMを消費する。
- Aをoffgrid1で開始しdeadline73/reload145とする。native72後のadvance73では非zero DACを保持し、CSM liveを次native144まで保持する。
- native<T、負時刻、sample後同T、guard再入、GPIO/IRQ observer非0、次nativeのsigned64 overflowを変更前に拒否。2つのbackendが混在しないことも確認する。
- 人工的な大時刻timer fixtureでは、最初のexpiry/status/CSMを保持した後に2回目reloadがoverflowする。元error/失敗CLK/未消費期限、DIVERGED、OPN status同期、未commitのOPH計画、held/sequence不変、guard/WORK清掃を検査する。

大時刻試験は明示field注入であり、自然時間で巨大数のnative stepを実行した結果ではない。今回も独立C++原本との新API統合比較や自動timer/native予約は未実施。manual OC経路を維持し、driverの自動予約は2706〜2709、原本統合は2665へ分離する。

2705の回帰はOC244、journal境界1010、OTB1701、OPT249、OPH29017項目が成功した。新合計5436項目を2回再実行して同じ成功を確認した。
