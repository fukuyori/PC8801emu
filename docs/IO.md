# I/O振り分け

`src/io.fs` の `PC88-IO` vocabularyはMAIN/SUB別、IN/OUT別の256エントリ表を持つ。索引だけをportの下位8bitにマスクする。handlerへはCPUが渡した元の16bit portを渡し、データは8bitに揃える。

未登録INはFFHを返し、未登録OUTは何も変更しない。根拠は固定版[MAMEのmain_io](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L751)の`global_mask(0xff)`と`unmap_value_high()`を使う未割当ポートの扱い。この初版ではSUB側にも同じ既定値を採用する。未実装機器が実装済みであることを意味しない。

| API | スタックと動作 |
|---|---|
| `MAIN-IN!` / `SUB-IN!` | `( xt port -- )`。IN handler `( port -- byte )`を登録・差替え |
| `MAIN-OUT!` / `SUB-OUT!` | `( xt port -- )`。OUT handler `( byte port -- )`を登録・差替え |
| 上記へのxt=0 | そのポートと方向の登録を解除 |
| `IO-RESET` | 4表と記録を初期化し、以下の既存メモリportをMAIN表へ登録。記録は無効にする |
| `MAIN-IO-ATTACH` / `SUB-IO-ATTACH` | 対象CPUを選択し、CPUのport callbackへ振り分けを接続して保存 |

ロード時は`IO-RESET`のみ実行する。ROMの読込みやCPUの初期化、callback接続は行わない。起動時はROM準備→`MAIN-MEMORY-INIT`およびSUBの`CPU-INIT`→`IO-RESET`→両方のATTACHの順とする。CPU-INITはcallbackを既定値に戻すため、リセット後は再度ATTACHする。IO-RESETはCPU状態やメモリを初期化せず、接続済みcallbackを外さない。登録・解除はCPUを実行していない境界で行う。

| MAIN port | 登録済み操作 |
|---|---|
| OUT31H | `MAIN-GFX!` |
| IN/OUT32H | MISC-CONTROL読出し / `MAIN-MISC!` |
| IN/OUT70H | WINDOW-BANK読出し / `MAIN-WINDOW!` |
| IN/OUT71H | EXT-ROM-CONTROL読出し / `MAIN-EXT!` |
| OUT78H | データを無視して`MAIN-WINDOW+` |
| OUT5CH–5FH | データを無視し、port−5CHを`MAIN-GVRAM!`へ渡す |
| IN5CH | `MAIN-GVRAM-STATUS` |

SUB表の初期登録はない。IN31HのDIP、キーボード、表示制御、PIO等は未登録のまま。MAINのメモリhandlerは対象CPUの実行中に同じCPUのマッピングを更新できる。他CPUへの切替やCPU-RUNの再入は行わない。

## アクセス記録

記録は初期状態で無効。`TRUE IO-TRACE!` / `FALSE IO-TRACE!`で切り替え、`IO-TRACE-CLEAR`で消去する。無効化だけでは既存記録を消さない。完了したIN/OUTアクセスを、実装済み・未実装ともに記録する。handlerがTHROWしたアクセスは完了記録を追加しない。

`IO-TRACE-COUNT @`が件数。`index IO-TRACE@`は古い順に0始まりのrecordアドレスを返す。範囲外は−8830をTHROWする。容量は`IO-TRACE-CAPACITY`の64件で、満杯では最古の記録を上書きする。取得したアドレスは次の記録・消去まで有効とする。

各recordは`/IO-TRACE` bytes、以下の7セル。`record offset + @`で読む。

| offset | 内容 |
|---|---|
| `TRACE-CPU` | MAIN-CPUまたはSUB-CPUのcontextアドレス |
| `TRACE-PC` | handler呼出し直前のR.PC。命令先頭アドレスではなく、即値IN/OUTではオペランド読出し後 |
| `TRACE-CYCLES` | handler呼出し直前のCYCLES。handlerのWAIT加算前、port cycleの4T加算前 |
| `TRACE-PORT` | 元の16bit port |
| `TRACE-DIRECTION` | `IO-IN`=0、`IO-OUT`=1 |
| `TRACE-VALUE` | IN返却値またはOUTデータの8bit値 |
| `TRACE-HANDLED` | handler登録ありTRUE、なしFALSE |

CPU/PC/markerはhandler前に保存し、IN結果確定後に記録へ追加する。共通nsへの換算やスケジューラhookはまだ含まない。ROM内容や命令バイトを収集・出力せず、記録はメモリ上だけに保持する。

人工handler、ROMを使わない人工プログラムでの試験:

```powershell
sigma tests/io/dispatch.fs
```
