# 8255A PPI：mode0・mode1・mode2・BSR

`src/ppi.fs`はcaller-ownedな8255A状態をForthで構成した新規MITコード。[Intel 8255A/8255A-5 datasheet原本](https://www.mfa-8085.de/wp-content/uploads/2026/08/Datenblatt_8255A.pdf#page=5)の印刷3-104〜3-105、Figure6/7とmode0定義を参照した。出力はラッチ、入力は非ラッチ、A/Bは各8bit、Cは上位/下位4bitで方向を指定する。mode/BSRのbitという事実から独自APIを構成し、原本本文・図は転載しない。

固定MAME `922fe7634458e210f17941c021cf597fa391323e`の[i8255.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8255.cpp)（BSD-3-Clause、Curt Coder）はread/write/resetの比較用。コード・コメントの転載や逐語翻訳はしていない。mode1は同じIntel一次資料の印刷3-110〜3-112、Figure8〜12、mode2は印刷3-112〜3-114、Figure13〜16を参照した独自実装。mode0/1/2を公開APIから使用できる。人工pinによる制御語遷移・reset・例外境界は下記の回帰で確認した。

## 所有権とAPI

`PC88-PPI` vocabulary。callerは`/PPI` bytesを確保し、`PPI-INIT`する。現配置は32cells、64bit Sigmaで256bytes。複数contextを独立に保持でき、CPUやホストI/Oへ自動登録しない。

| API | スタックと契約 |
| --- | --- |
| `PPI-INIT` | `( ppi -- )` cold構築。全状態を初期化し、mode9BH、外部入力FFH、callbackなし |
| `PPI-RESET` | `( ppi -- )` mode9BH・出力/handshake状態をreset。外部入力とobserverは保持 |
| `PPI-WRITE` | `( byte reg ppi -- )` reg0=A、1=B、2=C、3=制御 |
| `PPI-READ` | `( reg ppi -- byte )` CPU側の読出し。mode0は状態を変えず、mode1入力とmode2 Aは入力latchを消費する |
| `PPI-INPUT!` | `( byte port ppi -- )` 外部が与える現在のpin入力、port0〜2 |
| `PPI-INPUT@` | `( port ppi -- byte )` 現在の外部pin値 |
| `PPI-OUTPUT@` | `( port ppi -- byte )` 内部出力latchの診断view |
| `PPI-DRIVE-MASK` | `( port ppi -- mask )` 実際に出力するbitを1にする |
| `PPI-DRIVE@` | `( port ppi -- value mask )` 出力bitと、未駆動bitをhighにした接続用値 |
| `PPI-CONTROL@` | `( ppi -- byte )` mode制御語の診断view |
| `PPI-INTR@` | `( port ppi -- bit )` A=0/B=1の現在のINTR、0または1。port2は不正 |
| `PPI-OBSERVE!` | `( xt ppi -- )` 後置callback。0で無効化 |

byteは8bitへmaskする。regは0〜3、portは0〜2だけを受理し、呼出し側がCPUのport addressをindexへ変換する。pointer・領域の寿命と重複はcallerが管理する。動作中callbackのxtをそのまま配布SAVESYSへ保存せず、起動時に再構築する。

## mode0とBSR

D7=1の制御書込みはmode設定。D6:5がgroupA、D2がgroupBのmode、D4/D1がA/B入力、D3/D0がC上位/下位入力を選ぶ。1=input、0=output。A/Bそれぞれmode0/1を受理し、D6=1はAのmode2を選ぶ。mode設定では同値の再書込みも全出力latch、入力latch、IBF、INTE、INTRを0、OBFのpin値を1に初期化し、外部入力とcallbackは維持する。mode書込み時点では外部のlow STB/ACKを再サンプルせず、次の`PPI-INPUT!`で評価する。

A/Bがoutputのときwriteをlatchへ保存し、readもlatchから返す。inputへのwriteは無視し、readは最新の外部pinから返す。Cのwriteは方向に関係なく全8bitの出力latchを保存し、readは各nibbleの方向に従ってlatchまたは外部pinを合成する。input CのBSRも内部latchは更新するが、input bitを駆動したとはしない。

D7=0はBSR。D3:1でCのbit0〜7を選び、D0がset/reset。D6:4は無視し、mode制御語は変更しない。mode1/2のINTEとの関係は次節以降の通り。

## mode1のpinと状態

| group・方向 | data | STB/ACK入力 | buffer状態出力 | INTR出力 | INTEのBSR bit | 自由なC bit |
| --- | --- | --- | --- | --- | --- | --- |
| A入力 | A入力latch | C4=STB | C5=IBF | C3 | C4 | C6/7、Bがmode0ならC0〜2 |
| A出力 | A出力latch | C6=ACK | C7=OBF | C3 | C6 | C4/5、Bがmode0ならC0〜2 |
| B入力 | B入力latch | C2=STB | C1=IBF | C0 | C2 | A側の設定に従う |
| B出力 | B出力latch | C2=ACK | C1=OBF | C0 | C2 | A側の設定に従う |

OBFはactive-lowの**pin値**を保存する。CPU writeで0、ACK lowで1。IBFはデータ捕捉後1、CPU read後0。STB/ACKのlow判定は`PPI-INPUT!`のたびに行い、STB low中は現在のdata pinをlatchへ取り込む。highへ戻った後はdata pinが変わっても保持する。CPUのread/writeはバス操作全体を1呼出しとして扱い、RD/WRの個別pinや伝搬遅延はモデル化しない。

入力INTRは`IBF AND INTE AND STB-high`、出力INTRは`OBF AND INTE AND ACK-high`。IBF/OBFだけが先に変わっても、low STB/ACK中はINTRが上がらない。BSRでINTEを変更するとその時点のpin・buffer状態で再評価する。CPU read/writeは対応するIRQを解除する。A/Bは独立し、両方をmode1にもできる。Aがmode1ならC3は常にINTRA専用で、Bがmode0でも自由bitへ戻さない。自由なC bitだけが元の上下nibble方向に従う。

CPUによるC readではhandshakeのstatusを合成し、STB/ACKの位置にはINTEを返す。`PPI-DRIVE@`はそれと異なり、STB/ACKを駆動せず、buffer状態・INTR・自由な出力bitだけをmaskに含める。C writeは内部の全8bit latchを更新するが、専用handshake pinを通常出力へ変更しない。

比較元との差異・採用方針は次の通り。

- 固定MAMEの`check_interrupt`はSTB/ACK highの条件を省略するが、ここではIntel Figure8/10と出力定義の条件を優先する。
- 固定MAMEのC readにあるB mode0の4bit合成とは異なり、A mode1のC3を専用に保つ。
- 入力のCPU read後に入力latchを0へ消去するのは固定MAME `read_mode1`に合わせた方針。一次資料による消費後data値の保証とはしない。low STBのままreadした場合も消去し、次の外部pin更新で再び捕捉する。
- BSRでINTR、IBF/OBFに対応するbitを直接set/resetする動作も固定MAMEとの互換方針。INTR bitの直接書込みはその値を保持し、その後のpin更新・関連buffer/INTE変更で上記論理式へ戻る。INTE以外へのBSRがすべての実チップで同じになるとの保証ではない。

CPU側reg3のreadbackは固定MAME同様にmode制御語を返す採用方針で、実チップの制御読出し値を保証しない。非接続の外部pin初期FFHと`DRIVE@`の未駆動highは再現可能な接続方針で、全実回路のpullup値を測ったものではない。実際のCPU readはINPUT!で設定した値を使うので、未駆動表示値と外部入力を混同しない。

## mode2の双方向A

Aのmode2はD6=1で選択し、D5・D4・D3はAの動作に影響しない。制御語のreadbackには書いたbit値を残す。Bはmode0またはmode1を独立に選べる。

| C bit | pinの用途 | CPU C read | BSRの対象 |
| --- | --- | --- | --- |
| C7 | OBF出力、active-low | OBF pin値 | OBF状態（比較元互換方針） |
| C6 | ACK入力、active-low | INTE1 | 出力側INTE1 |
| C5 | IBF出力 | IBF | IBF状態（比較元互換方針） |
| C4 | STB入力、active-low | INTE2 | 入力側INTE2 |
| C3 | INTRA出力 | INTRA | INTR状態（比較元互換方針） |

Bがmode0ならC0〜2だけが自由なI/Oとなり、D0で方向を選ぶ。Bがmode1ならC0〜2もBのhandshake専用となる。Cの出力maskは常にC7/C5/C3を含み、C6/C4を含まない。

CPUのA writeは出力latchを更新してOBFを0にする。D4がinputでも無視しない。AはACK lowの間だけ全8bitを駆動し、ACK highで全bitを解放する。入力latchは出力latchと別に保持し、STB lowで外部A pinを捕捉する。CPUのA readは入力latchを返してIBFと入力latchを消去するが、出力latchは変えない。外部から与えた`INPUT!`の値と自分の駆動値は自動合成しない。両側が同時にバスを駆動する競合の電気的解決はcallerの配線モデルの範囲。

INTRAは`(IBF AND INTE2 AND STB-high) OR (OBF AND INTE1 AND ACK-high)`。CPU readは入力側だけ、writeは出力側だけを更新するので、もう一方の有効な要求は残る。Intel Figure15にあるRD/WR条件はCPUバス操作の完了後を観測するAPIとして扱い、個別のRD/WR pulse幅は再現しない。INTE1/2はそれぞれ独立したBSR bitで変更・C read確認できる。入力latch消去とINTE以外へのBSRの比較元互換方針はmode1と共通。

## 通知・例外・再入

observerは`( value driven-mask port ppi -- )`。mode0/1で入力方向のA/Bへのwriteでは呼ばず、有効なA/B出力write、mode2 A write、C write、BSRで該当portを通知する。mode設定/resetは全内部状態をcommitしてからport0→1→2を通知する。mode1/2の入力pin更新で駆動状態が変わった場合はCを通知し、mode2でAの駆動値またはmaskが変わればA→Cの順で変更のあるportを通知する。ACK riseの解放はbyteがFFのままでもmask変更として通知し、同値のpin再設定だけでは通知しない。入力read・出力writeによるhandshake状態変更でもCを通知する。したがって入力readはmode1/2ではmutating APIで、同contextのobserverからの呼出しは拒否する。

callback時には新latch/controlが既に見える。callbackがthrowしてもcommit済み状態は戻さず、元エラーを伝える。mode設定のport0通知で失敗した場合、port1/2の通知は実行しない。mode2のpin更新でA通知が失敗した場合も、Cの内部状態は更新済みだがC通知は実行しない。callerが接続先を再同期するか、observerを直してresetし直す。任意の外部副作用のrollbackは提供しない。

同contextへのmutating API再入は`PPI-REENTRY-ERROR`（−9043）。INITも既存の有効contextならguardを検査し、初期化でガードを消して回避できない。通知中のread-only getterは可能だが、同contextのWRITE/INPUT!/RESET/INIT/observer変更・再通知をしない。別contextへ通知を渡す場合も、循環配線による同context更新が必要ならcallerが通知をqueueへ送る。callback正常終了・例外終了ともguardを解除する。

括弧付きnotify実体とraw offsetは内部実装・診断用で、callerがguard/controlを書き換えて契約を迂回しない。通知直前までのlatch・handshake・pin更新はcommit済みで、callback例外後も保持する。

状態/nullは−9040、不正port/regやD7なしの低水準MODE!は−9041。−9042の未対応mode用定数は予約として残すが、現在は全128個のD7=1制御語を受理する。validation失敗では旧contextを保ち、observerを呼ばない。データ出力commit後のobserver例外とは区別する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-mode0.fs
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-handshake.fs
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-mode2.fs
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-boundaries.fs
```

固定Sigma0.15.3（`.work/sigma-fixed/bin/sigma.exe`、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`）で人工pinだけを使い、mode0回帰57449 checks、mode1回帰36185 checks、mode2新試験45391 checks、計139025 checksが成功。独立した16方向表×全256値×3portでread/latch/driveを照合し、16方向×全128BSR値でbit単位変更・mode保持を確認した。mode2対応に伴い旧mode0試験のmode2拒否期待128 checksを削除し、その他の回帰を維持した。observer例外・同context WRITE/INIT/通知再入と、その後の正常復旧も維持する。

mode1ではA/B入力・出力各256値、STB low中の透過捕捉とrise保持、ACK low中のIRQ抑止とrise、INTE切替、CPU read/write、両groupのmode1混在、全64有効control×Cの256値・駆動maskとBSR、C3専用、reset・2context・getter検証・handshake通知の再入・例外後commit保持と復旧を確認した。全controlのBSR試験はgroupB bit1の引数欠落も検出し、修正後に通過した。リポジトリ直下と`tests`ディレクトリからそれぞれ実行し、相対INCLUDEも確認した。

mode2では全64 control×全128 BSRを独立status表で照合し、A入出力全256値、ACKによる駆動/解放、INTE1/2と入力・出力IRQの重なり、B mode1入力/出力との併用、通知順・同値入力・例外後commit保持・guard復旧・reset・2contextを確認した。3試験ともリポジトリ直下と`tests`から実行した。

`ppi-boundaries.fs`は1453752 checks、既存3試験との合計1592777 checksが成功。各試験はリポジトリ直下と`tests`から実行した。runtimeの追加修正は不要だった。

- 全128 source control→全128 target controlを、外部C pin=00/FFの2条件、計32768遷移で確認。遷移元には出力・pin・全bit BSRで状態を作ってから遷移し、独立したA/B方向・C専用pinの期待表と照合する。遷移先と同じ制御語の再設定も含む。
- 出力/入力latch、IBF/OBF、各INTE、INTRの初期化、外部pin・observerの保持、A→B→C通知値/mask/順序を確認。low STB/ACKをmode設定中に再評価せず、次の同値pin更新で捕捉する採用契約も固定する。
- 全128 control・C pin00/FFからのRESETと再INITを確認。RESETは外部pin/callbackを保持し、cold INITは外部pinFF/callbackなしへ戻す。
- mode通知のA/B/Cそれぞれで例外を発生させ、後続通知の中断・内部commit保持・guard解除・その後の復旧を確認。9種のmutating APIの同context再入拒否、read-only getterの不変性、別contextへの更新許可も確認する。
- 全128個のD7なし低水準MODE!、不正reg/port、12種公開操作へのnull/不正marker、byte正規化を検査。validation失敗時はcontext全bytesが不変で、guard領域も保持する。

この人工pin試験は電気的な伝搬遅延や全入力履歴の網羅を意味しない。8255同士の交差配線、CPU間イベント、実ROM通信、FDCやディスク起動は未確認。
