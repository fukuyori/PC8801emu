# 標準PC80S31のFDC・SUB接続案

2685のread-only調査と接続API提案。既存FDC/IRQ/SenseとCPU/schedulerのsourceを照合した段階で、ここに挙げるSUB adapterのruntimeはまだない。2686でlevel IRQとFA/FB、2687で非同期READY pollを接続する。実seek、media、私有ROM実行はこの範囲へ含めない。

## Sourceで確認した標準profile

固定MAME revisionは`922fe7634458e210f17941c021cf597fa391323e`。以下は標準`pc80s31_device`の事実で、K/VA subclassの挙動を混ぜない。

| 出典 | 確認内容 |
| --- | --- |
| [pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp) L236〜248 | low8bit port decode、F8 IN TC/OUT motor、FA MSR・FB FIFO、FC〜FF PPI |
| 同 L259〜262、L282〜289、L358〜368 | FDC clock8MHz、SUB4MHz、IRQ0 level直結、IRQ ACK値00、300rpm/250kbps |
| 同 L405〜435 | F8 INでTC high、50us後low、返値はunmap。OUT bit0/1はそれぞれmotor ON |
| [upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp) `check_irq/fifo_r/fifo_w` | line計算とFIFO service clear、結果drain。ACKをFDC理由消費として扱わない |

MAMEはBSD-3-Clause。board sourceのcopyrightはAngelo Salese / Olivier Galibert、FDC sourceはOlivier Galibert。文書の事実整理・新規APIは独自設計で、コードを移植する場合はBSD表示全文も保持する。

標準boardはF0の可変vector portを公開しない。KのF0書込、VAのIRQ/DRQ gate・可変clock・host motor制御を追加しない。F8 TC pulse長と返値にはsource自身の精度/実回路TODOがあり、50us・FFを実機測定済み仕様と呼ばない。

## F8を残す境界

今回のFA/FB接続がF8を処理済みに見せないようにする。F8 OUTのdrive選択・motor pinは2439、F8 INのTCと転送終了は2442へ残す。motor ONからREADYを自動生成しない。READYは現状の人工/将来drive backend入力だけを使う。TC未実装を成功終了に変換しない。実SUB ROMがF8へ到達したという既存診断と、F8以降のboot/IRQ受入の成功を区別する。

## 既存CPUとの接続

`src/sub-memory.fs`は標準map構築時に`SUB-FIXED-ACK ( -- 0 )`をSUBの`INT-ACK-XT`へ設定する。CPUのPOWER-ONだけではcallback0・BUS-BYTE FFなので、未設定callbackを00応答とみなせない。

本CPUのIM0/00は6TのNOPとして受理し、IFFをclearしHALTを解除するが、PC/SP/WZを変更しない。ACKでFDC serviceやpendingをclearしないため、lineはFIFO access等が変えるまで保持される。IM1/IM2のCPU機構は既存のままで、FDC adapterが独自にRSTやNMIへ変換しない。

既存`src/irq-cpu.fs`はMAINだけを扱う。FDCはそれを流用してMAINへ割り込ませず、SUB専用のlevel同期を持つ。同期はSUBを選択し、line highなら現在SUB CYCLES〜NEVER、lowならNEVER〜NEVERを`INT-SET`し、CPU-FLUSHする案とする。occurrence timestampは診断へ保存するが、既に通過した命令へ割込受理を遡らせない。CPU実行中はACTIVE-CPU=SUBだけを許し、MAIN実行中の直接操作は変更前に拒否する。scheduler callback時はCPU非実行なのでSUBを安全に選択できる。MAIN context/RAM/ACKを変更しないことを比較試験で確認する。

### ACKとIRQ observerの所有権案

初版は既存`SUB-FIXED-ACK`をそのまま使用し、adapterはACKを上書きしない。ATTACHでこのcallbackの一致を検査する。foreign ACKと、POWER-ON直後のcallback0/BUS-BYTE FFは拒否し、callerが先にSUB mapまたは明示した標準fixtureを構築する。CPU INIT/MAP後の再ATTACHも必要とする。

FDC IRQ observerはadapterが排他的に借用する。既存observerは0または同adapterだけを許し、foreign observerを置換・暗黙chainしない。IRQ observer内のreadonly Sense/owner/CPU検査は許すが、core mutability検査は行わない。これにより正規FDC backend callbackからIRQ POST/SERVICE/SYNC→SUB line同期が可能になる。

SUB INT range自体には現在owner registryがない。初回ATTACHは両端NEVERのinactive baselineを要求し、他のSUB IRQ sourceが同時にINT-SETを使わないcaller契約を置く。adapterが最後に設定したrangeを記録し、再ATTACH/DETACHで確認する。ただしforeign sourceが同じ値を書いた事実までは検出できないため、完全な所有権証明とは呼ばない。

DETACHはACKを変更しない。port handler/observerがまだ自分のxtであるものだけを解除し、foreignに置換済みなら残す。lineの解除も、ACK/rangeが記録した自分の状態と一致する場合だけ行い、foreign化したCPU設定を復元・clearしない。CPU INITでinactiveへ戻った場合は明示再bind手順として扱う。一般の複数SUB IRQ合成器は今回追加しない。

## FA/FBと時刻API案

portの時刻はSUBの`CYCLES @ SUB-HZ T>NS`。`PORT-IN/OUT`はhandlerを呼んだ後に4Tを足すため、これはport開始markerである。IO-CYCLEはmemory-mapped I/O用なので使わない。即値IN/OUTのfixtureでは通常7T開始、2命令目18Tなど既存traceと照合する。

| API案 | 契約 |
| --- | --- |
| `SUB-FDC-ATTACH ( sense -- )` | idle時にSense/core/IRQ、ACK/observer/port ownershipを全事前検査して借用。FA IN、FB IN/OUTだけを登録し、MAIN/PPI/F8を触らない |
| `SUB-FDC-DETACH ( -- )` | timer停止後、残っている自分のbindingだけ解除。借用物の寿命終了前に呼ぶ |
| `SUB-FDC-SYNC ( occurrence-ns -- )` | readonlyで現在FDC lineをSUB INT rangeへ同期。ACKでは呼び出して理由を消さない |
| `SUB-FDC-STATUS-IN ( port -- byte )` | SUB guard→low8 decode→時刻取得→旧IRQ clock advance→line同期→MSR。serviceをclearしない |
| `SUB-FDC-DATA-IN ( port -- byte )` | 同じpreflight後、時刻付きSense DATA@を呼ぶ |
| `SUB-FDC-DATA-OUT ( byte port -- )` | 同じpreflight後、時刻付きSense DATA!を呼ぶ |
| `SUB-FDC-POLL-START / STOP` | scheduler所有の非同期poll。STARTはidleかつSCHED-READY時。STOPは自分のeventだけcancel |

同じlow8の全16bit port aliasを受け付ける。FA OUTはstandard mapで未定義のまま、FBだけwriteを登録する。IO-RESETはhandler tableを消すので再ATTACHが必要だが、FDC/Sense/READY/motorを暗黙resetしない。chip resetとREADY入力変更をactive adapterへ与えるAPIも、IRQ clock advance後のtimer再設定まで同じcoordinatorを通す必要がある。

## 非同期pollとlazy advanceの同居案

portを読まないHALT中にもREADY変化からIRQを発生させるため、lazy port advanceだけでは不足する。adapterが`FDC-IRQ-NEXT@`をsourceとして、次pollのeventを常に高々1件持つ。`E-DEVICE-DUE`=class0、device ID5を使用するproject方針を採用する。これはFDC資料の番号ではない。`src/clock600.fs`はdevice2、`src/video-clock.fs`はdevice3、[OPN backend設計](audio/OPN_BACKEND_DESIGN.md)のevent表と予約記録はtimer device4を使用する。src/docsを照合し、FDCのdevice5とこれらの使用・予約が重ならないことを確認した。

1. timer callbackはeventがPOPされた直後に自分のevent IDを0にし、occurrence時刻までIRQ ADVANCEする。新しいNEXTがあれば次の1件を登録する。
2. SUB portは旧timerをcancelし、port時刻までlazy ADVANCE/FIFO処理を行い、正常時に新しいNEXTへ1件だけ登録する。FA statusも同様。
3. reset/READY/backend時刻操作も同じcoordinatorを通し、古いNEXT eventをcancelしてからadvance・処理・再armする。binding中に生IRQ clock APIを呼んでtimerとの位相を分離しない。
4. NEXT=-1なら登録しない。huge advance後に過去のpollを個別eventとして積み直さない。

port開始時刻はglobal scheduler最小時刻より先へ進む場合がある。このため、queueに残る古いpollをlazy advance後に再実行すると時刻逆行になる。上記のcancel→advance→再armで古いIDを消し、同じpollを二重配送しない。timer callbackで過去時刻errorを無視して完成扱いにする設計にはしない。

global minがpoll時刻へ到達していれば、schedulerはCPU命令実行前にdue eventを処理する。一方、SUBが先行する命令内で同時刻のport handlerへ到達した場合は、そのhandlerが旧pollを処理してからFIFOへ進む。いずれもpoll→FIFO clearの機器内順序を保つが、他CPUが既に実行した命令を巻き戻さない。命令粒度・global-min遅配という既存project方針であり、cycle-exactな全device同時刻順を保証しない。IRQ受理も次のCPU境界になる。

`E-CANCEL(id)`はserial一致の1件だけを消す。E-RESETはqueueを消すがserialを0へ戻さないため、古いIDが新eventを誤cancelする再利用はない（serial上限は別途エラー）。START/再arm/STOPでは保存IDだけでなくqueueのxt/payload/時刻も確認し、異なるeventを消さないことを試験する。activeなのに保存IDがqueueにない場合は、外部cancel/SCHED-RESET等によるlifetime不整合として診断する。黙って正常再arm済みにしない。

STOPはpoll eventだけをcancelし、FDC理由やline、CPU stateをresetしない。SCHED-STOPはqueueを保持するので、SCHED-CONTINUEで同じeventが進む。

machine resetの標準手順は、CPU/scheduler idleで**adapter STOP→DETACH→global SCHED-RESET**とする。STOPが古いIDの存在と所有を検査できる段階でcancelし、借用を解放してからglobal queueを消す。initializerでstored IDを黙って捨てる方式を標準にしない。reset initializerは既にinactive/detachedであることを確認してからcore/IRQ/Sense/CPUを再構築し、SCHED-RESET成功後に再ATTACH/STARTする。

外部から先にSCHED-RESETされた場合は、保存IDがqueueにない不整合を通常検査で報告する。initializer内のID破棄は、その前段取り漏れを明示診断・記録した後の**復旧専用操作**に限り、正常cancel済みと扱わない。復旧APIがまだない段階で無条件破棄を実装しない。borrowed Sense/IRQ/coreとadapterはqueued callbackより長く生存させる。生pointerをSAVESYSへ保存しない。

## 例外と再同期

port preflightでCPU違い、owner/ACK/handler不一致、過去時刻、scheduler不整合を検査してからFDCを変更する。IRQ callback→CPU同期だけは既存postcommit契約であり、line/理由commit後のCPU guard違反をrollbackしない。MAIN実行中の直接backend操作は避け、scheduler境界へ配送する。

旧timer cancel後のpoll/FIFO/backend/observerがthrowした場合、元errorを保持してguardを解除する。core/Senseが既にcommitしたresultやlineは残し、成功用drainや自動finally-SYNCは行わない。queueへ新pollが戻っていない状態は診断停止とし、callerの明示STOP/状態確認/SYNC/reset/STARTを要する。失敗後その命令の自動retry・無条件resumeは保証しない。

E-ADDのqueue-fullやordering errorでも、旧timer cancelやFDC accessをrollbackしたと見せない。新timer IDなし・inactive/failedの状態を明示し、他device eventをcancelして空きを作らない。poll callback自身がthrowした場合も、そのeventは既にPOP済みで再配送しない。原error優先と明示回復をSense/FIFOの既存契約へ揃える。

2686のport/level単体段階ではscheduler eventをまだ登録しないので、portを使わない時間のIRQ配送は未接続と明記する。2687でtimer所有とclock操作wrapperまで接続してから、HALT中READY割込を検証する。

## 子タスクの成果物と検証

- 2685: 本文書。source事実、project方針、未実装範囲と所有APIを確定。runtime未変更。
- 2686: 新SUB FDC adapterと人工実Z80試験。MAIN全context/RAM/ACK不変、foreign SUB ACK/observer/port拒否、FA非clearとFB clear、full16bit alias、port開始marker、IM0/00のEI/HALT受入・6T/PC/SP・line保持、IO-RESET再attach/CPU reset後のbinding診断。
- 2687: poll schedulerとcoordinator試験。100us/1024us境界、両CPU先行条件・poll同time FIFO順、HALT中IRQ、lazy後古いeventなし、1件所有/別event保持、queue-full・cancel不整合・callback throw、STOP/CONTINUE・SCHED-RESET再構築、2context/長時間・整数上限。

実ROMによるboot IRQ受入は未実施。F8/seek/mediaをstub成功にせず、必要なbackendが揃う後続タスクで別に確認する。
