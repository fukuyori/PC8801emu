# 標準モードのテキスト描画

`src/text.fs`の`PC88-TEXT`は、[ANK 8×8](CHARACTERS.md)、[CRTC状態](CRTC.md)、[raw行DMA](TEXT_DMA.md)を接続し、640×200/400のテキスト専用surfaceを作る。1pixel=1byte、0=背景、1=文字の単色マスク。palette/RGBAや画面全体の合成結果ではない。新規ForthコードはMITで、参照ソースの転載・逐語翻訳ではない。

## 対応範囲と根拠

固定[MAME pc8001_base_state::draw_text](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp#L113)はPC-88でも使う共通文字表示処理。40桁ではraw位置sxの奇数を捨て、偶数位置のコードをsx×8から横2倍で表示する。先頭40コードを連続して使う方式ではない。24KHz側ではANKの行を縦2倍にし、glyphの8/16 scanlineより後を空白として扱う。

本段階は次の標準組合せに限定する。columnsとheightは機器側から明示する表示モードで、CRTCのencoded columnsとは別。height=400をここでは24KHz側の縦倍率に対応させるが、走査周波数・frame周期を生成するAPIではない。

| 表示桁数 | CRTC raw columns | 行数 | surface高さ | CRTC scanlines/文字 | ANK有効行と余白 |
|---|---|---|---|---|---|
| 40/80 | 80 | 20 | 200 | 10 | 8行＋背景2行 |
| 40/80 | 80 | 25 | 200 | 8 | 8行 |
| 40/80 | 80 | 20 | 400 | 20 | 各行2倍の16行＋背景4行 |
| 40/80 | 80 | 25 | 400 | 16 | 各行2倍の16行 |

CRTC側は既存契約どおりencoded値を保持する。描画側でraw columns≠80、rows≠20/25、上表以外のscanlines、skipline有効を明示的に拒否する。24行等を20/25行へ丸めず、将来実ROMが別geometryを使う場合はログを根拠に拡張する。

属性、色、反転、cursor、blink、半図形、GVRAM合成は未実装。対応しない装飾を再現済みとは扱わない。

## APIと所有権

| API | スタックと動作 |
|---|---|
| `TEXT-INIT` | `( ank crtc dma rowbuffer rowcapacity frame framecapacity context -- )`。`/TEXT` bytesのcaller-owned領域へ関連付けを設定 |
| `TEXT-MODE!` | `( columns height rowbytes context -- )`。columns=40/80、height=200/400、既知のraw rowbytesを設定 |
| `TEXT-DRAW` | `( context -- complete )`。DMAで取得して描画。要求する全行が揃えばTRUE、DMA不足ならFALSE |
| `TEXT-FRAME@` | `( context -- addr bytes )`。row-major surface。stride=640、bytes=640×height |

ANK/CRTC/DMAは事前初期化する。rowbufferとframeは呼出し側のbyte領域で、contextや機器状態、ROM、MAIN/Text RAM、fontと重複させない。ポインタ先の寿命・実容量は呼出し側が管理する。TEXT-INITはMODEを未設定にし、TEXT-MODE!を呼ぶまで描画できない。FRAME@の返却先は次のDRAWで更新されるため、必要なら呼出し側へコピーする。

rowbytesは80以上、rowcapacity以下。CRTCから受ける80コードを先頭に置き、その後のbytesはDMAで取得するが現在は解釈しない。例えば80コード＋属性40 bytesならrowbytes=120を渡す。ここでCRTC属性形式から行長を推測しない。40桁でも80コード分を取得し、表示に使うのは0,2,…,78の位置。

公開offsetは`TEXT>ANK/CRTC/DMA/FRAME/CAPACITY/COLUMNS/HEIGHT/ROW-BYTES/ROWS-DRAWN/COMPLETE/ROW-DMA`。ROW-DMAには独立のraw行取得contextを埋め込む。ROWS-DRAWNは今回描いた行数で、最後の部分行も含む。COMPLETEは全surface完成のflag。表示無効時は転送0行の背景surfaceとして完成する。

## 前検査・消去・部分結果

MODE設定の範囲・buffer容量、DRAW時のgeometryと現在の容量を検査する。表示有効時にはfontの準備状態、最初に使うDMA typeもframeを書き換える前に検査する。これらの失敗では、以前のframe全bytes、TEXT状態、DMA状態を保持する。

前検査を通ったDRAWでは有効surface全体を0に消し、その後に各行を取得・描画する。毎回DMAの現在アドレスから新しいbytesを読むので、呼出し側が次frame用DMAを再設定した後にDRAWすると、変更したDRAMが反映される。過去の行/FIFOから描画結果を使い回さない。

DMA不足では取得できたコードのprefixだけを描き、残りのpixelと以後の行は0のままFALSEを返す。行buffer内に以前のbytesが残っていても取得長を越えて読まない。CRTC Uはraw行取得の契約に従って立つ。

描画開始後のautoload type変更等で例外になった場合は、完了済み行を保持し、失敗行以降は背景のままとする。Uを立てて元の例外を返し、COMPLETEはFALSE。DMA進行を巻き戻さない。埋込ROW-DMAは個別の契約に従い、最後に成功した行、またはその行内で完了したprefixを保持する。失敗した行の全bytesがあるとは扱わない。

VE=0では安全なsurface設定・容量の確認後に背景へ消しTRUEを返す。未使用fontのreadyやDMA typeを理由に失敗させず、DMAを進めない。新しいUや画面終了E、割込、帰線を生成しない。

## エラー

- `TEXT-STATE-ERROR`（−8960）: null/未初期化context等。
- `TEXT-GEOMETRY-ERROR`（−8961）: 未対応モード、rowbytes<80、raw geometry/skipline不一致。
- `TEXT-CAPACITY-ERROR`（−8962）: frameまたはrow bufferの容量不足。
- `TEXT-ARGUMENT-ERROR`（−8963）: INITのnull引数、負容量等。

ANKやraw DMAの失敗は元のエラーを伝える。caller領域の実アドレス範囲や重複までは判定しない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/text.fs
```

固定ビルドSigma 0.15.3で人工fontと人工DRAMを使う。8モードの全1536000pixelを期待値へ比較し、40桁の偶数raw code、横2倍、400行の縦2倍、scanline余白、最後の行・桁、容量外の未使用tailとguardを確認する。属性bytesを含む120byte行でDMAの行strideも確認する。

DRAM変更後の再描画、奇数codeの40/80表示差、VE無効の全体消去、geometry/capacity/font/DMA前検査時のframe不変、DMA不足の部分行、次行の不正reload時の既完了行保持を検査する。実ROM、実機画面、CRTC FIFOの正確な時間動作は未検証。
