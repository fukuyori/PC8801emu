# FDC Sense・FIFO IRQ副作用の採用仕様

2658の根拠と採用API・例外契約、2659のSIS core、2671のSDS、2672の時刻付きFIFO wrapper、2673の結合境界検証の記録。`src/fdc-sense.fs`はSIS/SDS handler、owner bindingとFIFO wrapperを実装した。既存[reset/IRQ](FDC_RESET_IRQ.md)の標準UPD765A profileを継続する。SEEK/RECALIBRATEの状態・完了IRQ/SIS経路は#2439で人工backendへ接続済み。タイマー、drive/media、SUB port接続は未実装。

## 出典と採用範囲

| 資料 | 確認箇所 |
| --- | --- |
| NEC [μPD765A/7265 datasheet](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/upd765A.pdf) | 印刷6-22〜6-24、SISのIRQ理由、Table9、SDS、Invalid |
| NEC [μPD765A/μPD765B datasheet](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/UPD765_Datasheet_OCRed.pdf) | 印刷5-12のST3、5-17のSense命令形式 |
| MAME `922fe7634458e210f17941c021cf597fa391323e` [upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp) | `fifo_r/w` L654〜747、`execute_command` SIS/SDS L1594〜1647、`get_st3` L1759〜1775、`check_irq` L2701〜2708 |
| 同版 [upd765.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.h) | ST0/ST3定数、`clr_drive_busy()` L365 |

NEC原文・図は転載しない。MAMEはBSD-3-Clause、copyright Olivier Galibert。今回の文書と独自API案は事実の整理であり、実装時も独自ForthはMITとし、MAMEコードを移植する場合は別途BSD表示全文を保持する。

一次資料では、byte転送・データ命令終了はデータaccessでIRQを解除し、seek/recalibrate終了・READY変化はSISで理由を識別する。複数理由の細かい保持・再通知は、MAME自身が資料間の差をコメントしている部分である。以下は固定MAME profileを採用し、すべてを実chip測定済みと主張しない。

## SIS: 理由消費と結果

SIS opcode08Hはparameterなし。実行handlerはunit0→3の順でfilledを探す。

| 状態 | result | 消費 |
| --- | --- | --- |
| pendingなし | 80Hの1byte | PCNや架空の成功理由を作らない |
| pendingあり | 選択unitのST0、現在のPCNの2byte | 選択unitのfilledだけをclear。他unitとST0/PCN/kind値は保持 |

SIS handler実行時の消費であり、ST0をCPUが読んだ時点の消費ではない。resultは既存frontendの所有bufferへcopyするので、後続unit更新によって既発行resultを変えない。SISが読むPCNはreason発生時の別snapshotではなく、選択unitの現在のPCN fieldである。

FIFO access入口でservice IRQがclearされるため、SIS command byteを書いた時点でIRQ線が下がり得る。pending maskをlineへ直ORしない既存契約を保つ。残pendingがREADYだけなら、SIS resultを最後まで読んでも自動再assertしない。残pendingにSEEK種があれば、最終result byteをdrainしてCOMMANDへ戻る時点でserviceを再assertする。複数unitを先に全消費してから返す方式にはしない。

SISのST0読出し後、残result数が1になった時点でbusy clearが行われる。固定MAMEの実装は`clr_drive_busy()`で**global drive-busy mask全体を0**にする。SISで消費したunitだけのbit clearではない。加えて、MAME内部seek/recalibrate main-stateのうちsub-state IDLEかつfilled=falseのものをIDLEへ戻す。この内部seek状態は現contextに未表現で、実seek backend実装時に接続が必要である。

この残数1の条件は、source codeではSIS opcodeによる限定がない。7byte data result等も、最後から2番目のbyteを読んで残り1になればglobal busy clearの対象となる。コメントの「SIS最初のbyte」を全commandに対する条件と混同しない。

## FIFOのIRQ副作用と方向

標準の副作用付きFIFO read/writeは、core data処理の**前**にservice latchを0にしてlineを再計算する。command空read、partial command readのFF注入、RESULT中write無視、EXEC中wrong-direction/no-requestを含む。MSR readにはこのservice clearを追加しない。

byte-request因子は入口のservice clearとは別で、NDかつrequestがあればlineはhighのままになり得る。MAME `start_command`はfull commandを実行する際にinternal byte-requestもclearする。統合時はfull command受理の位置で既存frontendのrequest/active初期化も確認し、parameter収集中にrequestを勝手にclearしない。

readはRESULT byteをcopyし、残数を進めた後で以下を適用する。

1. まだ1byte残るならglobal busy clear。
2. 最終byteならCOMMANDへ戻り、filledかつSEEK kindの残理由だけからserviceを再assert。
3. coreの現在のND/requestを含めlineを同期。

RESULT writeは結果を消費せず、入口service clearだけは行う。EXECでrequestがある際のwrong-direction read/writeは、既存frontendの固定MAME互換方針どおり指定data callbackへ渡す。未接続callbackは診断エラーのままで、FFや成功完了を注入しない。debugger用のside-effects-disabled readは今回提供しない。

RESET-heldでは既採用のMSR0/dataFF/write無視を維持する。FIFO wrapperを通してもheld解除や架空のSense resultを生成しない。

## SDS: ST3とdrive入力

SDS opcode04H、parameter1byte、result ST3の1byte。parameterのlow3bitを使い、bit0/1がunit、bit2がhead。上位5bitはST3へ転送しない。

| ST3 bit | 採用する入力 |
| --- | --- |
| 0/1 US | parameterのunit0〜3 |
| 2 HD | parameterのhead bit |
| 3 TS | connected driveのtwo-sided論理入力 |
| 4 T0 | connected driveのtrack-zero論理入力 |
| 5 RY | IRQ contextのlastReady（直近のREADY pollでsampleした値） |
| 6 WP | connected driveのwrite-protected論理入力 |
| 7 FT | 固定標準MAMEは設定しないので0。このprofileではfault入力未実装と明記 |

MAMEの`trk00_r()`と`twosid_r()`はactive-lowを反転している。公開APIには正論理flagを渡し、符号やactive-low線を二重反転しない。WPはsourceの`wpt_r()`trueに対応する正論理flagとする。

dev未接続ならTS/T0/WPは0、RYは別に保持するlastReadyに従う。cold時のlastReady0により、未接続初期値はparameter&7だけになる。two-sided、track0、ready、write-protectを「driveがあるはず」と推定して立てない。実READY入力は既存`FDC-IRQ-READY!`へboard/backendが供給し、connected状態と整合させる。切断直後の古いlastReadyは次pollまでは残るので、SDSで独自に再sampleしない。現boardは2driveでもchipのunit2/3をaliasしない。

## 所有権と採用API

1coreに1IRQ objectという契約を継続し、global singletonによるhandler lookupは避ける。新caller-owned `/FDC-SENSE`はcore/IRQの借用pointer、4unit分のconnected/WP/T0/two-sided mask、wrapper guardとmagicを持つ。SISとSDSは同じcontextを共有する。cold時のdrive maskはすべて0。

layoutは11個の8byte cell、`/FDC-SENSE=88`。cell0 magic、1 core、2 IRQ、3〜6drive mask、7 own guard、8 bound SIS xt、9所有result scratch（SISの2byteまで）、10 bound SDS xt。2671で未使用cell10をSDS bindingへ割り当て、サイズと既存offsetを維持した。`PC88-FDC-SENSE` vocabularyを使用する。

既存coreの予約cell15を`FDC>OWNER`（Sense context pointer）として公開し、handler `( fdc -- )`から正規に所有contextを取得する。Sense自体は1coreに1context。Sense追加時の領域サイズは320bytesだったが、後続のseek/read state追加で現在の`/FDC`は592bytes。owner getter/setterはborrowed coreのvalid/guardを検査し、foreign ownerを黙って置換しない。setterはcore backend実行中の再bindを拒否する。Sense bindはownerとSIS/SDS handlerの既存値を**すべて事前検査**し、freeまたは同じbindingだけを許す。他command handlerは変更しない。

| API案 | 契約 |
| --- | --- |
| `FDC-SENSE-INIT ( irq sense -- )` | 実装済み。借用IRQ/coreを確認し、caller領域のaliasを拒否してcold構築。core/IRQは変更しない |
| `FDC-SENSE-BIND ( sense -- )` | 実装済み。ownerとSIS/SDS handlerを全事前検査して登録。各handlerはfreeまたは同じ自handlerだけを許可 |
| `FDC-SENSE-CHECK / FDC-SENSE-OF ( sense -- sense ) / ( fdc -- sense )` | 実装済み。handlerからcore→owner→core/IRQ相互参照を検査 |
| `FDC-SENSE-DRIVE! ( present wp track0 two-sided unit sense -- )` | 実装済み。正論理flagを正規化。unitを変更前検査しmask更新。READY/PCNは変更しない |
| `FDC-IRQ-FIRST ( irq -- unit-or-minus1 )` | 実装済み。filledの最小unit。read-only、pendingなし−1 |
| `FDC-IRQ-CONSUME ( unit irq -- )` | 実装済み。unit/filled/own callback guardを検査後、filledだけclear。line、service、PCN、kindは保持。SIS以外の成功を作らない |
| `FDC-SENSE-DATA@ ( now-ns sense -- byte )` | 実装済み。poll advance→service clear→core DATA@→result副作用→line同期 |
| `FDC-SENSE-DATA! ( byte now-ns sense -- )` | 実装済み。poll advance→service clear→core DATA!→line同期 |

SIS handlerはphase EXECとSIS ID、owner、選択pending、result長を先に確認する。存在するrecordをpeekしてfrontend所有resultへpublishし、同じhandler内でfilledを消費する。publish自体は通知callbackを持たないため、通常の事前検査後に外部例外を挟まない。pendingなしは既存metadataに従う80H/1byteだけをpublishする。

owner binding・Sense contextはcore/IRQより先に破棄しない。bind中の操作は時刻付きSense wrapperを通す。coreの生`FDC-DATA@/!`はfrontend単体診断用で、bind済みchipのIRQ副作用を自動で保証しない。この制限をAPI名と文書に残し、SUB glueは必ずwrapperを選ぶ。FRONTEND-RESETやraw fieldによるheld迂回も禁止する。

`FDC-OWNER@ ( fdc -- owner )`と`FDC-OWNER! ( owner fdc -- )`をcoreへ追加した。setterはfree→ownerまたは同ownerだけを許可し、foreign ownerへの置換と暗黙detachは既存`FDC-ARGUMENT-ERROR`で拒否する。core実行中のsetterは既存`FDC-REENTRY-ERROR`。Sense実装時の既存field offsetはそのまま維持し、後続seek/read stateはcell 40以降へ追加した。

Sense固有errorはstate −9210、領域aliasなど引数 −9211、owner/handler衝突・stale binding −9212、Sense own guard再入 −9213。bound contextのCHECKはcore ownerとSIS/SDS両handler一致も確認する。生`FDC-INIT`はowner/handlerを消すため既存Sense bindingをstaleにする。旧coreがなおそのSenseをownerとして使っている間の再INITは拒否し、core INITでownerが消えた後に明示Sense INIT→BINDで再構築する。IRQ chip resetはowner/handlerを保持する。借用IRQを別coreへ再構築した場合も相互参照検査で拒否する。

DRIVE!はSense own guardと借用IRQ callback guardを先に検査する。SDS handlerもpublish前に両guardを検査するので、IRQ observerから生frontend経由でSDSへ再入した場合は、収集済みEXECを保持してresult発行前に拒否する。drive入力の変更に時刻引数はないため、稼働中は変更前にcallerが旧状態をIRQ ADVANCEする。physical READYは別APIへ供給し、DRIVE!が勝手にREADYを立てたりpollしたりしない。

## callback・失敗契約

wrapperは時刻/owner/core phase・core実行guard・Sense own guardを事前検査する。wrapper進行中の同Sense objectへの再入・INIT/BIND/DRIVE変更を拒否し、IRQ backendのPOST/SERVICE/SYNCを許す既存guard区分を維持する。readonly getterは許可する。IRQ observerから生coreやraw fieldを変更してwrapperを迂回しないcaller契約も必要になる。

2672のcell7 guardは0=idle、1=wrapper外部段階（old poll/FIFO入口clear/result後処理/SYNC）、2=wrapperがnative DATAを呼んでいる間。public mutatorは非0をすべて拒否する。SIS/SDS handler専用検査は0、または2かつcoreのEXECUTING guardが真の正規callbackだけを許す。phase2の数値だけを置いて直接handlerを呼ぶ経路も拒否する。wrapper内のIRQ observer→生SISはphase1でpublish前に拒否し、core backend中の生DATA再入はcore自身のguardで拒否する。layoutサイズは88byteのまま。

外部callbackはpostcommitであり、全体rollbackを行わない。

- 旧poll observerがthrowしたら、そのpollまでcommitし、FIFO accessへ進まない。
- FIFO入口のservice clear通知がthrowしたら、clearと時刻までcommitし、command/result byteは未消費。
- core backendがthrowしたら、既存frontend契約どおり収集済みcommandやpublish済みresultを保持する。wrapper guardは必ず解除する。後続result-drain副作用を成功扱いで進めない。
- 正常readでresult byteを消費した後のbusy clear/再assert通知がthrowすれば、byteは消費済み。呼出しが値を返せなくてもresult位置を戻さない。

core backendがthrowした場合は元errorを保持してguardを解除し、成功用result-drain副作用を実行しない。finallyで追加のobserver SYNCも行わない。既にcommitしたcore/result/IRQ状態は残り、callerが明示SYNCまたはchip resetを行う診断経路とする。命令の自動retry・そのままresumeできる安全性は保証しない。追加callback errorで元errorを置き換える経路は作らない。これはMAMEの例外にないproject固有方針としてメインが採用した契約である。

## 2659の検証と残作業

`tests/disk/fdc-sense-int.fs`は6228 checks。全16 pending mask×16 READY/SEEK kind mask、最小unit順の1件消費、全mask drain後の80H、filledだけ消費してST0/PCN保持、handler時の現在PCNをresultへcopy、scratch変更後のresult不変、publish/consumeにobserver呼出しなしを人工入力で確認する。

foreign owner/SIS/SDSのbind衝突で全context保持、同binding再登録、core INIT後staleと明示再構築、IRQ chip resetでbinding保持、core/IRQとの端byteを含むalias拒否、2context分離も検証した。IRQ observer→生FDC SISの負例ではIRQ mutability検査がpublish前に拒否し、収集済みEXECは保持するがresultは発行しない。Sense own guardもpublish前に拒否する。IRQ guardの検査・FIRST選択後、callback-freeの区間でpublish→consumeを実行する。

この試験は**生frontend DATAによるSIS core単体**であり、FIFO IRQ service clear、busy clear、残SEEK再assertをまだ実装・検証したものではない。未接続部分を成功に見せないため、raw SIS後は既存service lineとbusy maskがそのまま残ることも確認している。

固定Sigma 0.15.3（SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）で既存FDC 14307＋SIS 6228＝20535 checks、失敗0。repo rootと`tests/disk`の両cwdで確認した。続くSDSの検証は下記2671へ、時刻付きwrapper、FIFO first/last result・wrong-direction・ND request保持・段階別throwは2672/2673へ分離した。実SUB/ROM、media/seek実行も未着手。

## 2671の検証と残作業

`tests/disk/fdc-sense-drive.fs`は525355 checks。present/WP/T0/TSの各maskを独立に16通り、READYを16通り、parameterを全256byteに変え、入力値から独立計算したST3と比較した。計262144回のSDSについて1byte結果のdrainとCOMMAND復帰も確認する。headはbit2、unitはbit0/1だけを使い、FTは0。unit0〜3は独立で、2/3を0/1へaliasしない。

READY入力high→poll直前/丁度、切断直後の古いREADY保持、partial commandによるpoll skip、将来idle pollの更新、resetでlastReady0を確認した。未接続driveのWP/T0/TS0、Forth TRUEやbitmask値の正規化、2owner分離、invalid unitで全context保持、Sense/IRQ callback guard、SDS handler置換によるstaleと拒否も検証する。既存SISのforeign SDS preflight・同binding再登録・88byte layout回帰を維持する。

固定Sigmaで既存20535＋SDS 525355＝545890 checks、失敗0、repo rootと`tests/disk`両cwdで確認。この試験は人工のdrive入力を生frontendへ渡したものであり、FIFOのservice clear・busy clear・再assertはまだ2672、結合境界は2673へ残る。実drive接続、実SUB/ROM、media/seekは未実装のまま。

## 2672の検証と残作業

`tests/disk/fdc-sense-fifo.fs`は532 checks。全16 busy maskで、SIS最初のST0 read後のglobal busy clear、最後PCN read後の残SEEK再assert、残READYだけなら非再assertを確認する。1/2/7byte resultを使い、1byteのSDS/invalid resultはbusyをclearせず、7byte resultでも残り1になった時点で全busyをclearする。人工の7byte backendは結果drain用fixtureで、media command実行を模擬した成功報告ではない。

empty/partial command read、ignored result write、held read/writeの入口service clear、ND byte-requestによるhigh維持、転送成功後request clearのSYNC、wrong-direction callbackとno-requestを確認した。poll/入口clear/backend/最終result再assertのthrow、過去時刻の全context保持、public wrapperと生SIS再入拒否、guard cleanup、明示SYNCによる診断状態回復を含む。

`FDC-COMMAND-COMPLETE`は完全command収集後・backend前にTRANSFER active/requestを0にする。partial収集中は消さない。通常の前command終結経路では既に0だが、明示的に残requestを置いた診断fixtureでもhandler前のclearを確認した。その診断状態のIRQ cacheは正常wrapper末尾でSYNCし、backend throwなら自動SYNCせず元errorを返す。MAMEの`start_command`内check_irqと例外時のcallback時系列が完全同一とは主張しない。

固定Sigmaで既存545890＋FIFO 532＝546422 checks、失敗0、repo rootと`tests/disk`両cwdで確認。全結合throw/binding/時間境界の追加は2673、実SUB port接続は2649に残す。実drive接続、実SUB/ROM、media/seek実行は未実装のまま。

## 2673の結合境界検証

`tests/disk/fdc-sense-boundaries.fs`は109782 checks。pending mask16×kind mask16×busy mask16について、独立した最小set bit探索とbit式からSIS result/残pending/再assertを予測する。同じ4096状態で7byte resultも調べ、6byte目のglobal busy clearと7byte目の残SEEK再assert、途中のRESULT writeが結果を消費せずserviceをclearすることを確認した。1byte SDS、2byte SIS、7byte resultすべてで、最後の再assert observerがthrowしても結果drain・busy状態・pending・COMMAND復帰が確定済みであることを確認する。

read/write×ND×active×request×direction×request保持の64構成では、requested accessだけがcallbackを呼び、DIOによってwrong-directionを独自拒否せず、成功後lineがND/requestだけに従うことを検証する。通常の1/2/7byte、empty/partial/heldアクセスは2672の既存532 checksも継続して通した。

public Sense mutatorのINIT/BIND/DRIVE!/DATA@/DATA!すべてについてobserver中の再入とguard phase2での外部呼出し拒否を確認した。IRQ callback guardを先に検査するINITはIRQ再入error、他のwrapper再入はSense再入errorとなる。別core/IRQのSenseを同observerから呼ぶ入れ子は成功し、両guardが0に戻る。owner0/foreign owner/SIS・SDS foreign handler/IRQ再bind/core phase破損の診断入力では、到達済みpollがある未来FIFO呼出しでも事前拒否し、context全byteが不変となる。

old poll、FIFO入口clear、backend read/write、full command、最後のreassert、成功byte転送後SYNCの各throwを固定入力で再現した。backendがrequestをclearしてthrowするケースでは、SYNCすれば追加observer errorが起こる設定でもobserverを呼ばず、元backend errorと未同期line cacheを保持する。full command backendがresultをpublishしてからthrowした場合も、その7byte resultを残して成功drainを走らせない。明示SYNCだけが診断cacheを更新する。自動命令retryを安全とする試験ではない。

同時刻順は、pin更新時に旧入力を先にpollし、その後のFIFOではcacheを使うこと、次poll丁度のFIFOでpoll高→入口service clear低の2edgeが同じtimestampで発生することをログ配列で比較した。TIME-MAXまでの一括advanceによる本物の人工READY sampleをSISで消費し、同now反復で理由が増えないことも確認する。巨大時間を毎poll loopで処理しない。

固定Sigma 0.15.3/SHA256は前記と同一。seek/SIS統合後の全15本FDC試験は662967 checks、失敗0、repo rootのPowerShellから成功。新しいseek試験43 checksはSense/FIFO経路にcompletion reasonを投稿し、SISでST0/PCNを取得する人工統合を検証する。実timer、実SUB port・media・ROMの未実施範囲とは区別する。
