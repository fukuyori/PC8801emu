# Physical scanの集約とvirtual行列状態

`src/keyboard-host.fs`の`PC88-KEYBOARD-HOST`は、hostのphysical scanを[基本matrix ID](KEYBOARD.md)へ変換し、入力源ごとの押下を集約する独立Forth実装（MIT）。2653は共通mapと純粋なevent処理まで。選択済US物理profileは[別module](KEYBOARD_US_DECISION.md)で明示選択する。Sigma native poll/resyncは2654、MAIN I/O・時刻付きqueueは2646へ分ける。

文字列/INKEY/Unicodeからキーを推測しない。window、GUI、CPU、scheduler、HOST callbacksを開始・変更しない。focus時に勝手に全解放する政策もここでは追加しない。

## 固定Sigmaで確認した入力契約

Sigma Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`、`.work/sigma-fixed-source`の[graphics.fs](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/graphics/graphics.fs#L797)は、SCAN-INPUT?、SCAN-SUPPORTED?、SCAN-HELD?、KEY-EVENT、KEY-RESYNCを公開する。physical scanはUSB keyboard usage page07の0..255で、KB-IDやASCIIとは別である。

KEY-EVENTは`( -- scan kind true | false )`、kind1=press、2=release、3=resync。空時はFALSE1値だけである。[words_graphics.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/words_graphics.zig#L96)ではKEY-RESYNCの出力は32byte、各scanはbyte(scan/8)のbit(scan mod8)へLSB-firstに対応する。

[physical_keys.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/physical_keys.zig)は重複down/releaseをedge履歴へ加えず、overflow後はsnapshot採用までresync要求を保持する。2653はこれらを実際にはpollせず、同じscanとpress/release値を人工入力して検証する。resync kind3はKH-EVENTへ渡さず、2654の専用経路で扱う。

nativeのJIS追加scan135/137や各OS mapは固定[physical_key_map.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/physical_key_map.zig)等で確認した。COMMONは配列非依存のままとし、選択済US profileで記号・修飾・特殊キーを明示割当てする。native変換表の転載・移植はせず、公開scan番号とKB行列というfactsから明示profileを構成する。

## COMMON map

共通QWERTY位置の英数・基本control・矢印・テンキーだけを使う。US/JISやIMEの自動検出ではない。対応は64 scan、重複Returnを除く63 matrixキーである。

| host scan | target |
|---|---|
| 4..29 | KB-A..KB-Z |
| 30..38、39 | KB-1..KB-9、KB-0 |
| 40、88 | 共にKB-RETURN |
| 41、42、43、44 | ESCAPE、DEL-INS、TAB、SPACE |
| 74 | HOME |
| 79、80、81、82 | RIGHT、LEFT、DOWN、UP |
| 84、85、86、87 | PAD-SLASH、PAD-MULTIPLY、PAD-MINUS、PAD-PLUS |
| 89..97、98 | PAD1..PAD9、PAD0 |
| 99、103、133 | PAD-PERIOD、PAD-EQUALS、PAD-COMMA |

45..56の記号、135/137、Delete/Insert等の代用、modifier/kana/STOP/F/help/copy/caps/rollはこのmapでは未割当て。未知scanを文字で補完したり、SHIFT合成で代用したりしない。profile mapは256byte、255が未割当て、その他はsupported KB-IDとする。context内のheld bitmapは未割当てscanも追跡するが、そのscanはmatrixを押さずobserverも呼ばない。

## APIと所有権

callerは`/KEYBOARD-HOST` bytesと初期化済みKEYBOARDを分離して用意する。mapは不変のCOMMON表を共有するか、callerの256byteを借用する。借用mapを使用中に書き換えない。host/matrix/mapを重ねず、有効なまま保持し、単一の入力chainとして逐次更新する。

| API | 契約 |
|---|---|
| `KH-COMMON-MAP@ ( -- addr bytes )` | COMMONの読取専用256byte表。コピーまたは借用できるが書き換えない |
| `KH-INIT ( keyboard host -- )` | 指定matrixを全解放、hostのheld/count/FAILED/observerをresetしCOMMONを選択。callback中は拒否。US profileも明示再選択が必要 |
| `KH-MAP ( scan host -- id flag )` | 0..255のscanを明示mapで変換。未割当ては0 FALSE、id0はflagTRUEなら有効 |
| `KH-MAP! ( map bytes host -- )` | 256byte全値を検査して借用。全held scan（未対応も含む）0、全source count0、matrix全FF、idle/非FAILEDを要求 |
| `KH-EVENT ( scan kind host -- )` | scan0..255、kind1/2だけを受理。per-scan状態とaggregate countを更新 |
| `KH-TOGGLE? ( id -- flag )` | KANA69/CAPS87かを返す。物理入力層の分類でありKBの状態setterを変更しない |
| `KH-SINK! ( xt host -- )` | postcommit observer `( KB-ID pressed host -- )`を設定。0はなし。callback中/FAILED時は拒否 |
| `KH-HELD? ( scan host -- flag )` | 入力源scanの状態をquery。未割当ても含む |
| `KH-COUNT@ ( id host -- n )` | supported KB-IDへ現在寄与するscan数 |
| `KH-KEYBOARD@ ( host -- keyboard )` | 借用matrixを返す |
| `KH-ALL-UP? ( host -- flag )` | held/count/matrix全体がreleasedか |
| `KH-FAILED? ( host -- flag )` | observer等のpostcommit失敗をquery |

map値は255または現在のsupported KB-IDに限り、予約IDを使わない。入力scanは256通り、countはcellで保持するため、人工mapで全scanが同じ1IDへ寄与しても256を表せる。native USBの予約/error usageに物理edgeがあることを意味する試験ではない。

momentaryのobserverはfront KB更新後に呼び、physical countの0→1でpress、1→0でreleaseだけを渡す。Return40を押してKPEnter88も押すとcount2だがpressは1回。40を離してもmatrixは押下を保ち、88も離したときだけreleaseする。重複down/同じsourceのduplicate releaseは状態もedgeも増やさない。

momentaryの短打をpoll後の最終matrix snapshotへ潰さないため、pressとreleaseは両方observerへ渡す。現在の値に時刻を合成するAPIではなく、2646が受信markerを付けてqueueへ接続する。observerを途中で取り替える場合、既存押下を自動再送しないのでcallerが新しいconsumerの初期状態を整える必要がある。

## かな・Capsの保持とresync（2690）

US profileのF6scan63→KB-KANA69、F7scan64→KB-CAPS87を接続した。physical held/countとvirtual行列bitを区別する。toggleはKHの物理入力層だけで行い、KB-KEY!/KI-ADD/backend配送/HOST-INPUTはvirtual状態の直接設定を維持する。

aggregateの最初のdown（physical count0→1）で既存virtual bitを反転する。repeat、既downの別alias追加、すべてのupはvirtualを反転せず、observerも増やさない。observerのpressedは反転後のvirtual値であり、physical count!=0とは一致しない。たとえばvirtual OFFの通知時でも、今押したphysical sourceのcountは1である。

KH-SNAPSHOT!はcallerのold16byteへ旧matrixを保存し、physical bitmap/countとmomentary matrixを再構築した後、旧Kana/Capsの2bitを復元する。snapshot内のtoggle downはphysical countへ数えるが、virtual反転は発生させない。snapshotで失われたpress回数・順序を復元したり、OS側Caps Lockの状態を推測したりしない。保持中のsourceはupを経た後の新downで初めて反転する。

all-up snapshotはmomentaryをreleaseしつつ既知virtual latchを維持するため、focus境界の明示的な物理解放にも使える。ただしこのmoduleがfocusを自動検出するわけではない。cold KH-INITは両latchもOFFへ戻す。KB-RELEASE-ALLは全virtual解除APIであり、単純なfocus解放の代用にしない。

KH-ALL-UP?とprofile/source切替はmatrixも検査するので、Kana/Caps ONならphysical全releaseでも拒否する。切替前にもう一度physical down/upしてvirtual OFFへし、時刻付き通知も配送してpending0へ揃える。HEADLESSはTRUE/FALSEでvirtual ON/OFFを直接指定し、同じTRUE連投で反転しない。

layoutは変えず、source bitmap32byte/count128cells、既存old16byte workspaceのままである。snapshotは通知前にfront全体をcommitする。途中observerがthrowした場合、virtual latch保持と更新済みmomentary frontを巻き戻さず、既存FAILED/成功prefix保持/元error伝播へ進む。resyncだけで通知失敗を再送・回復したとはしない。

## 例外・再入・再初期化

エラーは−9193 `KH-STATE-ERROR`（null/magic、busy、FAILED、不整合、押下中map変更等）、−9194 `KH-ARGUMENT-ERROR`（scan/kind/map/領域不正）。事前検査の引数エラーではhost/matrixを保持し、FAILEDを立てない。基本KBのエラーは元の値を伝える。

observerは更新後のmatrix/count/held/last scanをqueryできる。mutationはBUSYで拒否し、未処理のまま伝われば元エラーを保持してFAILEDにする。LAST-ERRORはその値。callback guardは必ず解除するが、更新済みのfront/source状態を巻き戻さない。

FAILED後はEVENT、MAP!、SINK!等のmutationを拒否する。queriesは可能。snapshotを取り直しても、通知失敗したedgeは既に同じfront状態であるため再送されるとは限らない。したがって**resyncだけで失敗chainが回復したとは扱わない**。

callerは旧consumerや時刻queueを停止し、入力chainとKBをKH-INITで明示的に再初期化し、profile/observerを再設定してから再開する。INITが全解放するのは引数で指定したmatrixであり、別の古いmatrixの寿命や解放はcallerが管理する。新しいnative snapshotを初期化後に採用する接続は2654以降で行う。focus lossで自動INITする機能ではない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/host.fs
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/basic.fs
```

固定Sigma0.15.3でhost557 checks、90targetへ拡張したbasic3728 checks成功。COMMONの全scan保持・英数字固定対応・punctuation未割当て、Return/KPEnterの両順序とsource count、短打両edge、重複無通知、未割当てscan保持、custom map aliases、全scan→1IDの上限、mapの全値/長さ/領域/全all-up条件、postcommit observer query、例外sticky FAILED、mutation再入拒否、明示reinit、2context分離と不正入力の全state保持を検査した。

native入力はこの試験で開始せず、実キーボードのphysical press/release、US/JIS配列、OS別の各usage取得、focus挙動は未検証。Sigma側sourceでAPIと番号を確認したことと、実deviceで取得したことを区別する。

2690追加の`tests/keyboard/toggle.fs`は固定Sigma0.15.3で100 checks成功。複数alias・repeat・upで反転しないこと、virtual ON時のphysical count0、unknown snapshot down不反転、up後新down、両latchを保つfocus all-up、source/profile切替拒否、KIから実MAIN IN、HEADLESS同TRUE非反転、postcommit observer error、local満杯とsnapshot通知途中の成功prefix/FAILEDを人工検証した。US profile94scan/90targetの期待更新を含むkeyboard全10試験は8959 checks成功。実操作デモは2691、実特殊キー操作の確認は2697へ分ける。

追加reviewではOFF反転時のobserver throw後もvirtual OFF・physical count1/held TRUEとFAILEDを保持すること、CAPSのunknown snapshot→両alias release→新down→実INを対称に確認した。
