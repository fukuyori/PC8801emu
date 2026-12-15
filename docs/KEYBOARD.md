# PC-8801mkIISR基本キー行列

`src/keyboard.fs`の`PC88-KEYBOARD`は、caller-owned contextへactive-lowの16行×8bitを保持する独立Forth実装（MIT）。固定MAMEの行列という仕様事実を参照し、C++コードやhost key割当処理を転載・逐語翻訳していない。

2644は仮想matrix key ID→物理行列だけを扱う。Sigma入力adapterは2645、MAIN I/O・時刻付き通知は2646、modifier/kana/STOP/function等は2417、focus時のrelease政策は2418へ分ける。この段階ではwindow、CPU、scheduler、HOST callbackを変更しない。

## 採用資料とactive-low

固定MAME Git `922fe7634458e210f17941c021cf597fa391323e`の[pc88_kbd.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.cpp#L63)と[pc88_kbd.h::read_direct](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.h#L15)を参照した。ファイル名はpc8001_kbd.cppではなくpc88_kbd.cpp。cppの入力はVA共用の都合でIP_ACTIVE_HIGHだが、parallel側read_directがread() XOR FFするためCPU側は押下bit=0、離したbit=1となる。

固定[pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L807)はI/O00..0Fをread_directへ割当て、基本構成にPC8801_KBDを使う。PC8801行列はPC8001の行0..9へA/Bを追加する。後年FHの追加C..EはmkIISRへ採用せず、C..FはFFに保つ。実機の電気特性やghostingを測定した結果ではなく、この固定referenceに基づく初版契約である。

## 仮想IDと基本対応表

**key ID = row×8 + bit番号**、範囲0..127。これはASCII/UnicodeやSigma USB scanではない。例えばKB-Aは17、ASCIIの65を渡すとKB-UPの位置になる。呼出し側はnamed KB定数または明示対応表を使う。対応表とsupport maskは読取専用として扱い、書き換えない。

次表は左からbit0..7。`予約`は物理位置を把握しているが現在のAPIでは押せないもの、`未使用`は基本mkIISR行列へ割当てない位置である。

| row | bit0 | bit1 | bit2 | bit3 | bit4 | bit5 | bit6 | bit7 |
|---|---|---|---|---|---|---|---|---|
| 0 | PAD0 | PAD1 | PAD2 | PAD3 | PAD4 | PAD5 | PAD6 | PAD7 |
| 1 | PAD8 | PAD9 | PAD-MULTIPLY | PAD-PLUS | PAD-EQUALS | PAD-COMMA | PAD-PERIOD | RETURN |
| 2 | AT | A | B | C | D | E | F | G |
| 3 | H | I | J | K | L | M | N | O |
| 4 | P | Q | R | S | T | U | V | W |
| 5 | X | Y | Z | LEFT-BRACKET | YEN | RIGHT-BRACKET | CARET | MINUS |
| 6 | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
| 7 | 8 | 9 | COLON | SEMICOLON | COMMA | PERIOD | SLASH | UNDERSCORE |
| 8 | HOME | UP | RIGHT | DEL-INS | 予約GRPH | 予約KANA | 予約SHIFT | 予約CTRL |
| 9 | 予約STOP | 予約F1 | 予約F2 | 予約F3 | 予約F4 | 予約F5 | SPACE | ESCAPE |
| A | TAB | DOWN | LEFT | 予約HELP | 予約COPY | PAD-MINUS | PAD-SLASH | 予約CAPS |
| B | 予約ROLL-UP | 予約ROLL-DOWN | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 |
| C..F | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 |

各supported名にはKB-接頭辞を付ける（例KB-A、KB-PAD0、KB-LEFT-BRACKET）。行0..7は全bit、8は0F、9はC0、Aは67、B..Fは00が現在のsupport maskで、合計75キー。予約位置も常に離した状態=1を返す。

記号名は物理キーのラベルであり、文字入力の生成APIではない。SHIFT等による別文字の合成、Kana/Caps toggle、repeatの生成は行わない。DEL-INSやHOMEの修飾時の働きも同じ物理switchの組合せとして後続で扱う。

固定sourceでは通常Returnとhost keypad Enterの両方がKEY1 bit7へ割当てられる。ここにはKB-RETURNという1IDだけを持つ。2645のhost adapterは複数host scan→同1IDの保持を集約し、一方だけのreleaseで他方まで消さない必要がある。基本matrix自体は入力源別の参照countを持たず、重複pressはidempotentである。

## APIと所有権

| API | 契約 |
|---|---|
| `KB-INIT ( keyboard -- )` | callerの`/KEYBOARD` bytesを初期化。全行FF。再INITも同contextだけをreset |
| `KB-SUPPORTED? ( id -- flag )` | 現在の75キーかを返す。範囲外/予約/未使用はFALSEで、状態を変更しない |
| `KB-POSITION ( id -- row mask )` | supported IDのrowとone-hot mask。範囲外/予約/未使用はエラー |
| `KB-KEY! ( id pressed keyboard -- )` | nonzeroを押下としてbitを0、0をreleaseとして1にする。他bitは保持 |
| `KB-PRESS ( id keyboard -- )` | 明示press。重複しても変化なし |
| `KB-RELEASE ( id keyboard -- )` | 明示release。元から離れていても変化なし |
| `KB-HELD? ( id keyboard -- flag )` | supported物理switchが押されているか。読み取りのみ |
| `KB-ROW@ ( row keyboard -- byte )` | row0..15のactive-low byteを返す。I/O port maskはここで行わない |
| `KB-RELEASE-ALL ( keyboard -- )` | matrixを全FFへ戻す基礎helper。focus loss時に自動実行する機能ではない |

contextと他のbufferを重ねず、使用中は有効なまま保持する。immutable tableは共有し、各contextの16byteだけを分離する。全キーを同時に押せ、ghostingを人工的に付加しない。操作は逐次適用し、物理hardware debounceやイベント発生時刻はcaller側の責務とする。

エラーは−9190 `KB-STATE-ERROR`（null/magic不正）、−9191 `KB-KEY-ERROR`（ID範囲外/予約/未使用）、−9192 `KB-ROW-ERROR`（row範囲外）。検査が終わるまでmatrixを書き換えず、失敗時にcontext全体を保持する。9193/9194はこの部品では使用せず、9195..9199も使わない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/basic.fs
```

固定Sigma 0.15.3で3249 checks成功。全128 IDのsupport対応とreserved拒否、75キー各々の正確なrow/bitと他15行保持、press/release/queryと重複操作、全supported同時押し後の個別release、英字・数字・テンキーnamed ID、上下左右の別行、通常/テンキーの独立、未使用FF、全解放、二context非混在、guard、無効引数時の全state保持を検査する。host key、I/O命令、仮想時刻queue、focusや物理キーボード実操作はまだ接続していない。
