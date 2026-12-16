# SUB FDC port・level IRQ接続

2686の`src/fdc-sub.fs`は標準PC80S31のFA IN（MSR）、FB IN/OUT（FIFO）と、FDC level→SUB IRQを接続する。2694で非同期READY pollの単体所有とHALT中IRQ配送、2695でport/coordinatorとの同居、2701でlost IDの明示復旧を追加した。2710で容量・serial・取消、2711で段階別throwを確認し、停止/reset/時刻上限は2703へ残す（親2696/2687）。clock8MHz/SUB4MHz、固定ACK00の出典と所有API方針は[FDC_SUB_DESIGN](FDC_SUB_DESIGN.md)。新規Forth glueは独自MIT。PC80S31のF8 motor/TC board接続は`src/fdc-board.fs`に実装し、下記の範囲を試験した。実ROM初期化と実機TC時間は未確認で、後続#2633に残す。

`PC88-FDC-SUB` vocabularyを使用する。callerは有効なFDC/IRQ/Senseを構築・Sense BINDし、CPUとIOを初期化する。標準`SUB-MEMORY-MAP`が設定する`SUB-FIXED-ACK`が必要。人工CPU fixtureは同じxtを明示設定できる。POWER-ONだけのcallback0/BUS-BYTE FFやforeign ACKを00扱いして上書きしない。

## APIと時刻

| API | 動作 |
| --- | --- |
| `SUB-FDC-ATTACH ( sense -- )` | CPU/scheduler idleで排他借用し、FA/FBだけを登録。初回は対象slot0、observer0、SUB INT両端NEVERを要求 |
| `SUB-FDC-DETACH ( -- )` | CPU/scheduler idleで、自分が所有しているslot/observer/CPU lineだけを解除。foreign化したものは保持し診断bitを記録 |
| `SUB-FDC-DETACH-DIAG@ ( -- mask )` | 最後のdetachの所有差異。下表参照 |
| `SUB-FDC-STATUS-IN ( port -- byte )` | low8=FA検査→SUB port開始時刻までIRQ clock advance→line同期→MSR。serviceをclearしない |
| `SUB-FDC-DATA-IN ( port -- byte )` | low8=FB検査→時刻付きSense DATA@ |
| `SUB-FDC-DATA-OUT ( byte port -- )` | low8=FB検査→時刻付きSense DATA! |
| `SUB-FDC-SYNC ( occurrence-ns -- )` | FDC現在lineをSUBのINT rangeへ同期。理由やserviceを消費しない |
| `SUB-FDC-RESET! ( asserted now-ns -- )` | core/clock chip resetのcoordinator入口。clock後のscheduler再armは2687で接続 |
| `SUB-FDC-READY! ( mask now-ns -- )` | mask0〜15を検査して既存4unit READY入力を更新。connected/mediaを創作しない |

adapterはMAINとSUBの1組に対するglobal bindingを1つ持つ。借用Sense/core/IRQはdetachまで生存させる。CORE INITやIRQ INIT、observerの外部変更でstaleとなったbindingを通常のport操作で黙認しない。active bindingを別Senseへ上書きしない。

port時刻は`CYCLES @ SUB-HZ T>NS`。IO-CYCLEは使用しない。CPU実行中はACTIVE-CPU=SUBを要求し、MAIN実行中の操作は変更前に−8803で拒否する。CPU idleの直接port呼出しも可能だが、成功時はSUBを選択する。ATTACHのclockがSUB現在nsより未来なら事前拒否する。SYNCのoccurrenceとcoordinator時刻もSUB未来へ進めず、未来IRQを過去CPUへ注入しない。

SUB CPUのACK xtは一切変更しない。highは現在SUB CYCLES〜NEVER、lowはNEVER〜NEVERをINT-SETしてCPU-FLUSHする。ACK00によるIM0応答は既存CPUの6T NOP・HALT解除・PC/SP/WZ不変更であり、FDCのservice/pendingをACK時にclearしない。通常のFIFO副作用は時刻付きSense wrapperが担当する。

## 所有と再attach

初回ATTACHはforeign ACK、IRQ observer、FA/FB handler、既存active SUB INT rangeを全事前検査する。無効入力でCPU選択・全CPU context/RAM・MAIN/SUB handler table・core/Sense/IRQを変更しない。再ATTACHは同じbindingだけを許し、slotが自xtまたはIO-RESET後の0なら再取得する。clockやpinsをresetしない。

IO-RESETはhandler tableだけを消すため、明示再ATTACHまで通常のadapter port/coordinator呼出しを拒否する。IRQ callbackのreadonly同期はtable再登録と独立で、CORE EXECUTING中の正規backendからPOST/SERVICE/SYNC→CPU line同期が可能。既存core callback guardを誤ってmutability checkで拒否しない。

IRQ INITはobserverも0に戻すので、同じmemory addressでも通常operationはstaleを検出する。明示DETACHはstaleを診断しつつ、自分の残bindingだけを解除できる。foreign observer/ACK/port/rangeを復元したことにせず、所有差異をbitで残す。

| detach bit | 意味 |
| --- | --- |
| 1 | Sense/core/handlerのbinding検査に差異 |
| 2 | IRQ observerが自xtではない |
| 4 | SUB ACKが標準固定xtではない |
| 8 | SUB INT rangeが最後に自分が設定した値ではない |
| 16 | 対象portがforeign nonzero xtへ置換済み |

slotがまだ自xtのものだけ保存値（初版は0）へ戻す。既に0ならIO-RESET等で外れた状態として保持する。ACKがforeignならCPU lineも触らない。ACKが標準でもrangeが記録と違えばforeignとして保持する。DETACHはACKを一切変更せず、FDC内部service/理由/clockもresetしない。既存CPU INTにはowner registryがないため、他sourceが同じrangeを書いた事実までは検出できない。SUB INTを同時に他sourceが制御しないcaller契約を継続する。

state −9220、引数 −9221、所有 −9222、adapter再入 −9223、CPUとの時刻不整合 −9224、poll lifetime/identity −9225を予約する（元componentのエラーもそのまま返す）。port/coordinatorはCATCHでown guardを解除し、core/Sense/IRQの既commit状態をrollbackしない。例外後の命令自動retry/resumeは保証しない。明示SYNC/reset等の診断経路を用いる。

ATTACH/DETACHは借用lifetime境界なので`SCHED-IDLE`も要求する。CPU実行中は従来どおり先に−8803で拒否し、scheduler callback中のbind/detachは`SCHED-STATE-ERROR`（−8841）で状態変更前に拒否する。IRQ observer/SYNCはscheduler callback中も合法で、RESET/READYのCPU-inline coordinatorにはこのlifetime用idle条件を追加しない。

## 検証と未接続範囲

`tests/disk/fdc-sub.fs`は私有ROMを読まないflat人工RAM fixture。固定Sigma 0.15.3/SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`で770 checks。以下を確認した。

- 全256 high-byte aliasのFA/FB、statusでservice保持・FIFOでclear、held MSR0/readFF/write無視。
- 実D3/DBでOUT開始14T、次IN25T（LD A,n 7Tを含む）、full port10FB、結果80H。既存命令の7T markerにLD分を足した値である。
- EI/HALT後のIM0/ACK00を6Tで受理し、PC2/SPFFFF保持・HALT解除、その後の命令へfallthrough。ACKでFDC lineを解除しない。
- real CPUから人工backendがCORE EXECUTING中にserviceをraiseし、SUB lineへ合法に通知。MAIN context全byte/RAM/ACK/port tableを保持。
- foreign ACK/observer/各port、未来clock、無効Sense、MAIN実行中や不正port/occurrenceの事前拒否で全CPU/選択/context/RAM/table/core/Sense/IRQ不変。
- IO-RESET再attach、IRQ INIT後staleとdetachによる整理、foreignに置換されたport/observer/ACK/rangeの保持、正常detachで自portのみ解除しPPI/F8を触らない。
- 実SCHED-STEPが配送したcallbackからATTACH/DETACHの両方を拒否し、全CPU選択/context/RAM/table/core/Sense/IRQを保持。同じcallback内のservice raise→observer→SUB line同期は成功し、scheduler復帰後のidle DETACHは成功する。

2686時点では既存9本FDC 656204＋SUB 770＝656974 checks、repo rootと`tests/disk`両cwdで失敗0・再定義警告なしを確認した。当時未接続だったHALT中の非同期READY IRQは、下記2694で単体検証した。F8、実seek/media、実SUB ROM boot IRQ受入が成功したという報告ではない。実ROM診断では未実装F8のtrap境界を維持し、一般IOの未登録OUT無視をmotor実装成功と扱わない。

## 2694: 非同期pollの単体所有

2694当初は同居処理より先の段階としてpoll active中のport/coordinatorを事前拒否したが、2695で下記の取消・時刻更新・再armへ置き換えた。再ATTACH/DETACH/重複STARTは引き続き−9225で変更前に拒否するので、一度STOPしてから行う。裸のIRQ clock APIでactive pollのNEXT/時刻を変更しないcaller契約を置く。IRQ observer/SYNCはpoll callback中も合法なまま。

| API | 契約 |
| --- | --- |
| `SUB-FDC-POLL-START ( -- )` | CPU/scheduler idle、正常binding、SCHED-READYを検査し、IRQ NEXTの1件を予約。過去のNEXTは事前拒否。NEXT−1はactive/disarmed状態としてevent0件 |
| `SUB-FDC-POLL-STOP ( -- )` | CPU/scheduler idleで自分のeventをproof後cancelし、ID0/deadline−1/inactiveへ。chip phase・pending・lineをresetしない |
| `SUB-FDC-POLL-ACTIVE? ( -- flag )` | pollを稼働させているか。disarmed coreではtrueでもevent0件 |
| `SUB-FDC-POLL-ID@ ( -- id )` | 現在のimmutable予約ID、なければ0 |
| `SUB-FDC-POLL-TIME@ ( -- ns )` | 予約deadline、なければ−1 |
| `SUB-FDC-POLL-ERROR@ ( -- error )` | 所有済みcallbackのadvance/rearmで最後に起きた元error。正常START時に0へ |

FDC pollはclass0/device5（project policy）を使い、queue内に高々1件。eventのserial ID/time/class/device/xt/payloadと、core NEXTの一致を検査する。STOPは保存IDのrecordだけをcancelし、他deviceのrecordを触らない。NEXTだけを見てforeign callbackを実行したり、見つからない古いIDをcancel成功扱いにしない。

timer callbackはSCHED-RUNNING・CPU非実行、現在SCHED-LAST-IDとPOP recordの同じidentityを**FDC state変更前**に検査する。別eventからの偽装/古いcallbackは新しい予約のactive/ID/deadline/元errorを変更せず拒否する。一方、SCHED-LAST-IDとE-POPPED serialが保存IDに一致し、queueに同IDが残っていない場合は、自分のeventが実際にPOPされた証拠とする。そのeventのpayload/time/class/device等のproofが壊れていれば、保存ID/deadlineを残してinactive・元error記録・SCHED-STOPとし、失われた予約の診断情報を保持する。FDC clock/reasonは変更しない。保持IDがある限り再STARTも拒否する。

正常proof後にPOP済み所有をID0へ解放し、IRQ ADVANCE→新NEXTを1件予約する。callback中はadapter guardを保持し、CPU境界へのlevel反映は既存observerが担当する。

所有proof後のadvance/rearmでthrowしたら、既commitの理由・line・clock NEXTを残し、ID0/inactive・元errorを記録してSCHED-STOPし、guardを解除して元errorを返す。暗黙replayしない。実自POP後に外部破損が判明した場合の保持ID整理や、global RESETを先に行った場合は下記2701の明示復旧を用い、正常cancelと誤記しない。serialまでforeign値へ変わり実自POPの証拠を満たさない呼出しは、別eventの偽装と区別できないため現在の予約を変更せず拒否する。

標準reset手順は引き続きidleでSTOP→DETACH→global SCHED-RESET。STOP/CONTINUEとpoll/port同居、queue-full・observer throw・外部cancel等の統合境界は後続である。

`tests/disk/fdc-sub-poll.fs`は2694時点で303 checks、2695では暫定port拒否5操作を統合試験へ置き換えて243 checks、2701の正式復旧利用で255 checks。START/STOPとdisarmed、immutable全6fieldとNEXTのproof、別event保持、active中のlifetime変更3操作のclean reject、別POP eventからの偽装拒否を確認する。EI/HALT中に人工READY入力を100usでsampleし、port読出しなしにSUBがIM0/00でHALTを抜けて後続LDを実行する。ACK ownerとMAIN IRQ range/ACKは保持し、次poll1124000nsの新serial1件を予約する。event serial上限を人工注入したrearm失敗は、確定済みREADY reason/NEXT保持・元error・SCHED停止・guard cleanupを確認する注入fixtureであり、自然時間にserial上限まで動かした試験ではない。

queued recordのpayload/time/class/deviceを各々改変して実SCHED-STEPでPOPさせる負例では、queueからの消失、保存ID/deadline保持、clock未変更、元error・SCHED停止、STOP/再START拒否を確認した。2701で末尾のraw token掃除を正式RECOVER APIへ置き換え、診断ID/期限/errorの返却とtoken解放を確認する。

固定Sigma版/hashは前記と同じ。既存656974＋poll303＝657277 checks、repo rootと`tests/disk`両cwdで成功。2694で私有ROM・seek/media・F8へ進めた検証はない。

## 2695: port/coordinatorとの同居

active poll中のFA/FB、RESET/READYは、入力・CPU/core/Sense/IRQ・時刻の事前検査に加えて旧eventのimmutable proofを確認する。処理本体は旧ID取消→ID0/deadline−1→lazy clock/FIFOまたはcontrol→正常時に新NEXTを1件再armする。active flagはこの交換中も保持する。IRQ observer/SYNCは途中のID0を正常な交換中状態として許し、publicなport/coordinatorの再入はadapter guardで拒否する。

STATUSのclock advanceはserviceをclearせず、FIFOは既存Sense副作用を持つ。READY変更は旧pinで到達済みpollを処理してから入力を変える。RESET assertは旧deadlineを取り消してactive/disarmed・event0件にし、releaseは指定nowから100us後へ新しくarmする。disarmed中のREADY変更はeventを創作しない。

取消後のclock/FIFO/backend/observer/rearmがthrowした場合は、成功用finally-SYNCや再armを行わない。既commit状態と元errorを残してpoll inactive・error記録・SCHED-STOPとする。旧eventは既に消えているので、再配送済み/正常稼働として扱わない。事前検査に失敗した操作では旧eventを保持する。lost ID復旧は下記2701、queue-full等の全負例は2702/2703へ分けた。

SUBがglobal MINより先にportへ達した場合、queueには既に期限を過ぎた旧pollが残り得る。port本体がそのIDを取り消して旧入力をlazy sampleし、新NEXTだけを再armするので、後からschedulerが古いpollを重ねて実行しない。schedulerが先に同時刻pollを配送した場合は、portがその次NEXTを交換する。同時刻の機器内順はpoll→FIFO service clearで共通だが、他CPUの既実行命令を巻き戻すcycle-exact保証ではない。

`tests/disk/fdc-sub-time.fs`の125 checksは、実SUB OUT/INが400T=100000nsで始まる人工programを使う。SUB先行・MAIN先行の両方で旧due ID消失、新ID1件、FA service保持とFB clear、後のglobal MIN追付き時にも旧eventが再配送されないことを確認した。poll-firstとport-firstのSIS処理後はcore/IRQ全byteが一致する。START中の通常port、同now反復、RESET/READYの50us更新→150us sample→1174us次点、他event保持、STOP→DETACHも確認する。active pollの旧IDが0となった交換中でも、CORE EXECUTING下の人工backendから正規observerへのservice通知が成功し、その後1eventへ戻ることを確認した。

人工backendのthrowでは、収集済みEXECを保持して元errorを返し、event0/inactive/error・SCHED停止・両guard cleanupとなる。これは失敗commandを成功完了させた検証ではなく、自動retryを許すものでもない。callerが診断し明示STOP/SYNC/reset/START等を選ぶ必要がある。

固定Sigma版/hashは前記と同じ。全12本は既存656974＋poll243＋time125＝657342 checks、両cwdで失敗0・再定義警告なし。F8・seek/media・実ROMは未実施のまま。

## 2701: lost IDの明示復旧

`SUB-FDC-POLL-RECOVER ( -- error lost-id lost-at )`はcancel成功やchip resetの代用ではなく、**もう実行され得るqueued callbackがないと確認した後の予約metadata解放**である。以下をすべて事前検査する。

- CPU/scheduler idle、adapter/IRQ/core/Senseの各callback guardが0、借用core/IRQは有効。
- `SCHED-STOPPED`または`SCHED-READY=false`。正常な稼働中machineへ復旧を装って介入しない。
- **global E-COUNT=0**。自保存IDが見つからないだけでは不足で、serial/xt/payloadを変造され別IDで残るcallbackや、foreign eventが1件でもあれば拒否し、無断cancelしない。
- 保存IDが非0、または既存poll errorが非0という診断対象。健康なinactive/no-error/ID0やactive/disarmed/no-errorは拒否して保持し、通常STOPを使う。

成功時は失われたID・期限・errorをstackへ返し、pollをinactive/ID0/deadline−1にする。元errorは診断fieldへ保持する。元error0のlost IDは、正常cancelと区別するため明示的なlifetime error −9225を記録・返却する。clock/NEXT・理由・line cache・core/Sense/CPU/ACK/port tableは変更しない。SYNC、CONTINUE、再arm、失敗commandの成功完了も行わない。完全cold resetはこの予約解放だけの必須条件ではなく、single-threadのidleとglobal queue空による実行中/将来callback不在を根拠とする。借用物自体を先に破棄してよいという意味ではない。

通常はSTOP→DETACH→global SCHED-RESETを守る。先にglobal E-RESET/SCHED-RESETされた事故をこのAPIで診断整理できるが、**他controllerのstored ID/stateもそれぞれ明示再構築するまでmachineをresumeできない**。FDC RECOVERはその再構築を代行せず、not-readyをreadyにも戻さない。stale Sense bindingも自動修復せず、RECOVER後に明示DETACHと再構築を行う。

`tests/disk/fdc-sub-boundaries.fs`の443 checksは、外部cancelによるlost ID、元backend errorのみでID0の状態、foreign event・変造された別IDが残る拒否、健康なinactive/disarmed保持、各guardの拒否、失敗global resetのnot-ready経路、stale core bindingの解放を人工入力で確認する。成功・失敗ともcomponent全byte、両CPU context/選択、4port table、queue、時刻・ready/stopped等を比較し、成功で変わるのは予約metadataと診断errorだけである。既存poll試験もraw token掃除を使わない。

固定Sigma版/hashは前記と同じ。全13本は既存656974＋poll255＋time125＋recovery443＝657797 checks、両cwdで失敗0・再定義警告なし。容量・段階別throwは2702、stop/reset/時刻上限は2703へ残す。F8・seek/media・実ROMには進んでいない。

## 2710: 容量・serial・取消境界

`tests/disk/fdc-sub-boundaries.fs`を443→4685 checksへ拡張した。以下は人工queue/backend/observerを使う検証であり、runtime変更は不要だった。

満杯queueで最初のSTARTはE-FULLを返し、全component/CPU/queue/予約metadataを保持する。一方、稼働中のpoll1件とforeign127件で満杯の場合、port交換は旧pollの取消しが解放した1枠を使って正常に再armする。他127件について、payloadごとの独立期待表からserial/deadline/class/deviceと全payloadの一意性・存在を照合した。

人工backendが取消後の空き枠にforeign eventを1件追加して7byte resultをpublishした場合、後のrearmはE-FULLとなる。result7byte/RESULT phaseは確定済みで、pollはID0/inactive・元error記録・SCHED停止となる。実pollのPOP後、人工observerが解放枠を使う場合も、READY reason/line/NEXTは確定済みで同じ停止契約となる。いずれも128件すべてのforeign recordを保持し、復旧のため勝手に他ownerをcancelしない。queue空を要求する正式RECOVERも、残recordがある間は拒否する。

serial上限とorder cursorは、自然時間の到達ではなく境界を注入するfixtureである。START前のserial/order失敗は全状態を保持する。portで旧IDを取消した後と、実POP callbackのadvance後のrearm失敗は、元E-SERIAL/SCHED-ORDER errorと確定済みclock/NEXTを保持して停止し、旧IDをreplayしない。order errorをraw E-ADDで迂回しない。fixtureだけがserial/cursorを元へ戻し、通常runtimeにその復旧を実装したわけではない。

外部cancelで保存IDだけが失われた場合と、queued recordの全6identity fieldを1つずつ改変した場合、port入口は取消・CPU選択・clock/FIFO変更前に拒否する。IDを成功取消し扱いで捨てず、全component/CPU/table/queue/予約情報を保持する。callerが明示停止し、実queue空を確認した正式RECOVERか、診断後の明示再構築を行う。これらの事前拒否から命令を自動retry/resumeしてよいとは扱わない。

容量fixtureのforeign eventはtest自身のdummy callbackと整数payloadだけで、testが全recordを照合した後にfixture queueを明示清掃する。本番のforeign controllerのstored ID破棄を許す手順ではない。observerの枠消費・order変更はDEFER実装の人工注入であり、試験末尾で標準observerを戻す。

固定Sigma版/hashは前記と同じ。全13本は既存656974＋poll255＋time125＋boundary4685＝662039 checks、両cwdで失敗0・再定義警告なし。段階別observer/backend throwとlifetime再入は2711、stop/reset/整数上限は2703に残す。F8・seek/media・実ROMは未実施。

## 2711: 通知・backendの段階別例外

`tests/disk/fdc-sub-boundaries.fs`を4685→5370 checksへ拡張した。observer例外はDEFERへの人工注入で、まず標準observerによるCPU line同期を行ってから例外を返す。元の実装を試験ごとに復元する。実hardwareの異常を測った結果ではなく、projectのpostcommit例外契約の検証である。

old pollでthrowする5経路（FA、FB read/write、RESET、READY）では、100usのREADY reason/line/NEXT1124usは確定済みだが、その後のFIFO/controlを実行しない。FIFO入口service clearがthrowするread/writeでは、line低は確定済みで、command byteや既存7byte resultを消費しない。RESET自身のlow通知がthrowする場合は、held/pending clear/NEXT−1まで確定済みとなる。この差を独立した期待値で区別する。

1byte SDS・2byte SIS・7byte resultの最後の再assertがthrowすれば、最後のbyteとCOMMAND復帰は確定済みで、結果位置を戻さない。busyは1byteなら保持し、複数byteなら残1へ移った時点のglobal clearを保持する。転送read/write成功後のSYNC例外では、byte callback1回とrequest clear・line低を保持する。

転送backendがrequestをclearしてからthrowするread/writeでは、後のSYNCなら起こるobserver errorを呼ばず、元backend errorを返す。未同期のhigh cacheも診断情報として残し、正式RECOVERだけでは変わらず、callerの明示SYNCで低へ戻る。full commandのpublish前・publish後・DONE後throwは、それぞれEXEC/no-result・RESULT7・COMMAND/no-resultという確定済み状態と元errorを残す。未接続backendは診断エラーのまま、80Hや成功終了を創作しない。backend内POSTのobserverが先にthrowすれば、POST reasonは保持し、後続publish/backend errorの文には到達しない。

実POP後のadvance中observer failureは、POP済みID0と確定済み100us reason/line/NEXT1124usを保持して停止する。foreign ACKを実POP時の前段で検出する場合は、clock/reasonへ進む前に保存ID/deadlineを残して停止し、RECOVER後もforeign ACKを変更しない。別eventからの偽FIREは既存poll255 checksの全状態保持を継続して通した。したがって偽装clean reject・実自POP後のproof failure・proof成功後のpostcommit failureを同じ状態として扱わない。

ATTACH/DETACH/POLL START/STOP/RECOVERの全5lifetime APIは、実scheduler observer中と実CPU FIFO observer中の両方で再入を拒否する。前者はadapter再入error、後者は従来のCPU-active −8803を保持する。nested拒否前後のcomponent/CPU/table/queue/予約情報は全byte不変で、正規の外側poll/CPU readは一度だけ完了して正常稼働を続ける。CORE EXECUTING下のbackend通知でも標準observerのreadonly同期は合法なままである。

固定Sigma版/hashは前記と同じ。全13本は既存656974＋poll255＋time125＋boundary5370＝662724 checks、両cwdで失敗0・再定義警告なし。runtime変更は不要だった。停止/reset・2context・時刻上限の統合は2703、F8・seek/media・実ROMは後続へ残す。

## 2702：容量・段階別例外の統合受け入れ

2026-12-16、Windowsメインが2710・2711の差分と所有・取消・例外処理を照合し、固定Sigmaで全FDC13本662724 checksをリポジトリ直下と `tests/` の両cwdから再実行した。全て終了コード0・0 failures、未知ワード・再定義警告なし。2710の容量/serial/order/cancelと2711の段階別throwの受け入れを満たす。コミットは2710 `2ed0c7a`、2711 `20ee734`。runtime追加変更は不要だった。親2696の停止/reset/2context/整数上限は2703で検証するため、2696とその上位はまだ完了にしない。

## 2703：停止・global reset・時刻上限

`tests/disk/fdc-sub-lifecycle.fs` の200 checksで既存runtimeのlifecycleを検証した。新しいmachine reset helperや自動復旧APIは追加していない。

- `SCHED-STOP`中のSTEP/RUNは両CPU、FDC/Sense/IRQ、全queue byte、保存ID/期限/serialを保持する。CONTINUE後も元の100us→1124us位相から一度だけ配送する。FDCの直後の同時刻eventが停止した場合、後続foreign eventはpayloadを保持したまま再開後に一度だけ配送される。
- 2組のFDC/IRQ/SenseをSTOP→DETACH→ATTACHで切り替え、unit0/unit1のreasonとreleaseに基づく期限が混在しない。最初のcontextへ戻したときもその保存済みfuture phaseを使う。
- FDC pollと実OPN controlのraw予約を同じqueueへ置く。global reset前にFDC STOP、OC-CANCEL、FDC DETACHをそれぞれ実行すると、両ownerが保留なしのままCPUの新epochへ移行する。serialは戻らず、旧callbackは配送されない。initializer例外でも解除済み状態と元errorを保持し、READY=falseからCONTINUEだけでは復帰しない。
- 逆にownerを解除せずglobal resetすると、queueだけが空になり保存IDは残る。FDC RECOVERが旧ID/期限を返してもOC全byteと使用slotは保持される。これは他ownerの復旧まで完了した状態ではない。試験末尾では旧OCの診断領域を保持し、processを終了する。
- 通常CPU進行100msで98回のpollと次期限100452000nsを確認した。別の人工fixtureではSUB時刻を10^18nsへ注入し、lazy portの位相計算と後続1件だけの予約を確認した。整数上限より約10us前の、SUBで表現可能な時刻へ両CPUとIRQ時刻を注入したfixtureでは実scheduler POP後にNEXT=-1、ID0、active/disarmedとなる。overflowする後続eventや負時刻を作らない。これは自然時間で巨大な期間を実行した測定ではない。
- CPUより未来のRESET/READY、負時刻のRESETは旧ID取消前に拒否し、全snapshotを保持する。

Windows PowerShell、固定Sigma0.15.3（前記SHA256）でFDC全14本**662924 checks**、scheduler control80、OPN control244・境界1010、計664258 checksをリポジトリ直下と `tests/` の各cwdで実行した。全て終了コード0・0 failures、未知ワード・再定義警告なし、data stack空。`git diff --check`も成功。実ROM、seek/media、F8 motor/TC、他の全機器を含む完成machineのresetは検証範囲に含めない。

## PC80S31 F8 motor latch

`src/fdc-board.fs`は標準PC80S31のF8 OUT bit0/bit1を2つのmotor latchへ接続する独自MIT adapter。根拠は固定MAME `922fe7634458e210f17941c021cf597fa391323e` の `pc80s31k.cpp` にある標準`pc80s31_device` port動作。派生機K/VA固有の処理は含めない。`tests/disk/fdc-board-motor.fs` は実Z80の`OUT (n),A`も通して検証する。

固定Sigma 0.15.3で19 checks、失敗0。bitごとのON/OFF、上位bit無視、full-port alias、MAIN port非干渉、既存handler拒否と置換後の保全、`IO-RESET`後の再attachを確認した。motor latchからREADYを生成しない。

## PC80S31 F8 IN terminal count

実SUB Z80の`IN A,(F8)`をboard adapterまで通し、active READ/WRITE DATAの途中でFDC TCをassertする。固定Sigma 0.15.3では`tests/disk/fdc-board-tc.fs`が328 checks、失敗0。synthetic D88のREADでは23 byte prefixとatomic final byteを、WRITEでは23 byte prefix・残りのzero fill・atomic final byteを確認する。F8 INは未map値`FF`を返し、result phaseを生成する。

F8 INごとにscheduler所有eventを登録し、TCを50,000ns後に解除する。再triggerでは旧eventを交換し、STOP中はhigh状態を保ち、再開後の正確なdeadlineでlowに戻る。queue-full・event-order・時刻範囲・callback失敗では元errorと所有状態を保持し、失敗後の自動再試行はしない。reset前の明示cancelはeventをqueueから外してTCをlowにし、その後FDCを初期化しても旧callbackが発火しない。handlerを別のF8 INへ置換した場合、DETACHはforeign handlerを消さない。

50,000nsは固定MAME `pc80s31k.cpp` のboard動作を参照したscheduler設定であり、実機計測値ではない。これらはsynthetic D88と人工Z80 programによるboard/FDC統合試験で、未改変SUB ROMの初期化・IRQ応答は#2633、実機互換性は未確認。
