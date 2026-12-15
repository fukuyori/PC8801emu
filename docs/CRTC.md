# uPD3301コマンドとパラメータ

`src/crtc.fs`の`PC88-CRTC`はcaller-ownedな状態とコマンドparserを提供する。参照したコマンド・bit定義から独自の状態配置とForth parserを作成したもので、MAME/QUASI88のソースやコメントの転載・逐語翻訳ではない。新規コードはMIT。

参照は固定[MAME upd3301.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp)と[upd3301.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.h)（BSD-3-Clause、Curt Coder / Angelo Salese）、固定[QUASI88 crtcdmac.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c)。QUASI88は相違の照合に用いた。この文書の採用動作は参照実装由来の初版方針で、実機で確認した結果ではない。

## APIと状態

呼出し側が`CREATE context /CRTC ALLOT`等で領域を確保し、`context CRTC-INIT`する。状態はcontextだけに持ち、隠れたactive deviceや既定の1台は作らない。初期化は領域をゼロにして識別子を設定するソフトウェア初期値で、実機power-on値やBIOSの標準formatを再現したものではない。機器初期化時には実際のformat列を設定する。

| API | スタックと動作 |
|---|---|
| `CRTC-INIT` | `( context -- )`。ソフトウェア状態の初期化 |
| `CRTC-COMMAND!` | `( byte context -- )`。port51H側のコマンド。byteの上位3bitでdecodeし、以前のパラメータ受信を打ち切る |
| `CRTC-DATA!` | `( byte context -- )`。port50H側のパラメータ。必要個数を越えた書込は無視し、診断数を増やす |
| `CRTC-STATUS@` | `( context -- byte )`。port51H側のstatus読出し。読出し前の値を返し、low4bitを消す |
| `CRTC-STATUS-PEEK` | `( context -- byte )`。副作用なしの診断読出し |
| `CRTC-DATA@` | `( context -- byte )`。未実装ライトペンのplaceholderとして0。パラメータ受信位置は進めない |
| `CRTC-PARAM@` | `( index context -- byte )`。index 0〜4の受理済みraw format |
| `CRTC-STATUS-SET` | `( bits context -- )`。将来の機器イベント用にlow4 statusをOR。CPUのI/O書込レジスタではない |

書込データは8bitへマスクする。有効なcontext領域の確保・寿命・アクセス可能性は呼出し側の責任。null/識別子未設定はCRTC-STATE-ERROR（−8880）、format index範囲外はCRTC-INDEX-ERROR（−8881）。

公開offsetは`CRTC>COMMAND/COUNT/EXPECTED/STATUS/MASK/REVERSE/CURSOR-ON/CURSOR-X/CURSOR-Y/IGNORED-DATA/UNKNOWN-COMMANDS/FORMAT`。セルは`context offset + @`、FORMATは5 bytesで保持する。COUNTは現在コマンドの受信済み個数、EXPECTEDは必要総数。受信完了後はCOUNT=EXPECTEDとなり、追加データを受理しない。新コマンドでは両方を初期化するが、既存formatやcursor位置を全消去しない。

## 採用コマンド

| byte群 | 必要データ | parserの動作 |
|---|---|---|
| 00H–1FH RESET | 5 bytes | VE/N/Eを消し、互換方針のbit7を立てる。formatは各byte受理時に更新 |
| 20H–3FH START | なし | bit0で反転、VEとbit7を立て、N/E/Uを消す |
| 40H–5FH MASK | なし | low2bitを保存。bit0=ME、bit1=MN。ME=0ではstatus=80Hとする |
| 60H–7FH READ LIGHT PEN | なし | LPを消す。ライトペン取得は未実装 |
| 80H–9FH CURSOR | 2 bytes | bit0で表示可否。Xは7bit、Yは6bitへマスク。非表示時も座標を保持 |
| A0H–BFH RESET INTERRUPT | なし | N/Eを消す |
| C0H–DFH RESET COUNTERS | なし | N/Eを消す。走査/DMA counter自体はまだない |
| E0H–FFH | なし | 未対応として診断数を増やし、statusを変更しない |

statusはVE=10H、U=08H、N=04H、E=02H、LP=01H。IRQ出力線、DMA underflow生成、垂直帰線によるE発生はまだ接続していない。STATUS-SETはそれらの入力境界として用意しただけで、実際のイベント生成を意味しない。

## formatのdecode

raw値を保持し、描画可能な上限をparserで仮定しない。

| getter | raw byteからの値 |
|---|---|
| `CRTC-COLUMNS` | `(p0 & 7FH)+2` |
| `CRTC-ROWS` | `(p1 & 3FH)+1` |
| `CRTC-SCANLINES` | `(p2 & 1FH)+1` |
| `CRTC-VBLANK-ROWS` | `(p3 >> 5)+1` |
| `CRTC-HBLANK-COLUMNS` | `(p3 & 1FH)+2` |
| `CRTC-DMA-CHAR?` | p0 bit7をflagへ |
| `CRTC-SKIP?` / `CRTC-CURSOR-MODE` | p2 bit7 / p2 bits6:5 |
| `CRTC-BLINK-COUNT` | `(p1 bits7:6 + 1)*16`というMAMEのcount decode。現在は進行させない |
| `CRTC-ATTRIBUTE-MODE` / `CRTC-ATTRIBUTE-SLOTS` | p4 bits7:5 / `(p4 & 1FH)+1` |

全getterは`( context -- value )`。ATTRIBUTE-SLOTSはencoded値で、属性なしmodeの有効数0やFIFO上限20へ補正した描画用値ではない。幅129、行64、未対応属性mode等も保持する。後続のDMA/描画側が有効範囲・対応形式を扱う。

## 参照間の差異と初版方針

MAMEはstatus readでlow4bitを消すが、QUASI88のreadは非破壊。bit7のRESET/START時設定とME=0でstatus=80Hにする副作用もMAME側の動作で、初版はこれらを採用する。bit7はMAME自身も未文書としており、実機仕様と断定しない。

QUASI88は幅を80以下、行数を20/24/25へ補正し、文字高さも行数から選ぶ。本parserはencoded値を保持する。cursorもQUASI88の非表示座標−1表現を使わず、MAME同様に表示可否とマスク済み座標を分ける。データreadはQUASI88の既定FFHではなく、未実装ライトペンを0として返すMAMEのplaceholderを採用する。

RESET命令とCRTC-INITは別。RESET命令は旧format・反転・cursor状態を全消去せず、現在の表示statusを変えて5 bytesを待つ。途中で別コマンドを受けた場合も、既に受理したformat byteは保持する。

## 検証範囲

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/commands.fs
```

固定ソースから作成したSigma実行版の`--version` 0.15.3を確認して試験する。人工データで5/2byte受信、途中切替、余分なbyte、8bitマスク、statusの破壊読出し・ME副作用、cursor表示/座標、raw範囲とcaller context非混在を検査する。256種類のコマンドを一方へ送り、もう一方の状態と領域前後のguardを比較する。

CPU I/O callbackの接続、DMA転送、属性展開、描画、blink進行、走査周期、scheduler・calendarとの接続は後続。ここでの成功はBASIC表示や実機画面の一致を示さない。
