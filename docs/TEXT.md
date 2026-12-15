# 標準モードのテキスト描画

`src/text.fs`の`PC88-TEXT`は、[ANK 8×8](CHARACTERS.md)、[CRTC状態](CRTC.md)、[raw行DMA](TEXT_DMA.md)、[属性decoder](TEXT_ATTRIBUTES.md)を接続し、640×200/400のテキスト専用surfaceを作る。1pixel=1byte、背景0、文字色はpalette index 0〜7（B/R/Gの3bit）、初期色は白7。色0の文字も背景と同じ0になる。RGBAやGVRAMとの合成結果ではない。従来の単色出力1は白7へ意図的に変更した。

palette planeに加えて、dotがあるpixelを1とする不透明bitmaskを持つ。色0の文字も1、空白は0であり、合成側はmask=1ならpalette plane、0なら下の画像を使う。palette値0だけでは黒と透明を判定できない。固定MAMEは[pc8801.cppのscreen_update](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L295)でtext bitmapを整数0で消し、dotにはpalette penを書いて、整数0を透過色として重ねる。[palette.hのrgb_t](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/lib/util/palette.h#L37)はRGBの3引数生成時にalpha=255を入れるので、黒penの0xff000000と透過0は異なる。本実装のmaskはこの区別を保持する独自の表現で、bitmask自体は実機メモリ形式ではない。

dot生成・装飾優先順位・半図形mask・FIFO上限は固定MAMEからのForth移植でBSD-3-Clause、caller-owned状態/API/検査はMIT。ソースheaderと[全文ライセンス](../LICENSES/BSD-3-Clause-MAME.txt)を保持する。実機で測定した仕様とは区別する。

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

## 属性と描画順

CRTC属性mode0は白黒属性、mode1は属性なしの白、mode2は色/装飾ラッチを持つcolor mode。3〜7は未対応として描画開始前に拒否する。mode0/2では80codeに続く属性pairだけをdecoderへ渡す。CRTCはencoded pair数1〜32を保持する一方、描画側の有効pair数は最大20とする。固定[MAME upd3301.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L371)が明示的に20へ制限し、固定[QUASI88 crtcdmac.c](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L244)も同じ上限を持つことに基づく。encoded値を書き換える補正ではない。

DRAWごとにdecoderのframeを初期化する（color=E8、decoration=0）。行を全80slotへ展開してから40桁の奇数glyphを捨てる。奇数slotの色・装飾の変化も、次の偶数glyphや次行へ伝わる。行跨ぎ保持、先頭位置の値ずれ、sentinel、供給pair末尾のvirtual80方針は[属性decoder](TEXT_ATTRIBUTES.md)の契約に従う。

装飾のbit0=secret、bit1=文字blink、bit2=reverse、bit4=upperline、bit5=lowerlineを適用する。color modeの半図形指定はcolor byte bit4、白黒はdecoration bit7。colorはcolor byte bit7:5（白黒時は7）で、未定義bitの意味を追加しない。

基本の描画順は固定MAMEのdraw_textと同じく、ANK/半図形のtile生成→secretで0→表示中block cursorならFF XOR、そうでなければblink属性かつhidden phaseなら0→upper/lowerlineでFF→属性reverseと全画面RVVが異なる場合にFF XOR。upperlineは文字cellの最初、通常lowerlineは最後のphysical scanlineで、secret/blink/cursor処理より後に適用する。採用したunderline cursorの対象cellだけは、後述のLOWER toggleと縦倍化を適用する混成方針。reverseとRVVはANKの余白scanlineにも効き、色番号の変更ではなくdotの反転である。GVRAM合成runtimeは未実装。

半図形はコードのbit0〜3が左半分、bit4〜7が右半分を表し、上から4段。200行では1段2scanline、400行では4scanlineとなる。固定MAMEのmaskは段番号を4で折り返すため、20行モードのcell余白も背景にはせず先頭段へ戻る。この採用挙動をpixel試験で固定し、実機保証とは扱わない。通常ANKの余白は従来どおり0で、装飾だけがその後に作用する。

## Cursorと明示phase

`TEXT-PHASE!`でcursor-visibleとattr-hiddenを別々に渡す。両方とも0以外はTRUEへ正規化する。INITの初期値はcursor-visible=TRUE、attr-hidden=FALSE。DRAWはphaseを変えず、仮想時刻・host時計・frame数から自動生成しない。CRTC時刻とblink周期によるphase生成は後続タスクで接続する。

cursorのON/X/Yは既存CRTC command/fieldsから読み、raw slotと行が一致するcellを対象にする。画面外なら描画せず、40桁では奇数raw位置のcursorもglyphと共に捨てる。mode0/2はphaseと無関係に常時表示、mode1/3はcursor-visible=TRUEの間だけ表示する。点滅を無効にするbitと、cursorをONにするcommand bitは別である。block cursorは表示中に文字blinkによる消去を受けない。underline cursorはblockのif分岐へ入れず、文字blinkで消去した後もeffective LOWERによる下線を描く。

4encoded modeの対応は次のとおり。

| CRTC cursor mode | 意味 | 本段階 |
|---|---|---|
| 0 | 非点滅underline | 実装、cursor phaseを無視 |
| 1 | 点滅underline | 実装、cursor phaseで表示/非表示 |
| 2 | 非点滅block | 実装、cursor phaseを無視 |
| 3 | 点滅block | 実装、cursor phaseで表示/非表示 |

modeの意味は固定[MAME upd3301.cppのRESET parameter2](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L328)と[QUASI88のbit6/bit5解釈](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L227)で一致する。ただし固定MAMEはm_cを保存するだけで[draw_scanline](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L625)で形状や非点滅modeを区別していない。本実装のmode2常時表示はQUASI88の非点滅選択とも照合した方針で、MAME全modeの完全再現とは扱わない。

underlineは2026-12-15にレモンが選んだQUASI88互換方針で実装した。参照は指定ローカルcheckoutに一致する[waitingmoon/quasi88固定19898729564def241def40c663c4d78759dad203](https://github.com/waitingmoon/quasi88/tree/19898729564def241def40c663c4d78759dad203)。[crtcdmac.cのcursor属性XORとglyph LOWER](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/crtcdmac.c)および[screen-vram-full.hのLINE400](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/screen-vram-full.h)で確認した仕様事実を、Cの転載・逐語翻訳をせず独自Forthへ実装している。

表示中のunderline cursor対象cellだけ、LOWERを`元LOWER XOR TRUE`へ置き換える。effective LOWER=1ならcell末尾の200pixel時1scanline、400pixel時2scanlineをFFにする。元LOWER=1なら下線装飾が消え、元glyphが復元される。pixelを強制0にする処理ではないので、元glyphが全点灯ならそのpixelは残る。secretや文字blinkで元glyphが消えていても、effective LOWER=1なら下線は現れる。その後にreverse/RVVを適用し、半図形のdot maskへ渡す。色0の点灯下線も不透明mask=1を保持する。

cursor非表示phase、OFF、画面外、40桁奇数位置ではLOWERをtoggleしない。他cellのLOWERは従来の最終physical1scanline、UPPERは対象cellも従来の先頭physical1scanlineを維持する。400pixel時の通常LOWERを全面的に2scanlineへ変えたものではない。cursor解除/hidden phaseでは元の通常LOWERへ戻る。block cursorとsecret/文字blink/UPPER/reverseの優先順位も既存MAME方式を維持し、runtime全体がQUASI88へ完全一致するとは称しない。

一次資料では実機underlineの位置・回路の動作を確定できておらず、実機未確認の互換方針である。調査済み資料と採用判断は[CURSOR_REFERENCES.md](CURSOR_REFERENCES.md)に残す。以前のmode0/1のunsupported errorは、この採用によって取り除いた。

## APIと所有権

| API | スタックと動作 |
|---|---|
| `TEXT-INIT` | `( ank crtc dma rowbuffer rowcapacity frame framecapacity context -- )`。`/TEXT` bytesのcaller-owned領域へ関連付けを設定 |
| `TEXT-MODE!` | `( columns height rowbytes context -- )`。columns=40/80、height=200/400、既知のraw rowbytesを設定 |
| `TEXT-ROW-BYTES` | `( crtc -- bytes )`。現在の属性modeから必要なraw行長を返す。mode1=80、mode0/2=80+2×min(encoded pair数,20)。未対応modeはgeometry error |
| `TEXT-PHASE!` | `( cursor-visible attr-hidden context -- )`。今回以降のDRAWで使う2phaseを設定。時計は進めない |
| `TEXT-DRAW` | `( context -- complete )`。DMAで取得して描画。要求する全行が揃えばTRUE、DMA不足ならFALSE |
| `TEXT-FRAME@` | `( context -- addr bytes )`。row-major surface。stride=640、bytes=640×height |
| `TEXT-MASK@` | `( context -- addr bytes )`。row-major不透明mask。stride=80bytes、bytes=80×height、各byteのbit7が左。MODE設定前はstate error |

ANK/CRTC/DMAは事前初期化する。rowbufferとframeは呼出し側のbyte領域で、contextや機器状態、ROM、MAIN/Text RAM、fontと重複させない。ポインタ先の寿命・実容量は呼出し側が管理する。TEXT-INITはMODEを未設定にし、TEXT-MODE!を呼ぶまで描画できない。FRAME@の返却先は次のDRAWで更新されるため、必要なら呼出し側へコピーする。

MODE!のrowbytesは80以上、rowcapacity以下。DRAWではCRTCから算出した必要長との一致も消去前に検査する。CRTCの属性設定を変えたら、`columns height crtc TEXT-ROW-BYTES context TEXT-MODE!`等で再設定する。例えば20pairなら120、1pairなら82、属性なしなら80。40桁でも80コード分を取得し、表示に使うのは0,2,…,78の位置。

公開offsetは`TEXT>ANK/CRTC/DMA/FRAME/CAPACITY/COLUMNS/HEIGHT/ROW-BYTES/ROWS-DRAWN/COMPLETE/ROW-DMA/ATTRIBUTES/MASK/CURSOR-PHASE/BLINK-PHASE`。ROW-DMAとATTRIBUTESには独立のcontextを埋め込む。MASKは32,000bytes（最大640×400÷8）で、heap確保や追加ポインタを使わないcaller-owned資源方針。mask直後に2phaseのcellを持つ。INITは全mask容量を0にし、DRAWはactiveな80×height bytesだけを0にしてからdotを立てる。200行時の残り16,000bytesはDRAWで使わず保持する。返却maskも次のDRAW/INITで更新されるborrowed結果で、必要なら呼出側へコピーする。

`/TEXT`は拡大したためcallerはこの定数で確保する。ROWS-DRAWNは実際に描画した行数（属性なしの部分行を含む）。COMPLETEは全surface完成のflag。表示無効時は転送0行の背景surfaceとして完成する。

## 前検査・消去・部分結果

MODE設定の範囲・buffer容量、DRAW時のgeometryと現在の容量を検査する。表示有効時には属性mode/行長、fontの準備状態、最初に使うDMA typeもframeを書き換える前に検査する。これらの失敗では、以前のframe全bytes、mask全bytesを含むTEXT状態、DMA状態を保持する。

前検査を通ったDRAWでは有効surface全体を0に消し、その後に各行を取得・描画する。毎回DMAの現在アドレスから新しいbytesを読むので、呼出し側が次frame用DMAを再設定した後にDRAWすると、変更したDRAMが反映される。過去の行/FIFOから描画結果を使い回さない。

DMA不足ではFALSEを返し、raw prefixとDMA進行は保持する。mode0/2では属性全体が揃わない行をdecode・描画せず、その行と以後のpalette/maskを0のまま残す。decoderは最後に完成した行の状態を保ち、最初の行ならframe初期状態のまま。これは以前の「属性を無視してcode prefixを描く」契約からの意図的な変更で、古い属性や不完全pairを使わないための安全方針である。mode1は属性が不要なので取得できたcode prefixのpaletteとmaskだけを描く。行buffer内に以前のbytesが残っていても取得長を越えて読まない。CRTC Uはraw行取得の契約に従って立つ。

描画開始後のautoload type変更等で例外になった場合は、完了済み行を保持し、失敗行以降は背景のままとする。Uを立てて元の例外を返し、COMPLETEはFALSE。DMA進行を巻き戻さない。埋込ROW-DMAは個別の契約に従い、最後に成功した行、またはその行内で完了したprefixを保持する。失敗した行の全bytesがあるとは扱わない。

VE=0では安全なsurface設定・容量の確認後にpaletteとactive maskを背景へ消しTRUEを返す。未使用fontのreadyやDMA typeを理由に失敗させず、DMAを進めない。新しいUや画面終了E、割込、帰線を生成しない。

font/row/frameのborrowed領域とcontextは別領域を維持する。私有ROMから描画したsnapshotやborrowed fontを含む辞書をそのままSAVESYSして配布しない。

## エラー

- `TEXT-STATE-ERROR`（−8960）: null/未初期化context等。
- `TEXT-GEOMETRY-ERROR`（−8961）: 未対応モード、rowbytes<80または属性形式との不一致、raw geometry/skipline不一致。
- `TEXT-CAPACITY-ERROR`（−8962）: frameまたはrow bufferの容量不足。
- `TEXT-ARGUMENT-ERROR`（−8963）: INITのnull引数、負容量等。

ANKやraw DMAの失敗は元のエラーを伝える。caller領域の実アドレス範囲や重複までは判定しない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/text.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/text-attributes.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/text-mask.fs
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/cursor.fs
```

固定ビルドSigma 0.15.3で人工fontと人工DRAMを使う。text試験は3,152,794 checks。8モードの全1536000pixelを白7/背景0と不透明maskの期待値へ比較し、40桁の偶数raw code、横2倍、400行の縦2倍、scanline余白、最後の行・桁、容量外の未使用tailとframe/context guardを確認する。属性bytesを含む120byte行でDMAの行strideも確認する。

追加属性描画試験は135,996 checks。白黒装飾全256byte、color8色×合法装飾64通り、半図形onehot全8bit×40/80桁×200/400行、20/25行の装飾、odd79から次行へのcarry、frame初期化、FIFO21/32の上限、属性不足prefixの保持、mode1部分行をpaletteとmaskの実pixelで確認する。未対応mode/行長不一致ではframe不変も検査する。

mask専用試験は318,420 checks。実際に色3の人工背景へ重ね合わせた全128,000bytesで、黒文字が背景を覆い空白が透過することを確認する。secret、reverse、黒半図形、VEoff、属性不足、全mask容量のINIT消去、2contextのmask非混在、guardも検査する。描画開始前の失敗では既存試験がmaskを含むTEXT全体をsnapshot比較する。合成試験は人工背景であり、GVRAM合成runtimeの完成を意味しない。

cursor試験は629,667 checks。全4mode×cursor phase×attr phase×RVV×装飾32通りの1024frameで、対象cellと隣のcellをpalette/mask両方の実pixelへ比較する。全8標準geometryの最終cell、40桁奇数位置、画面外、OFF/hiddenから通常画面への全byte復帰、黒ANK/半図形、secret/blinkと上下線/反転、phase正規化・2context非混在を確認する。400pixel時のLOWER競合は全点灯glyphと空glyphの両方を使い、装飾取消しが元glyphの復元であることと、cursor解除/非表示phaseでは通常physical1lineへ戻ること、UPPERは対象cellも1physical lineのままであることを検査する。属性stripの開始位置ちょうどのcursorでも前後cellとdecoderのLOWERを変更しないことを確認する。実機でのcursorの形・点滅周期は測定していない。

DRAM変更後の再描画、奇数codeの40/80表示差、VE無効の全体消去、geometry/capacity/font/DMA前検査時のframe不変、次行の不正reload時の既完了行保持も確認する。実ROM、実機画面、CRTC FIFOの正確な時間動作は未検証。

## グラフィック用の属性色map

`TEXT-FOREGROUND@ ( context -- addr bytes )` は現在の描画で取得した80列×物理高さの色番号mapを返す。`/TEXT` の末尾に32000byteの `TEXT>FOREGROUND` を追加した。callerは必ず `/TEXT` で確保する。色は字形の点灯・secret・blink・cursor・reverseに関係なく0..7を保持する。40桁でもraw80属性列を保持し、奇数列を捨てたり複製したりしない。encoded mode2だけ属性色を用い、他は白7。これは固定MAMEの `pc8801.cpp::attr_fetch` がraw80列の属性を各scanlineへ保持する形式事実を独立実装したもの。

DRAWのgeometry/font/DMA事前検査後、使用するmapを白7へ初期化する。完全な属性行をdecodeしたときだけ、その行の全scanlineへ色を保存する。属性の不足行や未取得の後続行は白のまま、既完了のprefixは保持する。VEoffも白、容量tailは変更しない。出力mapを描画結果から復元しないため、空白字形や黒でも色を失わない。

このAPIは今回のTEXT描画で取得したmapである。固定MAMEではDMAのdack_wからdraw_scanlineを経てattr_fetchが呼ばれ、cacheを更新する。screen_updateは既描画textのcopyであり、属性取得をその場で実行しない。bitmapはその時点までに取得されたcacheを読む。取得時刻やcache更新の扱いは合成callerで明示する必要があり、このAPIだけで実機の同時走査や前frame挙動を証明したものではない。装飾属性をbitmapへ適用する機能は含まない。

`tests/crtc/foreground.fs` は空白fontでも色が残ること、40/80列と200/400行、raw奇数79の色、行carry、DMA不足、VEoff、容量tailを確認する。既存text・attribute・mask・cursor・frame接続回帰も再実行した。実ROMやGUIは使用していない。