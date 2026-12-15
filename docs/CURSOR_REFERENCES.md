# Underline cursorの資料照合と採用方針

2026-12-15の調査・判断記録。一次資料による実機形状の確定には至らなかったが、レモンがQUASI88互換のLOWER toggleを採用する選択肢を明示的に選んだため、[TEXT.md](TEXT.md)へ限定した混成方針で実装した。実機確認済みへ格上げしたものではない。以下の資料不足と初期の選択肢は判断の経緯として残す。

## 現在の採用範囲

指定ローカル参照`D:/home/source/c/quasi88`のGit `19898729564def241def40c663c4d78759dad203`を読み、[src/crtcdmac.c](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/crtcdmac.c)のstyle選択（250行付近）、cursor XOR（658行付近）、glyph LOWER（742行付近）、[src/screen-vram-full.h](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/screen-vram-full.h#L33)のLINE400偶数行だけfont indexを進める条件を確認した。originはwaitingmoon/quasi88、[LICENSE.txt](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/LICENSE.txt)はBSD-3-Clause、Copyright 1998–2018 Showzoh Fukunaga / Raphaël Zumer。

採用するのは表示中underline cursor対象cellのLOWER toggleと、そのcellの最下fontrowを200pixel時1line／400pixel時2lineへ対応させる規則だけ。元LOWER=1なら装飾を取消して元glyphへ戻す。他cellのLOWERと全cellのUPPERは既存MAMEのphysical1lineを維持する。block cursor、secret、文字blink、reverse/RVV、半図形も既存MAME優先へ統合し、QUASI88全体への完全一致ではない。確認した仕様事実を自前Forthで実装し、Cコードの転載・逐語翻訳は行わない。

## 一次資料と到達範囲

| 資料 | 確認箇所 | 確認できたこと／不足 |
|---|---|---|
| NEC Microcomputers, Inc. μPD3301-1/-2 PROGRAMMABLE CRT CONTROLLER [単独7頁datasheet](https://www.oguchi-rd.com/PC8001/3301/3301%20Datasheet.pdf)、[別配布のPRELIMINARY版](https://suzushoweb.com/pdf_file/56fdf1d1b60b1.pdf) | PDF3頁、Raster Timing and Video Control | CSRをcursor addressとblinking timeに基づいて出す説明。RESET parameterのbit表、underline raster、PC-88の外部映像回路との対応は記載なし |
| NEC [1980 Microcomputer Catalog](https://ftpmirror.your.org/pub/misc/bitsavers/components/nec/_dataBooks/1980_NEC_Microcomputer_Catalog.pdf#page=280) | 印刷283〜289頁、PDF280〜286頁のμPD3301節 | 同じ7頁構成。functional block、電気特性、bus timing、system configuration、packageまでで、programming形状の説明なし |
| NEC [1982 Microcomputer Catalog](https://ftpmirror.your.org/pub/misc/bitsavers/components/nec/_dataBooks/1982_NEC_Microcomputer_Catalog.pdf) | functional indexのPERIPHERALS、および全PDF抽出textの3301/CRT検索 | 確認したindexにμPD3301なし。本文からも該当節へ到達できず、この版からの形状根拠は得られなかった |
| NEC PC-8001B Micro Computer User's Manual、1981 [公開text](https://manuals.plus/m/783461911384940c61404cb2e17f4fd088b7b5aae4d00ceefb10b22a227cf311) | SECTION II、§1.7 The Video Interface | ANK 8×8、VRAM/ROM、属性、DMAの説明。cursor rasterを定めるprogramming表は確認できなかった |
| NEC PC-8001B N-Basic Reference Manual、PC-8102B / PTS-069、1981 [公開原本](https://archive.org/details/pc-8001b-n-basic-reference-manual-nec-en-1981) | 目次、全文OCRの3301/underline検索 | BASICの参照書。該当programming表には到達できなかった。OCR検索不一致を、原本に絶対に記述がない証明とはしない |
| データベース振興センター／日本システムハウス協会『マイクロコンピュータのプログラマブル周辺デバイスのデータベース化』1991年3月 [原本](https://www.jipdec.or.jp/archives/publications/J0000717.pdf#page=78) | 印刷68頁／PDF78頁のμPD3301節 | 当時の資料として確認。最大80字×64行、20属性、bus互換等の概要に留まり、cursor形状の説明なし。NEC原本の代わりになるprogramming仕様とは扱わない |

単独datasheetの短い該当記述は “Outputs the CSR based on the Blinking Time” であり、これだけではunderlineの位置を決定できない。catalog名や時期だけで別の詳しい版と推定しない。1981/1984等のcatalogは公開一覧にあるが、この区切りでは本文を調査していない。

[PC-8001関連書籍の公開目録](https://www.tatsuva.com/PersonalPage/Database/Pc-8001/Books.html)も調べたが、ここで公開されているのは表紙・目次。『PC-Techknow8000』や『PC-8001 マシン語活用ハンドブック 中級編インターフェースの実際』の本文を読んだとは扱わない。μPD3301 programming/application manualの公開本体も今回の検索では取得できていない。

## 固定エミュレータの差異

| 項目 | MAME固定922fe7634458e210f17941c021cf597fa391323e | QUASI88固定b74475c0ad245b2f45cbd1737f9223f175dc3152 |
|---|---|---|
| RESET parameter2 bit6/bit5 | [upd3301.cpp L328〜343](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L328)のコメントはmode0/1=underline、2/3=solid、bit5=blink | [crtcdmac.c L227〜229](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L227)でbit6によりLOWER/REVERSEを選び、bit5をblink flagにする |
| underline位置 | 同箇所のコメントは少なくとも14line/characterを要求するが、shapeの実装ではない | [cursor適用 L626〜632](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L626)でLOWER属性をtoggleし、[glyph生成 L695〜696](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L695)でfont_height−1行をFFにする |
| shapeの実際の使用 | [draw_scanline L625〜644](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L625)はm_cを参照せず、m_cmとcursor blinkと座標だけでcsrを作る | 選んだLOWER/REVERSEを属性へ反映する |
| cursorと文字blinkの優先 | [pc8001.cpp draw_text](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp#L113)はsecret後、csrならFF XOR、else-ifで文字blinkを処理。その後upper/lowerline、reverse XOR RVV | 文字blinkをSECRETへ変換してからcursor属性をtoggleし、glyph生成でsecret→line→reverseを処理する |

両者のbit解釈の一致は実装上の照合根拠だが、NECの一次programming表の代わりにはならない。またMAMEの4modeのコメントと、全modeを同じblockとして描く実コードを混同しない。14line以上というコメントから「常にraster13」や「常に最下line」を導くこともできない。

### QUASI88互換方針を選んだ場合の具体的な出力

ここは固定ソースの実挙動を照合した結果で、実機で測定した事実ではない。cursorが表示されるphaseに、そのraw cellのLOWERをXORする。既存LOWER=1なら消え、0なら付く。これはglyphの最後のbyteをXORすることとは異なり、LOWERを付けた後はその行をFFで上書きする。secretや文字blink-hiddenで空にしたglyphでも付いたLOWERは見え、最後にreverseが有効ならそのFFは0になる。

| 本projectの標準geometryへ当てはめたQUASI互換出力 | 元fontのLOWER行（0始まり） | 出力先のunderline行（cell内、0始まり） |
|---|---|---|
| 200pixel・25行・8scanline | 7 | 7 |
| 200pixel・20行・10scanline | 9 | 9 |
| 400pixel・25行・16scanline | 7 | 14、15 |
| 400pixel・20行・20scanline | 9 | 18、19 |

この表は`crtcdmac.c`のfont_height=8/10、LOWERのbyte書換えに加えて、[screen-vram-base.h](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/screen/func/macro/screen-vram-base.h)のCHARA_LINESとCOLUMN_SKIP、[screen-vram-full.h](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/screen/func/screen-vram-full.h#L33)のLINE400で偶数scanlineだけfont indexを進める条件、[screen-vram.h](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/screen/func/macro/screen-vram.h)の実際のglyph loopから確認した。40桁ではCOLUMN_SKIP=2により偶数raw slotだけを読むので、奇数位置のcursorは表示されない。cursorの有効範囲はraw x<columns、y<rowsである。

QUASI88はglyph単位でsecret/blink→line→reverseを計算してから縦倍化する。本projectのMAME由来lowerlineは最終physical scanlineを使うため、underlineだけをQUASI互換へ追加する場合に、既存lowerline属性そのものの400pixel出力まで変えるかは別途方針を定める必要がある。実装するなら、この挙動を仕様事実として記述し、自前のForth APIとpixel試験を作る。QUASI88のCコードを転載・翻訳してMITとすることはしない。

## 表示geometryへの未解決の影響

| 現在対応するcell scanlines | underlineについて未確定な点 |
|---|---|
| 8（200pixel・25行） | 最下lineなら7、14line要件を文字どおり採れば表示なしになり得るが、いずれも採用根拠不足 |
| 10（200pixel・20行） | 最下lineなら9となるが、8行時と同じく14lineコメントと整合する説明が必要 |
| 16（400pixel・25行） | CRTC rasterを直接使うのか、font倍化前の行を使うのか未確定 |
| 20（400pixel・20行） | 最下physical scanline、倍化した下線2本、固定位置の候補を区別できていない |

上表の候補は比較のためで、実機動作の推測を採用したものではない。既存ANKの縦2倍と、CSRやline属性の外部回路での変換は別の問題。underlineについては既存lowerline実装をそのまま流用できるとは判断していない。

priorityも別に確定が必要。LOWER属性toggleなら既存lowerlineとの打消しが起き得る。scanline単位のXORなら点灯glyphが消える場合がある。secret、文字blink、reverse、RVV、半図形と同時指定したときのpaletteと不透明maskにも差が出る。

## 採用前の保留と選択肢（履歴）

採用前は、mode0/1でcursorがON、画面内、40桁の捨てる奇数slotでもない場合に、描画前にTEXT-GEOMETRY-ERRORを返していた。これは実機がunderlineを拒否するという主張ではなく、本実装の未対応境界だった。現在は前節の採用によりこの拒否を除去した。

| 選択肢 | 影響 |
|---|---|
| 現在の未対応境界を維持して資料／実測を待つ | 形状を誤って再現済みとしない。有効なunderlineを使うソフトは停止し、診断対象になる |
| QUASI88のLOWER toggleを互換方針として明示的に採用する | 参考実装へ合わせられるが、14lineコメントとの違い、400pixelの倍化、装飾優先について実機保証がない。別途方針決定と回帰試験が必要 |
| 一次programming資料または実機CSR/videoを確認してから実装する | bit表・raster位置・倍化・priorityを根拠付きで決められる。資料入手／測定環境が必要 |

当初は1番目を維持して独立した機器実装を進め、その後レモンの回答により2番目を対象cellに限定して採用した。実機との照合は、次の成果物があれば別途進められる。

- μPD3301のRESET parameter2のbit6/bit5およびCSR rasterを説明するメーカー資料の該当頁。PC-88mkIISRの外部回路による変換があるならその回路説明も確認する。
- または実機で8/10/16/20scanlineを設定し、mode0/1/2/3、cursor ON/OFF、空glyph/全点灯glyphのCSRと表示pixelを記録する。どのmodeをどの周期で測ったかを添える。
- secret/blink/upper/lower/reverse/RVV/半図形との組合せ、40桁の偶数/奇数cursor、最終cellと画面外を同じ設定で比較する。400pixelではCRTC line counterと出力scanlineを分けて記録する。

採用した互換方針のpixel/mask試験は実施し、内容をTEXT.mdへ記録した。実機測定は未実施であり、人工pixel試験を実機形状が確定した証拠にはしない。私有ROM画像・font画像やdatasheet本文を成果物へ転載せず、参照資料の所在と確認箇所だけを記録する。
