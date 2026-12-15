# 描画backendのCRTC・DMA状態

`src/video-state.fs`の`PC88-VIDEO-STATE`は、CPUが使うfrontと描画が使うbackendを分けるための独立した状態部品。独自Forth実装（MIT）。既存[CRTC](CRTC.md)と[DMA](DMA.md)のAPIを呼び、C++実装の転載・逐語翻訳は行っていない。

今回2616はraw操作のreplayまで。通知pool・CPU port hook・同期・frame sinkにはまだ接続していない。実機の別チップや追加レジスタを表すものではなく、命令粒度のCPU先行を扱うエミュレータ内部の所有権である。

## 所有権と初期化

callerは`/VIDEO-STATE` bytesを確保する。内部に`/CRTC`と`/DMA`のbackendを埋め込み、frontの2つのcontextは参照として借用する。frontとstate、両方の機器contextは互いに重ならない有効領域を維持する。frontとstateが重なるINITは拒否する。context検査はnull/magic等の既存機器契約であり、任意の無効なプロセスアドレスを安全に読み出せる保証ではない。

| API | 契約 |
|---|---|
| `VBK-INIT ( front-crtc front-dma state -- )` | 両frontと領域を検査後、状態を初期化してfrontをbackendへコピー。初回世代0、認識済みstateの再INITは世代+1 |
| `VBK-RESET ( state -- )` | 保存frontから明示的に再seedし世代+1。機器resetの際にcallerがfrontを初期化してから呼ぶ |
| `VBK-CRTC@ ( state -- crtc )` | 埋込backend CRTCを返す。TEXT/clockは後続でこちらを借用する |
| `VBK-DMA@ ( state -- dma )` | 埋込backend DMAを返す。TEXT-DMAは後続でこちらを進める |
| `VBK-COLUMNS@ ( state -- columns )` | backend OUT30 bit0から40/80を返す |
| `VBK-MONO? ( state -- flag )` | backend OUT30 bit1の真偽。現段階では描画へ接続しない |

INIT/RESETのOUT30ラッチは0（40桁・color選択）というsoftware baseline。引数にfrontラッチがないため、global MAIN-PORT30-LATCHを勝手に読み取らない。frontが既に別値なら、callerがその値を`VBK-REPLAY`のOUT30として明示seedする。後続wrapperが時刻・世代と共に扱う。

通常のreplayやDMA転送ではfront全体をbackendへコピーしない。frameが進めたDMA address/count/TCを、その後のCPU書込が古いfront snapshotで巻き戻すことを防ぐ。backendはfrontの操作を順に適用しながら、独自に進行する。

## Raw操作

`VBK-REPLAY ( value port direction state -- )`は低8bit portと、`VBK-IN=0`／`VBK-OUT=1`を受ける。OUT valueは低8bitへ正規化する。両backend contextとport/directionを検査してから、1操作だけを行う。

| port | IN | OUT |
|---|---|---|
| 30 | 対象外。SYSTEM DIPはこの部品の所有外 | backend表示制御ラッチ |
| 50 | CRTC data（現実装は0） | CRTC parameter |
| 51 | CRTC statusと低flag clear | CRTC command |
| 60..67 | DMA register readと共有byte phase | DMA register writeと共有byte phase |
| 68 | DMA status readとTC clear | DMA mode、byte phase reset等 |

結果stackは固定で出力なし。`VBK>LAST-RESULT`へINでbackendが返したbyte、OUTでは正規化したbyteを保存する。INのvalue引数は既にfrontが返したbyteを記録から渡せるが、backendのread結果を強制するためには使わない。readの副作用はbackendの実状態に適用する。

操作のvalue/port/directionは呼出し元が確定した不変の値を渡す。replay時に現在のfrontを参照して操作を再構成しない。frontが既に将来のmask/cursor/DMA設定へ変わっていても、その設定を混ぜない。通知recordの保存・世代照合・class順・取消しは後続2617、CPU INの既返却値とbackendの同期契約は2618で実装する。

DMA-STEPは通常のDMA APIを埋込backendへ呼ぶ。replay自身は転送を実行せず、RAMを読み書きせず、CPUやschedulerを動かさない。無効transfer encodingもレジスタへ保持し、転送時の既存DMA検査に委ねる。

## 失敗と世代

エラーは−9110 `VBK-STATE-ERROR`、−9111 `VBK-ARGUMENT-ERROR`、−9112 `VBK-GENERATION-ERROR`。CRTC/DMAのエラーは元の値を伝える。未対応port/directionや無効な両contextは書込前に拒否し、LAST-RESULTを含むbackend全体を保持する。

GENERATIONは再INIT/RESETでも巻き戻さず、signed64最大時は更新前に拒否する。これはbackendの再seedを識別する独立世代であり、clockの世代と同一だと仮定しない。後続wrapperが明示bindingとして対応付ける。

standalone stateは実行guardやqueueを持たない。callerがreplayとDMA転送を逐次実行し、借用中のcontextを消去しない。reset前には後続wrapperで旧通知・frame eventを停止し、front/backend/clockの世代を再bindしてから再開する必要がある。この段階ではSCHED-RESETやCPU I/Oへの自動結線を保証しない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/video-state.fs
```

固定Sigma 0.15.3で890 checks成功。全256値のOUT30、CRTC RESET/START/cursor/mask/status clear、DMA全registerと共有read/write phase、status TC/UPDATE、address wrap、途中転送後のlow/high書込とcount保持、TCSTOP、ch3再設定後autoloadを検査する。

front両contextが全byte不変、2 backend非混在、frontが先行変更されても捕捉済み引数だけを適用すること、進行済みDMAを含む無効操作時の全state保持、二番目context不正時の初期化原子性、reset再seed/世代上限も確認する。実ROM、実CPU port列、画面pixel、frame時刻、frontへの同期はこの試験の範囲外。
