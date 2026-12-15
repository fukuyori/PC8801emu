# US物理入力の確認demo

基本キーは2667、F8 GRAPHとF8+Aは2699、Shift/かな/Caps/その他特殊キーは2716、左右Ctrl単独と同時保持は2717で利用者の実操作ログを確認済み。2691で特殊キー対応、2698でGRAPHをF8へ移すデモへ更新した。現行は93scan/90targetで、左右Shift/Ctrl、F8 GRAPH、機能キー、かな/Capsの保持を表示する。人工試験、native能力照会、実キー操作を区別する。ROMやBASIC文字出力の確認画面ではない。

## 現行の特殊キー確認手順

```powershell
pwsh -File scripts/show-keyboard.ps1 -Frames 3600 -DelayMs 16 -TimeoutSeconds 300 -LogPath .work/keyboard-f8-user.log
```

ウィンドウをクリックし、次の順で操作する。行は左の十進表示、bitは上の0〜7。momentaryキーは押下中green、離すとgray。かな/Capsは押して離してもgreenを保持し、次の押下・解放でgrayへ戻る。

1. F8を押して離す。row8/bit4（ID68、GRAPH）がgreen→grayとなる。F8を離した後はONを保持しない。
2. F8を保持してAを押し、A→F8の順で離す。GRAPHとrow2/bit1（ID17、A）が独立に点灯・消灯する。
3. 左右Altはエミュレータ側で未割当。GRAPHの確認に使わない。RAWにAltが届く場合も、そのpress/releaseでGRAPH/CTRLを変更しない。
4. 左右Shift、左右Ctrlを二入力源の順序（左を保持→右も押す→左だけ離す→右を離す）で確認する。片方だけのreleaseではgreenを維持する。SHIFTはrow8/bit6 ID70、CTRLはrow8/bit7 ID71。
5. F6を押して離すと、かなrow8/bit5 ID69がONを保持する。もう一度押して離すとOFF。F7もCaps row10/bit7 ID87で同じ切替になる。
6. 次表のmomentaryキーを押して離す。最後に全momentaryを離し、かな/CapsをOFFへ戻してからXで閉じる。frame上限でも自動終了する。

| host key | target row/bit、ID |
| --- | --- |
| F8 (GRAPH) | row8/bit4、ID68 |
| F1〜F5 | row9/bit1〜5、ID73〜77 |
| F11 (STOP) | row9/bit0、ID72 |
| F12 (COPY) | row10/bit4、ID84 |
| End (HELP) | row10/bit3、ID83 |
| PageUp (ROLL DOWN) | row11/bit1、ID89 |
| PageDown (ROLL UP) | row11/bit0、ID88 |

F8のRAW scanは65、Shiftは225/229、Ctrlは224/228。各scanにkind1/2の対があることを確認する。F8を使えばsummaryは`graph-max-sources=1`となる。Shift/Ctrlを両側保持すれば`shift-max-sources=2`、`ctrl-max-sources=2`となり、片方のreleaseではAGG releaseを出さず、最後のreleaseでだけvirtual OFFとなる。

かな/CapsのAGGは物理upではなくvirtual ON/OFFを示すため、physical source count0でもvirtual held1が正常にあり得る。最後に両方OFFへ戻した場合はID69/87もheld0となる。snapshotは既知のかな/Capsを保持し、失われたtoggle回数を復元したとは扱わない。終了直前の入力はXの後に処理される保証がないので、releaseを済ませてから閉じる。

利用者報告で左右AltがChatGPTの操作と衝突したため、2698でGRAPH用の割当を外した。これはエミュレータの入力mapの変更で、ホスト側のAlt操作を無効にするものではない。F8単独とF8+Aの実キー操作は、下記2699のログで確認した。

現行の期待能力照会は`KEY SUPPORT mapped=93 supported=93 unsupported=0`。unsupportedがある場合はscan/targetを記録し、文字入力で代用しない。最終summaryのfailed/host-busy/native-busy、CLEANUPのowner/binding/open/cleanup-error/last-errorが0、RUNNER EXIT code0を確認する。自動runnerの末尾`physical-key-input=not-verified`は実操作を自動判定しないという意味で、利用者の確認結果は別に記録する。

## 2716のShift・かなCaps・特殊キー実操作（2026-12-15 20:56 JST）

利用者が提示したUTC `11:56:47.6738539Z`開始の実行を根拠とする。固定Sigma0.15.3/SHA256一致、mapped93/supported93/unsupported0。後続のCtrl専用操作で同じ`.work/keyboard-special-rest-user.log`が上書きされたため、以下の値はチャットへ提示済みの旧実行ログによる。

Shiftは左225/右229の各単独押下・解放と、左を保持→右も押下→左release→右releaseを記録した。ID70 row8/bit6は合計press3/release3、shift-max-sources2。一方のreleaseで他方の保持を消すAGGは発生せず、最後のreleaseでOFFとなった。

F6/KANA69とF7/CAPS87は、それぞれphysical down/upを2回記録した。最初のdownでvirtual ON、physical upでは保持、2回目downでvirtual OFFとなり、各virtual press1/release1/最終held0。OFF通知時のsources1は押した瞬間の物理状態であり、toggleの仕様に合致する。

F1〜F5（ID73〜77）、F11 STOP72、F12 COPY84、End HELP83、PageUp ROLL-DOWN89、PageDown ROLL-UP88のpress/releaseを確認した。F4は2組、それ以外は各1組で、全90targetが最後held0だった。

raw38/aggregate32、resync0、dropped-log0、failed/host-busy/native-busyは0。closed、frames1349、submitted1350/painted1350、elapsed66070ms、exit0、全CLEANUP値0。Ctrlのscan224/228はこの実行にはなく、ctrl-max-sources0なので、このログでCtrlを確認済みとはしない。個々のセル色の目視結果は明示報告されていない。

## 2717のCtrl入力と表示の切り分け・左右入力の再確認

利用者は「Ctrlは右だけしか反応しない」と報告した。その後、メインが読んだ同LogPathの最新実行（UTC `12:04:32.3517668Z`）には左Ctrl224の4組、右Ctrl228の2組のpress/releaseがあり、すべて同じID71 row8/bit7へON/OFFを通知していた。raw12/aggregate12、ctrl-max-sources1、全error/busy/cleanup0、closed、frames292、submitted293/painted293、elapsed16616ms、exit0だった。保存コピーはGit除外の`.work/keyboard-ctrl-before-hold-20261215T120948000.log`。

この初回記録だけでは両側同時保持を確認できなかった。原因を推測して割当やruntimeを変更せず、左右が同じセルを操作する仕様と、左右各2秒・両側保持の手順を伝え、別LogPath `.work/keyboard-ctrl-user.log`で再確認した。

利用者提示および保存ログを照合した再試験はUTC `12:13:45.6449675Z`開始、固定Sigma0.15.3/SHA256一致、mapped93/supported93/unsupported0。左224単独、右228単独でそれぞれID71 row8/bit7のON/OFFを記録した。続く両側操作の実順序は右down→左down→左up→右upで、途中の左upではvirtual OFFせず、最後の右upでだけOFFとなった。

raw8/aggregate6、CTRL virtual press3/release3/held0、ctrl-max-sources2、全90targetが最後held0。closed、frames463、submitted463/painted461、elapsed24684ms、exit0。resync/dropped-log/failed/busy/全CLEANUP値は0だった。これにより左右単独入力と二入力源集約を受け入れた。runtime修正は行っていない。

これは入力記録の判定であり、左Ctrlの色の目視結果は明示報告されていない。当初の表示差の原因を特定・修正したとは主張しない。終了時のpaintedがsubmittedを2件下回ることも、全frameの実画面表示を確認済みとする根拠にはしない。

## 2699の利用者によるF8実操作ログ（2026-12-15 20:22 JST）

利用者が`pwsh -File scripts/show-keyboard.ps1 -LogPath .work/keyboard-f8-user.log`を実行し、入力記録と終了summaryを提示した。同じ保存ログもメインが照合した。固定Sigma0.15.3/SHA256は後述と一致し、mapped93/supported93/unsupported0だった。

F8(scan65)の単独press/releaseでID68 row8/bit4がON/OFFした。続くF8保持中にA(scan4、ID17)がpress/releaseし、その後F8がreleaseした。raw6/aggregate6、GRAPHはpress2/release2、Aは各1、graph-max-sources1。全90targetが最後held0となり、F8を離した後のGRAPH保持やAの取り残しはなかった。

reason=closed、frames665、submitted666/painted666、elapsed34089ms、exit0。dropped log/FAILED/host busy/native busyはすべて0、CLEANUPのowner/binding/open/cleanup-error/last-errorもすべて0だった。runner末尾のphysical-key-input=not-verifiedは自動判定の範囲を示す固定表示で、利用者が行った入力の受領を打ち消すものではない。

この結果はF8単独/F8+Aのnative入力と終了処理の確認である。画面色の目視結果は明示的には報告されていない。Shift/Ctrl最大sourceはともに0で、かな/Capsや他の追加特殊キーの操作もこのログにはないため、2700で別に確認する。次の実操作では`.work/keyboard-special-rest-user.log`など別のLogPathを指定し、このF8証拠を上書きしない。

## 2698のF8変更後の実行証拠

固定Sigma0.15.3でkeyboard全10試験8964 checks、人工demo127 checksが成功した。demoは46raw→34virtual edge、Shift/Ctrl最大source2、GRAPH最大source1を確認した。人工Alt両側のpress/releaseではGRAPH/CTRLが変化せず、F8単独とF8+AでだけGRAPHのON/OFFを記録する。かな/Capsなど他の割当は維持した。

CheckOnlyはwindow-open0/mapped93/targets90、exit0。native30frames/16msは4.580秒、mapped93/supported93/unsupported0、submitted31/painted31、cleanup/error全0で正常終了した。raw0なのでF8の実キー操作・視認の証明ではない。ログはGit除外の`.work/keyboard-f8-check-only.log`と`.work/keyboard-f8-native-root.log`へ保存した。その後の実操作結果は上記2699に記録した。

## 2691当時の実行証拠（Alt割当の旧版）

固定Sigma0.15.3、SHA256は後述と同じ。人工demo試験は124 checks、失敗0。追加44rawを1batchで処理し、34virtual edge、左右3modifierの最大source2、かな/CapsのON/OFF、全90targetの最終行列FF、GRAPHセルgrayを確認した。これは人工providerによる試験である。

CheckOnlyはwindow-open0/mapped94/targets90、exit0。初回にGRAPHICS vocabulary切替後のKD-MAPPED解決が失敗したため、ALSO/PREVIOUSで元の検索順を保つ式へ修正し、再実行して成功した。引数は変更せず、実際のGet-Help -Fullも確認した。

nativeは30frames/16ms/timeout30秒、4.351秒で正常limit終了。mapped94/supported94/unsupported0、submitted31/painted31、cleanupとerrorは全0だった。raw0なので実キー操作や画面視認を確認した証拠ではない。Computer Use helperは再初期化後もnative pipeのos error2で接続できなかったため、実操作は上記手順で2697へ残す。ログはGit除外の`.work/keyboard-special-check-only.log`と`.work/keyboard-special-native-root.log`に保存した。

## 旧版76scanの起動確認（2026-12-15）

固定Sigmaで600frames/33ms/timeout90秒を実行し、42.421秒でreason=limit・frames600・submitted601/painted601・exit0を確認。mapped76/supported76/unsupported0、FAILED/BUSYとcleanupはすべて0だった。helperはnative pipe接続のos error2となり、再試行・kernel再初期化でも復旧しなかったため実キー操作は行っていない。raw/resync/aggregateはすべて0で、能力照会と描画の成功を入力成功として扱わない。

input provider復元の修正後も30frames/16msを実native経路で再実行し、4.025秒で正常limit終了、submitted31/painted31、cleanup全0を確認した。mockは53 checks成功。当時未実施だった実キーによるA/記号/代替キー/Enter集約と表示視認は、後述の2667で利用者が確認した。実行ログはGit除外の`.work/keyboard-native-root.log`と`.work/keyboard-native-final-root.log`へ保存した。

```powershell
pwsh -File scripts/show-keyboard.ps1 -Frames 1800 -DelayMs 16 -TimeoutSeconds 180
```

固定Sigma0.15.3とSHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`を、log作成・demo子process起動前に検査する。表示はexplicit nativeで、fallbackはない。runnerは別のconsoleを作らず、標準出力を既存consoleと`.work/keyboard-demo.log`へ保存する。LogPathは毎回上書き。`-Sigma`による明示パス、`-Frames`1..3600、`-DelayMs`0..250、`-TimeoutSeconds`1..300（既定180秒）を指定できる。frame数とdelayはfpsや実時間を保証しない。Windowsメインのnative測定では600frame/33ms指定が42.421秒で正常終了したため、処理時間を含めて余裕のあるwatchdogを設定する。

640×400のウィンドウをクリックして入力先にする。左の十進0..15がPC88 matrixのrow、上の0..7がbit。セルは解放時gray、押下時green。数字は独自の3×5人工字形で、ROM/font assetは使用しない。予約・未使用bitもgrayで表示する。色はキー状態の表示であり、PC88の表示画面やBASIC文字出力ではない。

## 確認する操作

次表は基本キーの確認項目。各キーを押してから離し、対応セルがgreen→grayへ戻ることを確認する。追加修飾キーの確認は冒頭の手順を使う。

| US側のキー | 期待するPC88 row/bit、ID |
|---|---|
| A | row2/bit1、17 |
| [ | @位置：row2/bit0、16 |
| = | caret位置：row5/bit6、46 |
| Insert | Yen代用：row5/bit4、44 |
| Delete | underscore位置代用：row7/bit7、63 |
| 上 / 右 / 下 / 左 | row8/bit1 ID65、row8/bit2 ID66、row10/bit1 ID81、row10/bit2 ID82 |
| Return / KPEnter | 共にrow1/bit7、15 |

Returnを押したままKPEnterも押し、Returnだけ離す。この間は同じセルがgreenを維持し、KPEnterを最後に離すとgrayへ戻る。logの`return-max-sources=2`が二入力源の保持を示す。テンキーのないキーボードではKPEnter確認を未実施として記録する。

Xで閉じると途中終了する。最大frame数でも自動終了する。loopは各frameでclose counterをSHOWより先に検査し、閉じたwindowを再表示しない。Xを押した後に入力を処理する保証はないので、キー確認はXの前に終える。focus loss時の自動解放は後続2418であり、このdemoでは追加しない。

## logの読み方

- `KEY SUPPORT`はwindowを開いた後にprofileのmapped scan（現行94）へ`SCAN-SUPPORTED?`を照会した結果。`KEY UNSUPPORTED`は不足scanとtarget IDを列挙する。unsupportedを文字入力で代用しない。これは能力照会で、実押下の証明ではない。
- `KEY READY`は初回frame送信後のsubmitted/painted counterを記録する。画面の視認を意味しない。
- `KEY RAW scan=... kind=...`はSigma KEY-EVENT経由の記録。kind1=press、2=release、3=resync。`KEY RESYNC`はKEY-RESYNCの32byte snapshotをKNへ渡したことを示す。snapshot内容はlogへ列挙しない。
- `KEY AGG`はKHの更新後observer。matrix ID、row/bit、down0/1、source countを出す。Returnの二つ目の押下・途中解放ではaggregate edgeを出さないため、rawと件数が一致するとは限らない。
- `KEY TARGET`は90 IDのvirtual ON/OFF数（press/release）と終了時held。短い押下が描画間に終わってもlog/counterで確認できる。`KEY SUMMARY`はraw/resync/aggregate数、Returnと左右modifierの最大source数、FAILED/BUSY診断を残す。
- 詳細raw/resync/aggregate logは合計512recordが上限。その後も入力とcounterは継続し、`dropped-log-records`へ省略数を加える。最終90target行・summary・cleanupは別の固定量で出す。
- `KEY CLEANUP owner=0 binding=0 open=0 cleanup-error=0`と`KEY DONE`、process exit0が正常終了の条件。元のHOST-FRAME callbackは所有条件に従って復元する。他のHOST callbacksは変更しない。

例外時は元errorを伝播し、windowのCLOSEを試みてcleanup結果を記録する。入力例外のsticky FAILEDと解除済みguardはsummaryに残す。cleanupそのものが失敗した場合は成功扱いにしない。runner timeoutではprocessを停止し、**Forth側cleanup未確認**と記録する。

## 旧版の人工検査と未確認範囲

```powershell
.\.work\sigma-fixed\bin\sigma.exe scripts/check-keyboard-demo.fs
pwsh -File scripts/show-keyboard.ps1 -CheckOnly -LogPath .work/keyboard-check-only.log
```

2666当時の固定Sigma0.15.3でmock53 checks、0 failures（現行2691は冒頭の124 checks）。人工KEY-EVENT queue→KN→US profile→matrix、press/releaseとReturn集約、resync snapshot、gray/green pixel、frame上限、X相当のclose counter、描画例外・入力例外のcleanup/FAILED/guard、log上限を確認した。CheckOnlyはwindowを開かず人工matrix描画と子process/log処理を確認し、`window-open=0`だった。

PREPARE/CheckOnlyはKNの入力DEFERを変更しない。実DEMO経路のATTACHで以前のKN-NEXT/KN-RESYNCを保存して記録wrapperへ設定し、正常終了・元error・CLOSE失敗のいずれでもDETACHする。各DEFERがまだ自分のwrapperの場合だけ以前のproviderを復元し、途中の別ownerによる置換は保持する。mockはこの復元、別置換保持、cleanup失敗後の明示CLOSE再試行も確認した。

demoは専用process内で使う。通常実行ではwrapperの下流がSigmaの実KEY-EVENT/KEY-RESYNC、mockでは人工queueである。汎用アプリへ読込んで既存入力chainを置き換える用途にはしない。

Windowsメインはnativeで600frame、mapped76/supported76、painted601、正常limit終了とcleanup全0を確認した。raw0でphysical操作は行っていない。これらは実キーの押下・解放や画面視認の証明ではない。USキー全76scan、押下・解放、OS配列差、X操作、focus/IME、Shift/CTRL、BASIC出力を確認済みとはしない。その後の2667の実操作結果は次節に記録した。

## 利用者の実US入力確認（2026-12-15 18:11〜18:13 JST）

利用者がUS-PHYSICAL demoを操作し「動作した」と回答、同じ固定Sigma版・SHAの実行ログを提示した。mapped76/supported76/unsupported0。A→ID17、[→16、=→46、Insert→44、Delete→63、左/上/右/下→82/65/66/81は、それぞれpress1/release1/held0。Return40とKPEnter88はID15へ集約され、press6/release6/held0、最大source数2だった。40を離しても88のreleaseまでaggregate releaseが出ない列も確認できる。

RAW38件、aggregate30件、resync0、log drop0。終了時は全75対象のheld0、failed/host-busy/native-busy0。Xによるclosed終了でframes1532、submitted1533/painted1531、owner/binding/open/cleanup-error/last-errorすべて0、exit0、RUNNER COMPLETE、実行時間78.454秒を確認した。描画counter差から最終全frameのphysical presentation完了を推定しない。

2667の代表キー・押下解放・二入力源集約・表示視認・X終了の確認条件を満たす。全76scanの実機操作やresync発生、focus/IME、Shift/CTRL、BASIC文字入力をこの記録で確認済みとするものではない。runnerのphysical-key-input=not-verifiedは自動判定の限界を示す固定表示で、利用者の実操作証拠は本節へ別に記録する。
