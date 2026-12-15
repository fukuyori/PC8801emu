# PC-8801mkIISRキー行列

`src/keyboard.fs`の`PC88-KEYBOARD`は、caller-owned contextへactive-lowの16行×8bitを保持する独立Forth実装（MIT）。固定MAMEの行列という仕様事実を参照し、C++コードやhost key割当処理を転載・逐語翻訳していない。

host scanの集約・native入力・MAIN I/O・仮想時刻は別module。2689で90targetとUS momentary profileを追加したが、このKB moduleはvirtual状態setterだけであり、window/CPU/scheduler/HOST callbackを変更しない。物理かな/Caps toggleはKH側で2690により接続した。focus境界は2418へ分ける。

## 採用資料とactive-low

固定MAME Git `922fe7634458e210f17941c021cf597fa391323e`の[pc88_kbd.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.cpp#L63)と[pc88_kbd.h::read_direct](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.h#L15)を参照した。ファイル名はpc8001_kbd.cppではなくpc88_kbd.cpp。cppの入力はVA共用の都合でIP_ACTIVE_HIGHだが、parallel側read_directがread() XOR FFするためCPU側は押下bit=0、離したbit=1となる。

固定[pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L807)はI/O00..0Fをread_directへ割当て、基本構成にPC8801_KBDを使う。PC8801行列はPC8001の行0..9へA/Bを追加する。後年FHの追加C..EはmkIISRへ採用せず、C..FはFFに保つ。実機の電気特性やghostingを測定した結果ではなく、この固定referenceに基づく初版契約である。

## 仮想IDと基本対応表

**key ID = row×8 + bit番号**、範囲0..127。これはASCII/UnicodeやSigma USB scanではない。例えばKB-Aは17、ASCIIの65を渡すとKB-UPの位置になる。呼出し側はnamed KB定数または明示対応表を使う。対応表とsupport maskは読取専用として扱い、書き換えない。

次表は左からbit0..7。`未使用`はmkIISR行列へ割当てない位置である。かな/Capsもvirtual状態を直接設定できる。物理toggleはKH側でだけ処理する。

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
| 8 | HOME | UP | RIGHT | DEL-INS | GRAPH | KANA | SHIFT | CTRL |
| 9 | STOP | F1 | F2 | F3 | F4 | F5 | SPACE | ESCAPE |
| A | TAB | DOWN | LEFT | HELP | COPY | PAD-MINUS | PAD-SLASH | CAPS |
| B | ROLL-UP | ROLL-DOWN | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 |
| C..F | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 | 未使用 |

各supported名にはKB-接頭辞を付ける（例KB-A、KB-PAD0、KB-LEFT-BRACKET）。行0..AはFF、Bは03、C..Fは00のsupport maskで、合計90target。未使用bitは離した状態=1を返す。追加定数はKB-GRAPH/KANA/SHIFT/CTRL/STOP/F1..F5/HELP/COPY/CAPS/ROLL-UP/ROLL-DOWN。

記号名は物理キーのラベルであり、文字入力の生成APIではない。SHIFT等のbitは独立に設定できるが、別文字の合成、Kana/Caps toggle、repeatの生成はこのKB層では行わない。DEL-INSやHOMEの修飾時の働きも同じ物理switchの組合せとして後続で扱う。

固定sourceでは通常Returnとhost keypad Enterの両方がKEY1 bit7へ割当てられる。ここにはKB-RETURNという1IDだけを持つ。2645のhost adapterは複数host scan→同1IDの保持を集約し、一方だけのreleaseで他方まで消さない必要がある。基本matrix自体は入力源別の参照countを持たず、重複pressはidempotentである。

## APIと所有権

| API | 契約 |
|---|---|
| `KB-INIT ( keyboard -- )` | callerの`/KEYBOARD` bytesを初期化。全行FF。再INITも同contextだけをreset |
| `KB-SUPPORTED? ( id -- flag )` | 現在の90targetかを返す。範囲外/予約/未使用はFALSEで、状態を変更しない |
| `KB-POSITION ( id -- row mask )` | supported IDのrowとone-hot mask。範囲外/予約/未使用はエラー |
| `KB-KEY! ( id pressed keyboard -- )` | nonzeroを押下としてbitを0、0をreleaseとして1にする。他bitは保持 |
| `KB-PRESS ( id keyboard -- )` | 明示press。重複しても変化なし |
| `KB-RELEASE ( id keyboard -- )` | 明示release。元から離れていても変化なし |
| `KB-HELD? ( id keyboard -- flag )` | supported virtual bitがONか。読み取りのみ |
| `KB-ROW@ ( row keyboard -- byte )` | row0..15のactive-low byteを返す。I/O port maskはここで行わない |
| `KB-RELEASE-ALL ( keyboard -- )` | matrixを全FFへ戻す基礎helper。focus loss時に自動実行する機能ではない |

contextと他のbufferを重ねず、使用中は有効なまま保持する。immutable tableは共有し、各contextの16byteだけを分離する。全キーを同時に押せ、ghostingを人工的に付加しない。操作は逐次適用し、物理hardware debounceやイベント発生時刻はcaller側の責務とする。

エラーは−9190 `KB-STATE-ERROR`（null/magic不正）、−9191 `KB-KEY-ERROR`（ID範囲外/予約/未使用）、−9192 `KB-ROW-ERROR`（row範囲外）。検査が終わるまでmatrixを書き換えず、失敗時にcontext全体を保持する。9193/9194はこの部品では使用せず、9195..9199も使わない。

## 試験

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/basic.fs
```

2689の固定Sigma 0.15.3で3728 checks成功。全128 IDのsupport対応とreserved拒否、90target各々の正確なrow/bitと他15行保持、press/release/queryと重複操作、全supported同時押し後の個別release、英字・数字・テンキーnamed ID、上下左右の別行、通常/テンキーの独立、未使用FF、全解放、二context非混在、guard、無効引数時の全state保持を検査する。KB単体試験ではhost key、I/O命令、仮想時刻queue、物理実操作を扱わない。別のspecial.fsはmomentaryの複数sourceと実MAIN INまで人工検証する。物理toggleの人工試験はtoggle.fs、実操作とfocus policyは後続。
