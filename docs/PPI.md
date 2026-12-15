# 8255A PPI：mode0・BSR

`src/ppi.fs`はcaller-ownedな8255A状態をForthで構成した新規MITコード。[Intel 8255A/8255A-5 datasheet原本](https://www.mfa-8085.de/wp-content/uploads/2026/08/Datenblatt_8255A.pdf#page=5)の印刷3-104〜3-105、Figure6/7とmode0定義を参照した。出力はラッチ、入力は非ラッチ、A/Bは各8bit、Cは上位/下位4bitで方向を指定する。mode/BSRのbitという事実から独自APIを構成し、原本本文・図は転載しない。

固定MAME `922fe7634458e210f17941c021cf597fa391323e`の[i8255.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/i8255.cpp)（BSD-3-Clause、Curt Coder）はread/write/resetの比較用。コード・コメントの転載や逐語翻訳はしていない。現段階はmode0とBSRのみ。mode1/2は後続2586、全pin/reset回帰は2587の範囲で、未対応modeをmode0として動かすことはしない。

## 所有権とAPI

`PC88-PPI` vocabulary。callerは`/PPI` bytesを確保し、`PPI-INIT`する。現配置は32cells、64bit Sigmaで256bytes。複数contextを独立に保持でき、CPUやホストI/Oへ自動登録しない。

| API | スタックと契約 |
| --- | --- |
| `PPI-INIT` | `( ppi -- )` cold構築。全状態を初期化し、mode9BH、外部入力FFH、callbackなし |
| `PPI-RESET` | `( ppi -- )` mode9BH・出力/handshake状態をreset。外部入力とobserverは保持 |
| `PPI-WRITE` | `( byte reg ppi -- )` reg0=A、1=B、2=C、3=制御 |
| `PPI-READ` | `( reg ppi -- byte )` CPU側の読出し。mode0では状態を変えない |
| `PPI-INPUT!` | `( byte port ppi -- )` 外部が与える現在のpin入力、port0〜2 |
| `PPI-INPUT@` | `( port ppi -- byte )` 現在の外部pin値 |
| `PPI-OUTPUT@` | `( port ppi -- byte )` 内部出力latchの診断view |
| `PPI-DRIVE-MASK` | `( port ppi -- mask )` 実際に出力するbitを1にする |
| `PPI-DRIVE@` | `( port ppi -- value mask )` 出力bitと、未駆動bitをhighにした接続用値 |
| `PPI-CONTROL@` | `( ppi -- byte )` mode制御語の診断view |
| `PPI-OBSERVE!` | `( xt ppi -- )` 後置callback。0で無効化 |

byteは8bitへmaskする。regは0〜3、portは0〜2だけを受理し、呼出し側がCPUのport addressをindexへ変換する。pointer・領域の寿命と重複はcallerが管理する。動作中callbackのxtをそのまま配布SAVESYSへ保存せず、起動時に再構築する。

## mode0とBSR

D7=1の制御書込みはmode設定。D6:5がgroupA、D2がgroupBのmode、D4/D1がA/B入力、D3/D0がC上位/下位入力を選ぶ。1=input、0=output。mode0の16方向組合せを受理し、mode1/2なら変更前に未対応エラー。mode設定では同値の再書込みも全出力latchとhandshake予約状態を初期化し、外部入力とcallbackは維持する。

A/Bがoutputのときwriteをlatchへ保存し、readもlatchから返す。inputへのwriteは無視し、readは最新の外部pinから返す。Cのwriteは方向に関係なく全8bitの出力latchを保存し、readは各nibbleの方向に従ってlatchまたは外部pinを合成する。input CのBSRも内部latchは更新するが、input bitを駆動したとはしない。

D7=0はBSR。D3:1でCのbit0〜7を選び、D0がset/reset。D6:4は無視し、mode制御語は変更しない。mode1/2のINTE等との関係は後続実装で扱う。

CPU側reg3のreadbackは固定MAME同様にmode制御語を返す採用方針で、実チップの制御読出し値を保証しない。非接続の外部pin初期FFHと`DRIVE@`の未駆動highは再現可能な接続方針で、全実回路のpullup値を測ったものではない。実際のCPU readはINPUT!で設定した値を使うので、未駆動表示値と外部入力を混同しない。

## 通知・例外・再入

observerは`( value driven-mask port ppi -- )`。入力方向のA/Bへのwriteでは呼ばず、有効なA/B出力write、C write、BSRで該当portを通知する。mode設定/resetは全内部状態をcommitしてからport0→1→2を通知する。readだけで通知は生まない。

callback時には新latch/controlが既に見える。callbackがthrowしてもcommit済み状態は戻さず、元エラーを伝える。mode設定のport0通知で失敗した場合、port1/2の通知は実行しないので、callerが接続先を再同期するか、observerを直してresetし直す。任意の外部副作用のrollbackは提供しない。

同contextへのmutating API再入は`PPI-REENTRY-ERROR`（−9043）。INITも既存の有効contextならguardを検査し、初期化でガードを消して回避できない。通知中のread-only getterは可能だが、同contextのWRITE/INPUT!/RESET/INIT/observer変更・再通知をしない。別contextへ通知を渡す場合も、循環配線による同context更新が必要ならcallerが通知をqueueへ送る。callback正常終了・例外終了ともguardを解除する。

括弧付きnotify実体とraw offsetは内部実装・診断用で、callerがguard/controlを書き換えて契約を迂回しない。将来handshake用に入力latch、IBF/OBF、INTE/INTRを予約しresetするが、mode0段階で動作するものとして公開しない。

状態/nullは−9040、不正port/regやD7なしの低水準MODE!は−9041、未対応modeは−9042。validation失敗では旧contextを保ち、observerを呼ばない。データ出力commit後のobserver例外とは区別する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/ppi-mode0.fs
```

固定Sigma0.15.3で人工pinだけを使い、57673 checksが成功。独立した16方向表×全256値×3portでread/latch/driveを照合し、16方向×全128BSR値でbit単位変更・mode保持を確認した。input非ラッチ、mode/reset、observer引数、2context、guard、未対応mode全112語の失敗時全状態不変も確認。observer例外・同context WRITE/INIT/通知再入と、その後の正常復旧も試験した。

ここでは8255同士の交差配線、CPU間イベント、mode1/2、実ROM通信、FDCやディスク起動は未確認。
