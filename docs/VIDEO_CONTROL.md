# CRTC clock再設定の基盤

`src/video-clock.fs`の`VC-SHADOW!`と`VC-REBASE`は、時刻付きCRTC設定を受けるための基盤API。`src/video-control.fs`の`PC88-VIDEO-CONTROL`は不変snapshotを16件まで保持し、MAIN通知eventとして適用する。独自Forth実装（MIT）であり、MAMEのC++を転載・逐語翻訳していない。2595はclock state、2596はpool、2597はMAIN OUT observerとfuture MAIN IN40のpending geometry選択を実装する。

## 点滅counterの採用根拠

固定[MAME upd3301.cpp::reset_fifo_vrtc](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L214)はcursor/attributeを別々にincrementし、B/2Bとの等号一致時だけ0へ戻してphaseを反転する。[RESET parameter1](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L319)はBを更新するが、両counterを初期化しない。geometry再計算・device clock変更もcounterを初期化しない。この挙動を採用する。実機の測定結果ではない。

`CURSOR-COUNT`と`ATTR-COUNT`はVE有効の配送frame末尾ごとに独立して進む。保存Bを変更してもcounter/phaseを保持し、合計frame数からphaseを計算し直さない。VE無効中は両方凍結する。`BLINK-FRAMES`は診断用合計であり、独立counterの代用品ではない。

Bを短縮し、既存counterが新しい一致値を超えた場合も、moduloや強制resetを加えない。例としてB=64で20 frame進めてB=16へ変えるとcursor count=20は以後16と一致せず、cursor phaseを保持する。一方attr countは32で一致し、独立して反転する。これは参照ソースの等号条件に従う互換方針。C++の整数overflowを再現せず、signed64上限でTIME-RANGE-ERRORによりsourceを停止する。

比較対象のQUASI88（ローカル参照Git `19898729564def241def40c663c4d78759dad203`、`src/crtcdmac.c`）はRESET parameter処理から`frameskip_blink_reset()`を呼ぶ。この初期化方針は今回採用していない。

## APIと適用時刻

| API | 契約 |
|---|---|
| `VC-SHADOW! ( ve mask B clock -- )` | VEを真偽へ正規化、mask=0..3、B=16/32/48/64を検査して保存。走査snapshot、event、phase/counterは保持 |
| `VC-REBASE ( timing ve mask B clock -- )` | active source専用。VT snapshotをコピーし、新原点のframe0 Vblankから予約。index/edge/配送levelを0へ戻し、保存設定を更新 |

両APIはCPU-RUNNING中と対象clock自身のcallback中を拒否する。準備済みschedulerの別event callbackからは使用できる。`VC-START`は引き続きscheduler実行外で初期開始するAPIであり、REBASEはinactive clockを暗黙に開始しない。

REBASEはframe/Vblank合計、点滅counter/phase、frame sink、発生/適用診断、世代を保持する。TEXTの現在phaseも変更しない。RESET/START等のVE/mask更新にはSHADOWを使い、geometry/monitor rate更新の時だけREBASEする接続を後続で行う。

実行外は新origin >= SCHED-NOWを要求する。scheduler callback内はorigin >= SCHED-LAST-AT（現在配送中eventの発生時刻）を要求する。命令粒度で適用が遅れた通知は、originが適用NOWより前でも受理し、登録期限を通常のqueue順でcatch-upする。通知より過去のoriginは拒否する。SCHED-EVENTの最終配送key検査も維持し、過去や同時刻の逆順登録を許可しない。

同じ時刻の旧class0 Vblankとclass1再設定は旧edgeが先に配送される。REBASEで既存IRQ pendingを消さない。MAIN OUT markerより前の旧edgeを消さないため、後続poolは適用eventまで直接REBASEせず保留する必要がある。既に完了したstatus readを遡って修正できない[命令単位の制約](NOTIFICATIONS.md)も維持する。

## 原子性・世代・失敗

REBASEは引数・関連context・次期限を検査し、新eventの登録成功後に旧eventを取消して新snapshotを公開する。queue満杯、serial枯渇、期限overflow、順序違反等で登録に失敗すれば、旧clock、TEXT、旧eventをそのまま保持する。満杯時は旧slotを先に空けて処理を続けない。登録後のclock更新にはcallback実行や追加event登録はない。

GENERATIONは初回INITで0、認識済みclockの再INITとSTART成功ごとに1増える。REBASE/SHADOW/STOPは世代を変えない。pending通知は世代とSTOP-REQUESTを使って失効を判断する。世代上限ではINIT/STARTを変更前に拒否するが、STOPによる予約取消しは引き続き可能。

この原子性は設定APIの失敗に対するもの。配送callbackでcounter overflowやsink例外が発生した場合は、既存[clock失敗契約](VIDEO_CLOCK.md)に従いinactive/event0/BUSY解除で元エラーを伝え、完了済み副作用は巻き戻さない。

## 不変snapshot pool

callerは`/VIDEO-CONTROL` bytesをclockや入力VTと重ならない領域に確保する。controlはclockを借用するため、登録eventを全て取消すか配送し終えるまで両方の領域を保持する。各slotはevent ID、clock世代、発生marker、rebase区分、VE/mask/B、rebase用VTコピーを保存する。登録後に元VTやlive CRTCを書き換えても、通知の内容は変わらない。公開offsetは検証・将来query用であり、使用中slotをcallerから書き換えない。

| API | 契約 |
|---|---|
| `VCTL-INIT ( clock control -- )` | scheduler実行外で借用先を設定。使用中slotや実行中callbackが残る再INITを拒否。clock自体は開始しない |
| `VCTL-SHADOW ( at ve mask B control -- id )` | 保存設定だけを更新する通知。atは非負ns、mask=0..3、B=16/32/48/64 |
| `VCTL-REBASE ( at timing ve mask B control -- id )` | geometry通知。準備済みVTをコピーし、VT originとatの一致を要求 |
| `VCTL-CANCEL ( id control -- flag )` | このpoolの使用中IDが一致した通知だけを取消し、slotを解放。古いIDや他poolのIDはFALSE |
| `VCTL-CLEAR ( control -- )` | scheduler実行外でpool内の全通知を取消す。clock自身の期限は保持 |
| `VCTL-STOP ( control -- )` | `VC-STOP`後に全通知を取消す。CPU実行中は禁止。frame sinkからは使用可能 |

通知はclass1/device0。各atの順に適用し、同時刻はevent serial順。先に通知した将来設定が、後から通知した早いmarker設定より先に適用されることはない。旧clockのclass0期限はmarker以前まで保持され、同時刻のclass0 edgeもclass1設定通知より先に適用される。

登録はCPU callback内から可能であり、clock自身のcallback中、停止中、scheduler未準備、controlの適用callback中は禁止する。登録はpool・queueの検査とevent予約のみでCPUを再帰実行しない。汎用pool APIの登録元は本体MAINのmarkerを渡す責任を持つ。下記の実OUT hookとmonitor APIはCPU実行中ならMAIN出所を検査する。

満杯では`VCTL-FULL-ERROR`（−9063）。無効引数は−9064、context/実行状態は−9062。queue・時刻・schedulerエラーは元の値を伝える。登録失敗ではpool、clock、TEXT、queueを変更しない。登録済みsnapshotを追い出して枠を空けない。

配送時は保存世代と現在clock世代を比較し、異なれば適用せず解放する。STOP-REQUESTあり・inactiveの場合も同じ。raw `VC-STOP`だけを呼んだ場合、poolの予約は即取消されず、配送時に棄却される。即取消とslot回収には`VCTL-STOP`を使う。STOP後のINIT/STARTでslotが再利用されても、単調増加するevent IDにより古いIDは新通知へ作用しない。

適用失敗は元エラーをschedulerへ伝え、消費済み通知のslotを解放しBUSYを戻す。自動再試行しない。`LAST-ID`/`LAST-AT`/`LAST-ERROR`を保存し、世代・停止で棄却した件数は`SKIPPED`へ記録する。後続通知はqueueへ残り、通常のscheduler失敗契約に従い停止する。rebase登録に失敗したclockは旧期限を保持する。

machine resetのinitializerは`VCTL-STOP`→CPU/CRTC/TEXT/clock初期化の順に行う。`VCTL-INIT`は実行外専用なので、必要ならSCHED-RESET成功後に再INITし、その後VT/VCを明示STARTする。initializerが失敗してもSTOP済みのpoolは空であり、schedulerは未準備に残る。controlを消去する前に予約を取消すことをcallerの責任とする。

## MAIN書込hookとmonitor rate

MAIN VIDEOとRTCのport attach後、`VCTL-MAIN-ATTACH ( control -- )`をscheduler実行外で呼ぶ。準備済みclock VTと、VIDEO I/Oが借用するCRTCがclockのCRTCと同一であることを検査してから、単一のcontrolをMAIN write observerとVRTC queryへ接続する。DMA contextも既存VIDEO I/O APIで検査する。別CRTCへの失敗attachは以前のbindingを変えない。

postwrite observerは既存VIDEO I/Oが取得したCYCLESのMAIN I/O開始markerをそのまま使い、以下を通知する。

| 書込 | 通知 |
|---|---|
| OUT51 RESET/START/MASK | 書込後のVE/mask/BをSHADOW。周期を再開始しない |
| OUT50 RESET parameter1完了（count2） | Bを含むSHADOW。未完成H/L/Rをgeometryへ採用しない |
| OUT50 RESET parameter3完了（count4） | 現在のencoded geometryをVTへ確定し、marker原点のREBASE |
| cursor/その他command、parameter0/2/4、OUT30、DMA | 今回はtiming通知なし。既存機器書込は継続 |

`VCTL-RATE! ( at khz control -- id )`は15/24 kHz区分を明示変更するAPI。時刻at以前のbackend/pending確定geometryを選び、Hzとoriginだけを作業VTで置換してREBASEする。RESET途中のlive geometryから構成しない。VE/mask/Bは現在のCRTC設定を保存するため、P1で変わったBも保持する。atは呼出し元が用意した現在のMAIN markerまたは時刻順の機器設定時刻であり、後から過去のlive設定を復元するAPIではない。自動monitor検出やwallclock同期は行わない。

作業VTはcontrol末尾の`WORK-TIMING`にあり、一時領域として次の設定生成で上書きされる。生成後の通知登録が失敗しても、使用中slot・clock・TEXTの設定は保持するが、作業VTは生成した値を残せる。postwrite observer失敗では、先に成功したlive CRTC/port書込は巻き戻さない。元エラーをCPU/schedulerへ伝えて実行を止め、通知を黙って捨てて続けない。

## pending geometryの数学query

`VCTL-TIMING-AT ( now control -- timing )`はbackend VTと、同世代・使用中・REBASE区分・at<=nowのslotから最新(time,id)を選ぶ。返すVTはborrowedで、次の適用・取消・設定生成・resetまでのみ有効。P1 SHADOWはgeometryを置換しない。取消したslotや旧世代は選ばず、将来のgeometryを早く選ばない。

`VCTL-VRTC? ( now control -- flag )`は選んだVTを`VT-VRTC? ( now timing -- flag )`へ渡す。数学式は[既存clock query](VIDEO_CLOCK.md)と共通で、inactive/STOP中や選択した原点より前はFALSE。queryはpool、clock、queue、IRQ、CRTC status、phaseへ書き込まない。MAINの実IN40がglobal min NOWより先なら、pending geometryを数学viewだけに反映する。旧edgeと設定の適用はclass順のqueue配送まで保留する。

過去geometryの履歴は保持しない。backendへ既に新geometryが適用された後に、それより古いnowを指定して旧設定の波形を復元する保証はない。実MAINのport markerが単調に進む通常経路を対象とする。既に実行済みstatus readを遡及修正する保証も加えていない。

`VC-QUERY ( now clock -- flag )`は通常`VC-VRTC?`を呼ぶdeferred入口。MAIN attach時にpending対応を設定するが、接続controlと異なるclockは従来の`VC-VRTC?`へfallbackする。`VC-MAIN-ATTACH`の再実行は共通wrapperを使うためpending対応を失わない。VIDEO I/Oをunbindしたままのqueryは明示エラーとし、古い借用CRTCを黙って使わない。

IO-RESET後はMAIN/SUB I/O、VIDEO、RTCを必要に応じ再attachし、最後に`VCTL-MAIN-ATTACH`を呼ぶ。RTC ports resetはMAIN-VRTC?を解除し、VIDEO ports resetはwrite observerを解除するため、この手順が必要。既存poolを取消さず再attachできる。

`VCTL-MAIN-DETACH ( -- )`は実行外でMAINのcontrol/clock借用globalを0にし、queryを通常clock用、write observerをno-opへ戻す。clockやpoolは止めない。借用領域を破棄・再利用する前にDETACHし、別途STOP/CLEARでqueueの参照も除く。単一bindingを明示交換する設計であり、別の利用者が設定したobserverを自動chainする機能はない。DETACH後は通常のVC-MAIN-ATTACHも利用できる。MAIN-PORT40-HOOKには触れない。

## 描画backendへのraw通知（2617）

[VIDEO-STATE](VIDEO_STATE.md)を利用すると、CPU用front CRTC/DMAと描画用backendを分離できる。callerはTEXTのCRTC/DMAと埋込row-DMAをVBKのbackendへ結び、clockも同じbackend CRTCへ結ぶ。clockを明示STARTしてから`VCTL-FRONT! ( state control -- )`で通知先をbindする。既存の非分離APIは引き続き利用でき、通常のVCTL-INITはbackend bindingを解除する。

FRONT!はscheduler実行外・pool空・callback外に限る。clock、TEXT、row-DMAのCRTC/DMA借用先が全てVBKの埋込backendと一致すること、front両contextが有効なことを変更前に検査する。別backendや壊れたrow linkでは`VCTL-BINDING-ERROR`（−9113）となりcontrolを保持する。state自身の世代とclock世代は独立して保存する。再STARTやVBK-RESET後は旧通知を取消し、両側を整え、世代を再bindしてから新操作を登録する。

`VCTL-PORT ( at value port direction control -- id )`は、不変のraw操作と必要な時刻設定を**同じ1slot**に保存する。directionはVBK-IN/OUT、portは低8bit。callerは対応するfront操作を完了してから、その操作のmarkerと確定済みvalueを渡す。OUT50 parameter1/3とOUT51 RESET/START/MASKは上の表と同じtiming情報も保存する。その他の対象CRTC/DMA portとOUT30はrawだけを保存し、SHADOWを余分に適用しない。

適用順はraw replay→必要なSHADOW/REBASE。frontの現在値をbackend全体へ再コピーしないので、frame側が進めたDMA count/addressは後続byte書込で巻き戻らない。IN通知はbackendにもreadclear/共有F-Lの副作用を適用し、既に返したfront byteを遡及変更しない。backendが読んだbyteはVBKのLAST-RESULTへ残す。

rawとtimingを別eventへ分けないため、登録が片方だけ成功する経路はない。適用時はVBK全体をcontrol内のWORK-BACKENDへ退避し、raw後のREBASE登録等が失敗すればVBKを復元する。clockは既存REBASEの原子性で保持する。raw処理に外部callbackはなく、ここで戻すのはVBK内のregister/latch/診断である。postwrite済みfrontを戻す処理ではない。

通知はclock世代に加え、backend bindingがある場合はVBK世代も保存する。通常のSHADOW/REBASE/RATE通知にも同じbackend世代を付ける。いずれかが変わった古い通知は適用せず解放し、pending geometry queryにも採用しない。新登録は現在のbind世代との一致を要求する。

`VCTL-RAW-PENDING ( control -- n )`は、現在のclock/VBK世代に合う使用中raw slotだけを数える。他機器のqueue件数や古世代slotを含めない。`FRONT-LAST-AT`は成功したraw登録の最大marker、`REPLAY-LAST-AT/ID`は最後に成功したraw適用を示し、bind直後は時刻−1/ID0。適用失敗・stale棄却で成功markerを進めない。通常のLAST-ID/AT/ERRORは消費した通知の診断として別に保持する。

取消し/CLEARは登録を除くだけで、frontの確定済み操作を取り消さない。rawを取消してもFRONT-LAST-ATを巻き戻したりREPLAY-LAST-ATを偽って進めたりしないため、pendingが0という理由だけでfront/backendが同期済みだとは扱えない。途中のraw取消し後に通常実行へ戻る場合は、明示reset/rebind等で両面を整える必要がある。frontへの同期は次2618の範囲であり、この段階で自動修復を保証しない。

VCTL-MAIN-ATTACHは分離binding時にはVIDEO I/Oのfront CRTC/DMAとの一致を検査する。write observerは、bindingがあれば全対象OUTをVCTL-PORTへ送り、なければ従来のtiming通知動作を維持する。2618で下記のpre-access/read observerとfront同期を接続した。描画frame sinkは2619で接続する。

## アクセス前同期と読出し通知（2618）

VIDEO I/Oは両機器contextとMAIN出所を検査し、I/O markerを取得してから、実機器アクセスの前に`MAIN-VIDEO-ACCESS-HOOK ( port direction now -- )`を呼ぶ。directionはIN=0/OUT=1。実readの後には`MAIN-VIDEO-READ-HOOK ( value port now -- )`を呼び、元byteをCPUへ返す。両方とも初期値はno-opで、従来のWRITE-HOOKの署名・順序は維持する。

VCTL-MAIN-ATTACHは3つのhookを接続し、DETACH/VIDEO ports resetは全て解除する。通常の非分離controlではpre/read hookは通知・同期を追加せず、旧APIの動作を保持する。分離bindingではIN51/60..68をraw通知する。IN50は副作用がないため、pre-syncはするがslotを使わない。CRTC status clear、DMA TC clear、DMA共有read byte phaseは他のraw操作と同じclass1順でbackendへ適用する。

`VCTL-SYNC? ( at control -- flag )`は現在のbindingを検査し、以下を全て満たす場合だけbackend CRTC/DMAとOUT30ラッチをfrontへコピーしてTRUEを返す。

- clockとVBKの両世代が明示bindに一致し、clockはactive、schedulerは準備済み、control callback外。
- atは非負でglobal SCHED-NOWおよびFRONT-LAST-AT以上。逆行は機器アクセス前にエラー。
- 同世代のVIDEO raw pendingが0。
- FRONT-LAST-AT <= SCHED-NOW、REPLAY-LAST-AT >= FRONT-LAST-AT。
- DIVERGEDがFALSE。

同期時はfront/backendの両contextを全て検査してからコピーし、二番目context不正でCRTCだけが変わる経路を作らない。成功markerはSYNC-ATに保存する。条件未成立ならFALSEを返し、frontを保持する。queue全体のE-COUNTは使わないため、別機器eventや将来の非raw rate通知が残っているだけで同期不能にはならない。世代不一致・未準備・停止・不正contextはFALSEで隠さず元エラーを伝える。

CPU先行中はfrontに後続の書込や共有F-Lが既にあるため、backendの古い状態を上書きしない。queueが追い付くと、次の実IN前にDMA転送後のaddress/count/TCやVblankのstatus Eを読み取れるようになる。コピーは配送済みbackendの現在状態を使い、CPU markerまで未配送frameを先行実行することはない。したがって既に実行したINの返却値、または1命令内で跨ぐ未配送eventを遡及修正する保証は加えない。readclear自体は記録したmarker順にbackendへ届く。

`VCTL-DIVERGED? ( control -- flag )`はfrontの操作欠落を診断する。raw取消/CLEAR、raw適用失敗、実postwrite/read hookでの通知登録失敗でTRUEとなり、INITまたは明示FRONT!の再bindだけで解除する。raw100を取消してraw200が成功した場合も、marker比較だけで欠落を隠して同期しない。DIVERGED中のprehookはfrontを保ち、後続操作成功だけでは自動修復しない。callerがSTOP/reset等で両面を整えてから再bindする。

prehook失敗は実deviceアクセス前なのでfrontのwrite/readclearは起こらない。posthook失敗では既に完了したfrontの操作を保持し、DIVERGEDを立てて元エラーを伝える。VCTL-PORT単体の登録失敗原子性は維持し、この追加診断は実posthook側で行う。一般CPU exception後の命令途中resumeを安全だと保証する機能ではない。

## 検証

固定Sigma 0.15.3（`.work/sigma-fixed/bin/sigma.exe`）で次を実行する。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-pool.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-io.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-raw.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/control-sync.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/clock.fs
```

control 90 checks、既存clock 4209 checks成功。B変更前後の独立counter/phase、短縮時の等号条件、VE凍結、15→24 rate再原点化、frame/sink/世代保持、遅配と同時刻class順、満杯/serial枯渇/次期限overflowでclock/TEXT/queue全体保持、無効引数、CPU/自己callback拒否、世代/独立counter上限停止を確認した。長期counter試験は人工CPU時刻のcatch-upであり、全frameを実CPUで実行した測定ではない。実ROM・実機波形・自動I/O再設定は未検証。

pool 118 checks成功。snapshotコピーと入力VT変更、旧geometryのmarker前edge、timestamp/同key serial順、16件上限、取消/slot再利用/stale ID、queue満杯とserial枯渇時の全体保持、無効引数/backdate、世代変更/raw STOP/control STOP、適用失敗の診断と解放、reset成功/失敗、2poolの取消・slot非混在を確認した。人工MAIN実OUT命令は7TのI/O markerを保存し、命令中はB未変更、11Tで命令完了し、scheduler配送後にBが変わることを検査する。これは検証専用handlerであり、自動VIDEO I/O hookの実装完了を意味しない。

control-io 6065 checks成功。実OUTのRESET/P1/P3と実IN40を接続し、旧geometryではlow・pending geometryではhighとなるmarkerで、IRQ未配送のまま正しいbit5を読む。旧edgeの維持、START/MASKの周期保持、partial RESET中のmonitor rate、同時刻serial選択、取消/世代除外、6000時刻の期待geometry選択とquery完全非破壊、再attach/DETACH/別clock fallback、MAIN/SUB guard、pool満杯時のpostwrite失敗を検査する。実ROM・実機波形・pixel描画・DMA転送はこの試験に含めない。

control-raw 77 checks成功。同slot raw+P3 geometry、clock/TEXT/row-DMA link検査、front先行cursor/mask不混入、backend DMAの途中STEPと後続raw byte書込、IN共有F-L、2世代のstale計数/query除外、REBASE失敗時のVBK/clock復元とfront保持、壊れたbackend検査時のslot/guard解放、取消/満杯時のmarker診断、分離bindingの既存write observerを人工列で確認した。実CPU pre/read hook、front sync、frame描画はこの追加試験に含めない。

control-sync 65 checks成功。実CPU OUT/INでfront先行保持、status返値の遡及不可とcatch-up後のstatus E、DMA進行後count/address・共有F-L・TC clear、別機器/非raw timing queue共存、取消100→成功200の欠落保持、postwrite/postread満杯とCPU guard復旧、逆行/SUB/世代/二番目context不正のpre拒否、machine reset後の世代再bindを検証する。frame転送は人工DMA-STEPで、周期描画の実装完了を意味しない。
