# native受信とHOST-INPUTの時刻付きpump

`src/keyboard-pump.fs`の`PC88-KEYBOARD-PUMP`は、[KI通知](KEYBOARD_CONTROL.md)へ入力を渡す独立Forth実装（MIT）。2678ではnative APIをmockで検証し、実GUIを開かない。MAIN I/Oは[別module](KEYBOARD_IO.md)。HOST-CLOCK/RTC/FRAME/PCMを変更せず、HOST-INPUT自体も置換しない。

## APIと所有権

callerは相互に重ならない`/KEYBOARD-PUMP`（7cells、64bit Sigmaで56byte）、KI、KB、KH、KN領域を保持する。新pumpはERASEして渡す。KH/KNは初期化済みとし、KHのfrontはKIのfrontと同じものを使う。

| word | 契約 |
|---|---|
| `KIP-INIT ( input native-or0 pump -- )` | 実行外。KI/optional KN・KH・領域を検査し、KI世代を保存。sourceは未選択。0ならHOST専用 |
| `KIP-SOURCE! ( mode pump -- )` | mode1=KIP-NATIVE、2=KIP-HOST。新source・世代・旧source/ownerを先に検査し、切替時はfront/backend/KH（未対応scan含む）all-up、pending0を要求 |
| `KIP-DETACH ( pump -- )` | 実行外。自分のKI世代・借用host・bindingが一致するnative接続だけ解除してsource未選択へ。別ownerのsinkはKI-DETACHに従って保持。KI resetやpending清掃はしない |
| `KIP-NATIVE-POLL ( limit pump -- consumed )` | native sourceだけ。受信前owner検査、marker固定、KN-POLL。limit0..256、0はprovider呼出しもmarker計算もしない |
| `KIP-HOST-POLL ( now limit pump -- consumed )` | HOST sourceだけ。now非負、limit0..256。HOST-INPUTを上限まで呼び、空なら終了 |
| `KIP-NEXT-STAMP ( -- marker )` | 実行外、SCHED-REFRESH後にnative markerを算出 |
| `KIP-STAMP ( now last-at -- marker )` | 上記の純粋な範囲検査・算術。時刻やscheduler状態は変更しない |

source切替はnativeとHOSTの同時mixを許可しない。同じsourceの再選択は状態を作り直さない。native選択はKI-ATTACHを使って旧sinkを保存し、HOSTへ移る時はKI-DETACHで復元する。無効なnew sourceはold bindingを解除しない。source切替・pumpをCPU/scheduler callbackから呼ばない。KI reset後は旧pumpが世代不一致で拒否されるため、再INIT/再source選択が必要。

## nativeの受信marker

native pollは次を**イベントを読む前**に検査する。

- KI/KN/KHのreadyと借用先、保存KI世代、領域、source/busy。
- `KI-BINDING==input`、`input`に保存したhostの一致に加え、`KH>SINK==KI-SINK`。外部sink置換で入力通知が消える状態を検出する。
- limit>0ならKN-AVAILABLE?とscheduler refresh/marker範囲。

markerは採用済み[時刻方針](KEYBOARD_TIMING.md)どおり`max(SCHED-NOW, SCHED-LAST-AT+1)`。NOWは非負、LAST-ATは初期-1または非負。NOW/LAST-AT/算出markerがTIME-MAXに達する場合や不正範囲は、入力消費前に拒否する。同じpollの全KH aggregate edgeとresync差分へ同じmarkerを使い、実発生timestampや押下継続時間を創作しない。

markerはKI-MARK!へ設定してからKN-POLLする。Return/KPEnterのsource集約、短打両edge、snapshot差分は既存KH/KNの経路を通す。同時刻press/releaseの中間状態をCPUが読める保証はない。

HALT中もSCHED-RUNがHALT実行単位を進めれば仮想NOWが進む。ホストpollだけで仮想時刻を進めない。SCHED-STOP中やscheduler未実行でNOWが古い場合は、その止まった仮想時刻を基準に受信する。保留eventの配送はCONTINUE後であり、wallclockへ合わせてretimeしない。KIのstream単調性・SCHED順序検査も維持する。

## HOST-INPUTの公開時刻

HOST-INPUTの`(time code pressed present)`について、present=falseなら他3値を無視して終了。present=trueは**time>=0かつtime<=now**を明示検査し、codeをsupported KB-IDとしてKI-ADDへ渡す。ASCII/scanではない。返却timeはそのまま使い、native marker式で補正しない。

KI-ADD成功後にfrontのKB-KEY!を行う。frontは呼出し前に検査済み、IDはADDで検査済みなので、既存APIの通常動作ではこの後段に新しい引数エラーがない範囲である。providerが処理中に借用KBやcontextを破壊しないことが前提。重複状態でもrecordは省略せず、press/releaseを別に保存する。

HEADLESS providerは時刻順に取り出す。独自providerでも時刻逆行を許さず、KI-ADDがstream orderを検査する。nowを未来まで指定して先読みした場合、frontが未来の最新状態になってもbackendはevent配送に従う。

## 失敗と復旧

受信前の不正limit/now、source/owner/世代、marker overflowは消費せずclean reject。limit0でもsource/owner/引数は検査する。native pollの開始後、KH sinkでfull/order等が発生すればKI FAILED/STOP、既存KH/KNもFAILEDを保持し元errorを伝える。

HOST-INPUTからpresent=trueを得た後のinvalid time/ID/order/fullはrecord消費済みとしてKI FAILED/SCHED-STOP。前に成功した通知prefixは保持するが後続を配送しない。FIFOの復元、自動retry、front巻戻しはしない。providerが内部消費後にTHROWし得るため、provider呼出しのTHROWも保守的に同じ失敗として扱う。pump BUSYは必ず解除し、元errorを維持する。

失敗後はpump DETACH→KI-RESET→callerによるKH/KN/KB再初期化→KI-INIT→pump INIT/source選択とする。SCHED-CONTINUEだけではFAILEDを解除しない。global SCHED-RESETはKI文書の実行外detach/cancel手順に従う。

エラーは−9317 `KIP-STATE-ERROR`（mode/owner/世代/busy等）、−9318 `KIP-ARGUMENT-ERROR`（source/limit/領域）、−9319 `KIP-TIME-ERROR`（native算術/消費済みprovider時刻不正）。HOST nowの負数、KI/E/SCHED等は元errorを伝播する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/pump.fs
```

固定Sigma0.15.3で113 checks、0 failures。人工native queue/resync/Return集約/短打、batch固定stamp、class2同時刻後/初期-1/MAX境界、limit0、sink差替検出、all-up source切替と無効切替非破壊、HOST exact timestamp/空値無視/不正time/ID/逆順/full/provider例外/再入、HALT進行・STOP凍結、世代/CPU guardを検証した。実host physical入力や実ROM bootの確認ではない。

## 2679の結合検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/integration.fs
```

固定Sigma0.15.3で106 checks、0 failures。人工raw/HEADLESS入力を実際のKH→KI→scheduler→KIOへ通し、MAIN/SUBの実IN命令で確認した。native側はUSのA/@位置/caret/Insert-Yen/Delete-underscore/全矢印/Enter aliasを同batchに入れ、独立した16byte期待row表と全rowの実読出しを比較する。KPEnterを最後に離すまでReturnが保持され、resync全解放も時刻付き通知を経由する。実INでKI contextとKB全体が変化しないことも比較した。

HOST側は1752ns pressと5000ns releaseを明示時刻で渡す。未来frontを既済INへ漏らさず、後配送で過去のR.Aを修正せず、次の実INだけが更新後backendを読む。2contextの別KB-ID、port owner交換・他owner保持、KI再初期化後の世代拒否と明示reattachも同じ経路で検証した。

17件目でlocal16slotが満杯になる入力列では、消費済み失敗recordをFIFOへ戻さず、成功prefix16件はpendingのまま停止し、frontをCPUへfallbackしないことを確認した。明示detach/reset/全chain再初期化後の再入力を実INまで通した。observer差替の受信前拒否、provider再入のFAILED/guard解除、CLOCK/RTC/FRAME/PCM callback不変も確認する。

同一実行版でkeyboard全8試験8050 checks、time runner全7試験21169 checks、core runner（Z80/CPU context/I/O dispatch）2802 checks、計32021 checksが成功した。各processのexit0だけでなく完了行を照合した。2679では既存runtimeを変更していない。実GUI/実host時刻、実ROM、命令内の全bus順序を検証したものではない。
