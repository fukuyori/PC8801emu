# 標準PC80S31のμPD765A command frontend

2437の調査と実装記録。`src/fdc.fs`に2634のcommand metadata、2635のcaller context・収集・Specify・result drain、2636のMSR・backend接続を実装した。実chip reset/IRQ、seek、media transfer等の実処理は後続へ分ける。対象は固定MAMEの標準PC80S31とNEC μPD765A。未実装の処理を成功statusで置き換えない。

## 参照元と機種境界

- NEC発行の[μPD765A/μPD765B datasheet](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/UPD765_Datasheet_OCRed.pdf)。Table2/3/4、印刷5-7、5-11〜5-18をPDF画像でも確認した。メーカー資料のscan/OCR版であり、OCRの列ずれは表画像と照合した。表・図・説明文を転載せず、識別値と状態関係を独自表に整理する。
- 同じくNEC発行の[μPD765A/7265 scan](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/upd765A.pdf)、印刷6-22〜6-24（PDF20〜22頁）のSIS、Specify、invalid説明も画像で確認した。A/B資料と異なる節番号の資料として区別する。
- MAME `922fe7634458e210f17941c021cf597fa391323e`、[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)の標準device、[upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp)の`check_command` / `start_command` / `execute_command` / `msr_r` / `fifo_r` / `fifo_w`、[upd765.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.h)のbit定義。前者はAngelo Salese / Olivier Galibert、765本体はOlivier Galibert、いずれもBSD-3-Clause。

標準deviceはSUB Z80=4MHz、FDC入力=8MHz、250000bit/s、300rpm、物理drive2台。PC80S31K/VAの8KiB ROM、2DD/2HD、F0 vector、F4 mode、PC/AT DOR/DSR/CCR、CONFIGURE/DUMPREG/LOCK等の拡張は混ぜない。FDC chipのunit fieldは2bitで0〜3のまま保持し、boardの未接続unit2/3を0/1へaliasしない。

8MHzはchip clock、250kbpsは採用media data rateで別の量。8MHzだから自動的に500kbpsへ変えない。300rpmのindex間隔は200msだが、回転・data deadlineの実動作は後続で接続する。MAMEにもclock配置確認TODOがあり、これらは参照実装に合わせたprofileで、実機測定値ではない。

NEC資料はBの最終byte overrun/DRQ解除/clock同期の差を明記する。VERSION応答はA=80H、B=90H。今回はAなので10H系をinvalid80Hとして扱う固定MAME decoder案と整合する。Bや後発super-I/Oの機能を「765共通」として加えない。

## command表

Wはopcodeを含むcommand総byte数、Rは直接result数。`U`はunit/head byte、`CHRN`は4byte、`S`はSRT/HUT byte、`L`はHLT/ND byte。`R7`はST0/ST1/ST2/CHRN。表のmaskは`(opcode AND mask)=値`。上位可変bitはMT=80H、MF=40H、SK=20H。

| command | 値 | NEC表のmask | MAME採用案mask | W / 後続parameter | R | 実行内容の担当 |
| --- | --- | --- | --- | --- | --- | --- |
| Read Diagnostic / Read Track | 02 | 9F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | media後続 |
| Specify | 03 | FF | FF | 3 / S, L | 0 | frontendで実設定を保存 |
| Sense Drive Status | 04 | FF | FF | 2 / U | 1 ST3 | drive signal後続 |
| Write Data | 05 | 3F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | 2441単一sector |
| Read Data | 06 | 1F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | 2440単一sector |
| Recalibrate | 07 | FF | FF | 2 / U | 0 | 2439＋SIS/IRQ |
| Sense Interrupt Status | 08 | FF | FF | 1 | 1〜2 ST0[, PCN] | 2438/2439 |
| Write Deleted Data | 09 | 3F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | write後続 |
| Read ID | 0A | BF | 1F | 2 / U | 7 | media後続 |
| Read Deleted Data | 0C | 1F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | media後続 |
| Write ID / Format Track | 0D | BF | 1F | 6 / U, N, SC, GPL, D | 7 | format後続 |
| Seek | 0F | FF | FF | 3 / U, NCN | 0 | 2439＋SIS/IRQ |
| Scan Equal | 11 | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Scan Low or Equal | 19 | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Scan High or Equal | 1D | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Invalid（VERSION含むA未対応opcode） | その他 | — | 上の識別に不一致 | 1 | 1、80H | frontend |

固定command03/04/07/08/0Fはbyte完全一致で、上位bitを付けてもそのcommandにはしない。それ以外のMAME識別はlow5bitなので、NEC表が固定0にしているreserved上位bitも受ける。初版はメインの承認に基づきこのMAME aliasを採用した。一次表のstrict maskと同じであるとはしない。

NEC mask列はA/B Table4のbit欄の比較値。Read Diagnosticには同表でSKが描かれる一方、A/7265のRead Track機能説明（印刷6-20）はskip不可とする。この相違をopcode受付maskで実行機能の保証へ変換しない。Read Track実行時のflag扱いはmedia実装時にあらためて確認する。

Seek/Recalibrateのresult0は「完了statusを即返す」という意味ではない。非同期動作と後のSIS resultへ分かれる。NEC Table4とA/7265 Figure4は通常のseek/recalibrate IRQ→SISにST0/PCNの2byteを示す。一方、固定MAME `execute_command`のSISはpending reasonありならST0/PCN、全unitにreasonがなければ80Hだけの1byteになる。MIN/MAX=1/2はこの**条件付きのMAME採用範囲**を表し、一次表の通常resultを1byteへ変更したものではない。現在は`FDC-SEEK-BIND`がコマンドを非同期状態として受け付け、明示的な`FDC-SEEK-COMPLETE!`がPCN/busyを更新してIRQ reasonを登録する。完了timerからの自動呼出しは未接続で、実ROM/実driveのSIS受入は未検証。

## 実装済みmetadata（2634）

`PC88-FDC` vocabularyの独自Forth/MIT API。command値・長さ・maskという事実を独立tableとして構成し、MAMEのcode/commentの転載・逐語移植はしていない。MAME自体の著作権・ライセンスは上記の通りで、今後codeを流用する場合はBSD全文・変更記録を残す。

ID0=`FDC-CMD-INVALID`、ID1〜15は表の有効command順。`FDC-COMMAND-COUNT`は有効15件で、invalidを含むmetadataのID範囲は0〜15。opcodeそのものとIDを混同しない。

| API | スタック・契約 |
| --- | --- |
| `FDC-DECODE` | `( opcode -- id )`、low8へ正規化して採用maskで識別 |
| `FDC-OPCODE` | `( id -- byte )`、canonical opcode。invalid ID0は診断値0 |
| `FDC-DECODE-MASK` / `FDC-NEC-MASK` | `( id -- mask )`、採用maskと一次A/B表mask。invalidの0は非適用表示で、all-match規則として使わない |
| `FDC-COMMAND-BYTES` | `( id -- n )`、opcodeを含む総W |
| `FDC-RESULT-MIN` / `FDC-RESULT-MAX` | `( id -- n )`、直接resultの条件付き範囲 |
| `FDC-COMMAND-NAME` | `( id -- addr length )`、dictionary内の固定ASCII名 |
| `FDC-INVALID-RESULT` | 80Hというprotocol定数。まだresult処理を実行する機能ではない |

byte入力の正規化に対し、metadata IDは正規化せず、−1/16等を−9200でtable参照前に拒否する。raw table/row helperは内部用でcallerが書き換えない。IRQ、drive/media動作はまだない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/fdc-commands.fs
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`で392 checks、0 failures。実装maskを再計算しない独立256byte ID oracle、全metadata/name、reserved上位alias、fixed command上位拒否、A Version invalid80分類、byte正規化、全getterの不正IDを検査した。リポジトリ直下と`tests`から実行した。

## command収集とresult drain（2635）

callerが`/FDC` bytesを確保し、`FDC-INIT`する。固定Sigmaの8byte cellで74cells=592bytes。0〜15cellはphase/position/Specify等、16cellからcommand用16bytes（最大9）、18cellからresult用16bytes（最大7）、20cellから16command handler用cellを予約する。40cell以降はunitごとのcylinder/seek target/start PCN/head/generation、60cell以降は4unit分のD88参照とREAD/WRITE DATAの転送状態/result bufferを保持する。転送direction cellのbit 0はdirection、bit 1はTC input level。67cellはbyte+TC atomic操作の一時flag。32bit pointer配置を前提にした構造ではなく、領域の寿命・非重複はcallerの責任とする。

| API | スタック・現段階の契約 |
| --- | --- |
| `FDC-INIT` | `( fdc -- )`、全592bytesをcold構築。Specifyも0。IRQ/drive resetを実施したとの意味ではない |
| `FDC-FRONTEND-RESET` | `( fdc -- )`、collector/result/READ-WRITE transfer scratchを診断用に清掃。Specify・予約backend binding・drive metadataと外部TC input levelを保持 |
| `FDC-PHASE@` | `( fdc -- phase )`、COMMAND=0、EXECUTION=1、RESULT=2 |
| `FDC-COMMAND-ID@` | `( fdc -- id )`、現在のcollector/EXEC/resultに対応するID |
| `FDC-COMMAND@` | `( fdc -- addr length )`、受理済みraw opcode/parameterの診断view。flagsも保持し、callerが書き換えない |
| `FDC-BACKEND-PENDING?` | `( fdc -- flag )`、全byteが揃い、EXEC入口で実backendを待っている状態 |
| `FDC-SPECIFY-RAW@` | `( fdc -- word )`、Specifyの後続2byteを上位/下位へ並べたraw16bit |
| `FDC-SPECIFY@` | `( fdc -- srt hut hlt nd )`、encoded nibble/7bit/1bit。まだms換算timerを動かさない |
| `FDC-DATA!` | `( byte fdc -- )`、commandを必要数まで収集。Specify設定、invalid80だけを内部実処理 |
| `FDC-DATA@` | `( fdc -- byte )`、resultを1byte消費。command readの採用動作は下記 |
| `FDC-TC!` | `( high fdc -- )`、TC input levelを設定。0→highの立上りで現在のREAD/WRITE sectorを終了する限定model |
| `FDC-TC-HIGH?` | `( fdc -- flag )`、最後に設定されたTC input level |
| `FDC-DATA-TC@` | `( fdc -- byte )`、要求中のREAD byteを返してからTC立上りを処理。TC high保持中は通常readのみ |
| `FDC-DATA-TC!` | `( byte fdc -- )`、要求中のWRITE byteを記録してからTC立上りを処理。TC high保持中は通常writeのみ |
| `FDC-PUBLISH-RESULT` | `( addr length fdc -- )`、明示backend用copy API。EXEC限定、source非null、length1〜7かつcommand metadataのMIN/MAX内のみ |
| `FDC-RESULT-REMAINING` | `( fdc -- count )`、未読result数。getterは消費しない |

Specifyは最後のparameterでraw設定をcommitし、resultなしでCOMMANDへ戻る。partial設定は公開値を変えない。invalid opcodeは実80Hを1byte resultに置く。他の有効commandはfull raw bytesを保持してEXEC入口へ移り、2636の実行handlerを呼ぶ。handlerがEXECに留まって戻った場合はまだ実行中であり、DATA!が戻ったことをcommand実行完了と扱わない。

PUBLISHはresult sourceをcontext内へcopyするので、callerがsource bufferを再利用しても未読byteは変わらない。SISの人工resultはlength1または2、通常readは7、ST3は1に制限する。Specifyは内部で終了し、Seek/Recalibrate等の直接result0に対して正の長さをpublishしてはならない。length0もこのAPIでは受けず、no-result backend完了には`FDC-COMMAND-DONE`を使う。SISのpending理由をこのmoduleが創作してresultを生成することはない。

result DATA readは1byteを返して位置を進め、最後のbyteでcollectorを空のCOMMANDへ戻す。result中writeは無視し、未読buffer/位置を保持する。これは固定MAME `fifo_w`のRESULT時の採用方針で、IRQの副作用は未実装である。

command待受でのDATA readはFF。収集中なら固定MAME `fifo_r`の`command_pos`あり→`fifo_w(FF)`に合わせ、**FFを実parameterとして1byte追加した上で**FFを返す。そのreadがSpecifyを完成したり、9byte commandをEXECへ進めたりし得る。これは方向違反をthrowする独自仕様とせず、原本の採用箇所を明示した互換動作。後続IRQ clear作用まで完成したとはしない。

null/不正markerは−9201、phase違反は−9202、publishの不正source/size/metadata長は−9200。publishはphase・長さをcopy前に検査し、失敗でcontext全bytesを保持する。raw offsetsと内部helperは診断用で、callerがphase/position/markerを書き換えて契約を迂回しない。FRONTEND-RESETは実チップのRESET線/IRQ/seek取消しを表さず、実chip resetは2438で別に定義する。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/fdc-frontend.fs
```

固定Sigma0.15.3で3278 checksが成功。全256 opcodeの収集途中/完了、raw parameter/flag保持、Specifyのpartial/commit/reset、invalid80、人工backend dataだけの1/2/7byte drainとsource copy、result write無視、partial command readのFF注入、全context不変のpublish負例、2context分離・guardを検証した。2636では全収集試験へ明示的な人工wait handlerを付け、requestなしEXECのFF/ignoreへ更新した。リポジトリ直下と`tests`から実行した。これらの人工resultは実media/SIS/seekが動作した証拠ではない。

`FDC-DATA-TC@`と`FDC-DATA-TC!`はEXECUTIONかつ対応方向のtransfer request中だけ呼べる。byte callbackがthrowした場合は一時flagを消して元の例外を返す。TC lowならbyte転送後にTCをhighへ立て、通常の`FDC-TC!`と同じ結果処理を行う。既にhighなら新しいedgeは作らず、byteだけを処理する。通常のDATA APIと後続`FDC-TC!`の2呼出しを置き換えるAPIであり、F8 board portへの結線ではない。

## MSRとphase

MSRはread-only。標準SUB FA=MSR、FB=data read/write。F8 TC/motorのboard接続は未実装で、FA writeへPC/ATのDSRを追加しない。TC inputの単体APIは`FDC-TC!`。bitはRQM80、DIO40、EXM20、CB10、drive busy0F。EXMは資料でいうnon-DMA execution表示で、SpecifyのND bitそのものをそのまま常時MSRへ出すのではない。

固定MAMEに合わせた実装phase表（drive busyは別途OR）：

| 状態 | MSRの基本値・条件 |
| --- | --- |
| command待受、収集byteなし | 80 |
| commandの残parameter待ち | 90 |
| execution、byte転送中でない | 10 |
| non-DMA execution、転送active・read方向、未要求 | 70 |
| non-DMA execution、転送active・write方向、未要求 | 30 |
| non-DMA read byte要求 | F0 |
| non-DMA write byte要求 | B0 |
| result読出し待ち | D0 |

根本条件はCB=execution中、EXM=`ND AND transfer-active`、RQM=`internal byte request`、DIOはread方向のactive non-DMA転送または要求中、resultではRQM/DIO/CBが1。DMA経路とDACKは後続で、ND=0にしただけでCPU PIO転送可能とはしない。drive busyはseek/recalibrateと未読完了理由の状態であり、selected unitやCBから自動生成しない。

MSR readはcommand/result位置を進めない。result data readは1byteだけ進め、最後の読出しでcommand待受へ戻る。最終byte以外で勝手に次commandを受理しない。Specifyは3byte収集後に設定を保存してcommand待受へ戻り、resultを作らない。

固定MAMEの不正方向アクセスには独自挙動がある。command待受のdata readはFF、partial commandならFFをparameterとして収集し得る。result中writeは無視される。execution中はbyte requestがある場合だけ転送し、要求なしreadはFF、writeは無視。さらにdata registerアクセスはIRQへ影響し、SIS途中のbusy解除や未読理由の再assertもある。reset/IRQとseek完了→SISは2438/2439で既存hookへ接続した。timer、実SUB port、media backendは別範囲で、frontend段階のIRQ0を完成実装として扱わない。

一次資料のRQM波形を、今回のphase-only coreでµs単位まで再現するとはしない。固定MAMEのcommand/resultは同期的にreadyを返す。ホスト待ち時間記述だけを根拠に独自の固定RQM low timerを加えない。bitcell・byte deadline・overrunは後続media/timer設計で決める。

## MSR・backend接続（2636）

| API | スタック・実装した契約 |
| --- | --- |
| `FDC-MSR@` | `( fdc -- byte )`、上記phase/ND/転送flag/drive maskから合成。位置・状態を消費しない |
| `FDC-HANDLER!` | `( xt id fdc -- )`、実行handler `( fdc -- )`。ID0のinvalidとID2のSpecifyはbuiltinなので変更拒否。xt0は未接続 |
| `FDC-HANDLER@` | `( id fdc -- xt )`、handlerの診断getter |
| `FDC-COMMAND-DONE` | `( fdc -- )`、EXECかつ直接result0のcommandだけを空のCOMMANDへ戻す。resultが必要なcommandには使えない |
| `FDC-TRANSFER-HANDLERS!` | `( read-xt write-xt fdc -- )`、byte callback `( fdc -- byte )` / `( byte fdc -- )`。0は未接続 |
| `FDC-TRANSFER!` | `( direction active request fdc -- )`、EXECだけでbackend flagを更新。direction0=host→FDC、1=FDC→host。active/requestはForth flagを0/1へ正規化 |
| `FDC-DRIVE-BUSY!` | `( bits fdc -- )`、backendが四unitのbusy bit0〜3を明示設定。0〜15だけ受理 |

有効なcommandの完全収集後にhandlerを1回呼ぶ。xtがなければ−9203で止め、全command bytesとIDを保持したEXECのままにする。invalid80や正常resultへ偽装せず、partial入力へ巻き戻して最終parameterだけを再試行する動作もしない。未接続commandのEXEC中DATA read/writeも−9203。handler追加後の再試験はfresh resetから行う。

実行handlerが接続済みなら、requestなしEXEC readはFF、writeは無視する。requestありは該当read/write callbackを呼び、0なら−9203。固定MAME `fifo_r` / `fifo_w`はrequest時にDIOで別途方向拒否していないため、当方もDIOと逆のCPUアクセスを新しいphase errorにせず、供給された該当callbackへ渡す。実際のbackendは正しいdirection/requestを設定する。byte readの戻りとwriteの入力はlow8へ正規化する。

backendは自分でbyte requestを解除・再設定する。coreが自動的に次byteを要求したり、media dataを補充したりはしない。PUBLISH/DONEはterminal転送flagを清掃するが、drive busyを勝手に変えない。ND=0のMSR flag組合せを検査したことを、DMA/DACK転送実装の証拠にもしない。

全command/byte callbackに同context guardを付ける。callback中のDATA read/write・INIT・FRONTEND-RESET・command handler変更は−9204。INITは既存magicが有効なcontextならerase前にguardを検査し、初期化で迂回できない。MSR等のreadonly getterと別context操作は可能。backend用のPUBLISH/TRANSFER/TRANSFER-HANDLERS/DONE/DRIVE-BUSYはcallbackからも使える。

callbackがthrowすると元errorを伝え、guardを必ず解除する。callbackが既にpublishしたresult、DONE後のCOMMAND、設定したdrive busy、外部write side effectは保持する。失敗したpublish自身はcopy/phase変更前に拒否し、それより前の別backend更新までrollbackしない。失敗後に自動的にhandlerを再実行せず、機器の再同期・fresh resetはcallerが行う。明示fault latchや実chip reset/IRQ動作を追加したわけではない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/fdc-msr.fs
```

固定Sigma0.15.3で802 checks、0 failures。独立16値のexecution表×drive mask全16値、command空/partial/result、TRUE flag正規化、callback転送・wrong direction・requestなし・missing backendを確認。PUBLISH後throw→RESULT保持、DONE後throw→COMMAND/busy保持、byte callbackのcommit保持、invalid publishの局所原子性、全callback guard cleanup、同context再入拒否・別context許可も検査した。metadata392＋frontend3278と計4472 checksで、repository直下と`tests`から実行した。

CPU port/glue、ns時刻でのseek完了timer、TC/motorのboard接続、その他のwrite/format commandと残りのmedia commandは今回の範囲外。reset IRQ、4unit reason、seek/PCN、SIS完了、D88 READ/WRITE DATAの同track複数sector、byte+TC atomic APIは人工データで統合した。人工試験を実機ROM・物理drive動作の確認とは扱わない。

## 30分以内の子タスク案

全表＋phase/data register＋backend境界を一括にすると30分を超えるため、メインが以下へ分割した。

1. **2634 参照表・decoder metadata**：実装と392 checks済み。disk/ROMは使わない。
2. **2635 context・収集・result drain**：実装と3278 checks済み。未実装valid commandはEXEC pendingのまま保持し、false successを作らない。
3. **2636 MSR・実行handler境界**：実装と802 checks済み。MSR組合せ、実行xt、人工byte backend、未接続/throw/不正publish・状態保持を確認。

採用maskとphase/backend契約はメイン承認済み。reset/IRQは2438、seek/recalibrateとSIS完了は2439、READ DATAは2440・2813、WRITE DATAは2441・2813、TC signal/modelは2442-2811・2813・2817で人工D88へ接続した。FDC 17本+D88 4本の関連21試験は固定Sigma 0.15.3で667615 checks、全件0 failures。自動seek timer、READ TRACK、MT/SK/deleted-mark、track/headを跨ぐEOT、MFM bitcell・density適合、TCのboard接続、実ROM/disk転送は未検証。

## READ DATA（2440、2813）

`src/fdc-read.fs`の`FDC-READ-BIND ( core -- )`でREAD DATA handlerとread callbackを登録し、`FDC-READ-MOUNT! ( d88-context unit core -- )`で検証済みD88 contextを借用登録する。D88 image/contextはcaller所有で、mount中は生存させ構造を変更しない。1コアの4unitそれぞれに個別のcontextを保持できる。

実装は`current PCN * 2 + head`のtrack内で完全CHRNを検索する。成功時はD88に保存された実byte長・順序で転送し、最後のdata byteを読んだ後に7byteのST0/ST1/ST2/C/H/R/N resultへ移る。未装着はST0=48H、ST1/ST2=0。sectorのないtrackはST0=40H、ST1=05H、ST2=0、track内のCHRN不在はST0=40H、ST1=04H、ST2=0として要求CHRNを返す。MFM bitは受け入れるが、D88 byte viewではbitcell encodingやdensity適合を検査しない。

同一track・同一sideならEOTまで複数sectorを続け、D88に保存された各sectorの実byte長で転送する。EOTのRを通常完了した場合、固定MAMEに合わせST0=$40、ST1=$80（EN）で終了する。次のRがD88にない場合、READは要求された最初の1byteに$FFを返してST0=$40、ST1=$04（ND）のresultへ移る。MT、SK、deleted mark、track/headを跨ぐ転送は未対応。`FDC-TC!`の立上りでは、受領済byteを保ち残りのhost出力を止め、現在sectorの完了をAPI内で畳み込んでresultへ移る。TC完了のR7は、現在RがEOT未満ならR+1、EOTならC+1/R=1とする。物理mediaの時間経過・CRC確認は表現しない。READ TRACKは別command/state machineとして未実装。

TC仕様はNEC資料のREAD/WRITE DATA説明とTable 2、および固定[MAME `upd765.cpp`](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp)の`tc_w`/`read_sector_continue`/`write_data_continue`を参照する。D88 backendにはmedia時間やCRCがないため、sector終端処理は`FDC-TC!`内で即時に畳み込む限定modelである。

`FDC-DATA-TC@`は要求中のREAD byteを返した後、TC lineがlowの場合に立上りを処理する。これにより最後のDATA byteとTCが同時に来た場合も、data byteを返しつつTC結果へ移れる。TC high保持中は通常readとなり、新しいedgeを起こさない。

固定Sigma 0.15.3の`tests/disk/fdc-read.fs`は1055 checks、0 failures。関連21本はrepository rootと`tests/disk`両cwdで実行し、合計667615 checks、全件0 failures。人工fixtureはCHRN検索、転送順、異長複数sector、EOT、次sector不在、7byte result、未装着、unit独立、MFM flagを受けたbyte-level read、未検証D88のmount拒否、範囲外command、TC high held/no-edge/low rearm、TC前/途中/最終byteとR7/EOT境界を確認する。

## WRITE DATA（2441、2813）

`src/fdc-write.fs`の`FDC-WRITE-BIND ( core -- )`でWRITE DATA handlerとhost-to-FDC callbackを登録し、`FDC-WRITE-MOUNT! ( d88-context unit core -- )`で検証済みD88 contextを借用登録する。mount mapと転送領域はREAD DATAと共有する。D88 image/contextはcaller所有で、mount中は生存させる。受領した各byteをsector dataへ順に書き、最後のbyteを受け取った後に7byteのST0/ST1/ST2/C/H/R/N resultへ移る。転送途中で中断した場合の巻戻しは行わず、受領済みbyteはimageに残る。

D88ヘッダbyte 0x1Aのbit 4（0x10）をwrite-protectとして扱う。参照した[DOSBox-X D88 header定義](https://dosbox-x.com/doxygen/html/bios__disk_8cpp_source.html)もこのbyteを`Write Protect bit:4`と記述する。保護時は転送前にST0=40H|unit/head、ST1=02H（NW）、ST2=0で失敗resultを返す。人工fixtureでは0x10で保護、bit 4以外の0x08では書込み可を確認した。未装着はST0=48H|unit/head、ST1/ST2=0。track内のCHRN不在はST1=04H（ND）、sectorのないtrackはST1=05H（MA|ND）とし、要求CHRNを返す。

同一track・同一sideならEOTまで複数sectorを書き、各sectorの実byte長で次へ進む。通常EOT完了はST0=$40、ST1=$80（EN）。次のRがD88にない場合は、次sector向けの入力byteを消費してST0=$40、ST1=$04（ND）のresultへ移る。MT/SK、deleted markおよびstatus異常sector、track/headを跨ぐ転送は未対応。`FDC-TC!`の立上り時は既受領prefixを保持し、現在sectorの未受領tailだけを0で埋めてresultへ移る。TC時のR7は、現在RがEOT未満ならR+1、EOTならC+1/R=1。これは固定MAMEのCHRN規則に合わせたbyte-level modelで、data field/CRC/GAPの時間処理を表現しない。MFM flagは受け付けるが、D88 byte viewではbitcellやdensity適合を検査しない。F8 TC/motorとのboard接続、format、timerによるbyte request、実ROM/diskでの書込みは未検証。

`FDC-DATA-TC!`は要求中のWRITE byteを記録した後、TC lineがlowの場合に立上りを処理する。byte記録が先なので最終DATA byteをmediaへ書いた上でTC結果へ進み、残りtailがあるときだけ0で埋める。TC high保持中は通常writeとなり、新しいedgeを起こさない。

固定Sigma 0.15.3の`tests/disk/fdc-write.fs`は1310 checks、0 failures。関連21本の合計667615 checksをrepository rootと`tests/disk`の両cwdで実行し、全件0 failures。人工fixtureは通常書込み後のimage byte順・保持、異長複数sector、EOT、次sector不在、protect応答と未変更データ、unmounted/CHRN不一致、unit独立、途中reset後の受信済みbyte保持、異常status sector、unsupported入力、TC前/途中/最終byte、実chip reset中のREAD/WRITE中断、reset後のTC held-levelを確認する。
