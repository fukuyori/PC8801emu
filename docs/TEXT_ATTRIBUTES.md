# テキスト属性列のdecodeと行跨ぎ状態

`src/text-attributes.fs`の`PC88-TEXT-ATTRIBUTES`は、属性pairだけを受け取り、raw 80 slotの色・装飾状態列を返す。文字コード・pixel・palette描画・cursor・blink進行はまだ変更しない。

固定MAMEの[uPD3301 default_attr_fetch](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/video/upd3301.cpp#L564)と[PC-8001/8801共通attr_fetch](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp#L75)の展開・ラッチ処理をForthへ移植した部分を含む。原本はBSD-3-Clause、copyright-holders: Curt Coder, Angelo Salese。著作権表示・条件・免責全文をソース先頭に保持する。独自context配置・API・入力検査はMIT。配布でも派生部分の通知・条件・免責全文を保持する。

## 対応範囲とAPI

| mode | 対応 |
|---|---|
| 0 | transparent mono。属性raw byteを装飾側へ出し、色は白7 |
| 1 | 属性なし。白7・装飾0の全80 slot |
| 2 | transparent color。色と装飾を別々にラッチ |
| 3〜7 | 明示的な未対応エラー。non-transparentを含めて推測実装しない |

mode4/5等のnon-transparentはMAMEにも未実装注記があり、[QUASI88](https://github.com/bubio/QUASI88/blob/b74475c0ad245b2f45cbd1737f9223f175dc3152/src/pc88/crtcdmac.c#L452)も詳細不明としている。parserのCRTC encoded値を変更せず、このdecode側で対応範囲を制限する。

| API | 契約 |
|---|---|
| `ATTR-INIT` | `( context -- )`。caller-ownedの`/ATTR` bytesを初期化 |
| `ATTR-FRAME` | `( context -- )`。新しいframeの色E8H・装飾00H、行数0、既定白の出力へ戻す |
| `ATTR-DECODE` | `( raw bytes mode context -- )`。1行分の**属性部だけ**をdecode |
| `ATTR-ROW@` | `( context -- addr slots )`。80セルのpacked出力を返す。bytesではなくslots=80 |
| `ATTR-COLUMN@` | `( column context -- packed )`。column=0〜79、`color-byte<<8 | decoration-byte` |
| `ATTR-COLOR-BYTE@` / `ATTR-DECORATION@` | `( column context -- byte )`。raw色/装飾byte |
| `ATTR-COLOR@` | `( column context -- color )`。palette index 0〜7。mono/属性なしは7 |

contextは`CREATE context /ATTR ALLOT`等で確保する。入力rawは呼出し中だけ借用し、contextと重複させない。出力はcontext内にあり、次のDECODE/FRAME/INITまで有効。保存する場合は呼出し側がコピーする。

入力は位置byte・属性値byteのpair列。mode0/2では1〜20pair、bytes=2〜40の偶数だけを受け付ける。mode1はbytes=0で、raw=0も許可する。最大20pairは参照先のFIFO上限に合わせた契約で、encoded属性数をここへ無制限に渡さない。

将来の描画側が`80 + 2×有効pair数`のraw DMA行を取得し、先頭80文字を除いた属性部だけを渡す。mode1では属性部は0 bytes。今回はそのDMA行長算出・描画結線を実装していない。

## pair展開の採用動作

まず80 slotのraw属性を0で初期化し、pairを入力順に範囲へ展開する。位置はfull byteを80へclampし、7bit maskにはしない。次位置が0なら終端80として、その時点で後続pairを無視する。最後の有効pairの次位置には仮想80を用いる。

先頭位置が0なら、そのpair値を先頭から次位置直前へ適用する。先頭位置が0でなければ、最初の値を0〜先頭位置直前へ置き、以降は値を1pair分ずらして展開する。例えば`(6,E8H),(20,04H),(0,28H)`はraw属性が0〜5:E8H、6〜19:04H、20〜79:28Hとなる。この変則処理はMAMEの互換方針で、実機の一般仕様と断定しない。

ずらした値が尽きる場合は、未展開の末尾raw 0が残る。逆順の位置をsortしない。start>=endの範囲は空で、後続spanが以前のraw範囲を上書きすることもある。同じ非0位置の重複spanは空になるが、次位置0は上記の終端規則として扱う。

MAMEは41byte FIFOの固定位置40へ80を置くため、20pair未満で未使用領域を参照する余地がある。本実装は渡されたbytesの末尾へ仮想80を置き、実入力の範囲外を読まない。これは安全なbounded APIのための差異。先頭非0の値ずれ処理がこの仮想位置まで到達しない場合に、末尾を勝手に別値で埋める補正は行わない。

QUASI88は列位置を7bitにmaskし、pickup表を使う別方式。重複・順序・先頭非0の結果を同一とは扱わず、初版は上記MAME由来の挙動を人工試験で固定する。

## 色・装飾とframe境界

mode2では展開後のraw slotを0〜79の順に処理する。属性byte bit3=1なら色ラッチだけを更新し、bit3=0なら装飾ラッチだけを更新する。各slotは両方を合わせたpacked値を受け取る。色のbits7:5がpalette 0〜7、bit4は後続の半図形選択に使うraw情報。装飾byteも未解釈bitを含めて保持する。

行末の色・装飾を次行へ持ち越す。新しいframeではATTR-FRAMEを明示的に呼ぶ。初期色E8H・装飾0は固定MAMEの初版方針で、同参照にもdefault値の確認TODOがあり、実機power-on値と断定しない。

mode0/1はそれぞれ白のmono出力を作るが、潜在するcolor-modeのラッチは変えない。後でmode2へ戻ると保存された色/装飾を使う。raw 0はmode2では装飾0の設定として働き、色を残し装飾を消す。何もしない値とは扱わない。

40桁描画が奇数文字slotを表示しなくても、属性decodeはraw全80 slotを処理する。奇数slotで変えたラッチが次の偶数slotへ影響するため、属性部を先頭40個へ詰め直さない。

## 状態とエラー

公開offsetは`ATTR>COLOR/DECORATION/ROWS/MODE/RAW/OUTPUT`。COLOR/DECORATIONは行末ラッチ、ROWSはFRAME後のdecode回数。RAWは80 bytesの展開結果、OUTPUTは80セルのpacked値。

- ATTR-STATE-ERROR（−8980）: null/未初期化context。
- ATTR-ARGUMENT-ERROR（−8981）: pairの不足・余り・上限超過、属性なしmodeへの非空入力、非空のnull raw。
- ATTR-UNSUPPORTED-ERROR（−8982）: mode0/1/2以外。
- ATTR-INDEX-ERROR（−8983）: 出力column範囲外。

入力検査は状態変更前に行う。失敗したDECODEでは以前のラッチ、行数、raw列、packed出力を保持する。呼出し側は有効な入力・context領域の確保と寿命を管理する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/attributes.fs
```

人工pairで全80 slot、20pair上限、短いFIFOの終端、先頭非0のfiller/値ずれ/0末尾、重複・逆順・80超を確認する。色/装飾を別に変える列、行跨ぎ、frame reset、mono/属性なし切替、40桁の奇数slot効果、2 context非混在と失敗時全状態不変も検査する。実ROM・実機画面を使用せず、属性pixel描画、cursor・blink進行、特殊制御文字によるIRQは未実装。
