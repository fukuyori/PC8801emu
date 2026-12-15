# SUB FDC port・level IRQ接続

2686の`src/fdc-sub.fs`は標準PC80S31のFA IN（MSR）、FB IN/OUT（FIFO）と、FDC level→SUB IRQを接続する。clock8MHz/SUB4MHz、固定ACK00の出典と所有API方針は[FDC_SUB_DESIGN](FDC_SUB_DESIGN.md)。新規Forth glueは独自MIT。F8 motorは2439、TCは2442、非同期READY pollは2687であり、この段階では実装していない。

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

state −9220、引数 −9221、所有 −9222、adapter再入 −9223、CPUとの時刻不整合 −9224を予約する（元componentのエラーもそのまま返す）。port/coordinatorはCATCHでown guardを解除し、core/Sense/IRQの既commit状態をrollbackしない。例外後の命令自動retry/resumeは保証しない。明示SYNC/reset等の診断経路を用いる。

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

既存9本FDC 656204＋SUB 770＝656974 checks、repo rootと`tests/disk`両cwdで失敗0・再定義警告なし。runtimeとしての非同期poll eventはまだ登録しない。したがってport/coordinatorへ到達しないHALT中のREADY IRQ配送は未接続で、2687で別に検証する。F8、実seek/media、実SUB ROM boot IRQ受入が成功したという報告ではない。実ROM診断では未実装F8のtrap境界を維持し、一般IOの未登録OUT無視をmotor実装成功と扱わない。
