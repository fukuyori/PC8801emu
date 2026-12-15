# ANK 8×8パターンの展開

`src/characters.fs`の`PC88-CHARACTERS`は、256コード×8行のANK fontを参照し、raw行byteまたは8×8の0/1 byte列を返す。ソースは呼出し側から借用し、font画像やROM byte列をコード・文書・fixtureへ含めない。formatとbit順の事実から独自に書いたForth実装で、参照ソースの転載・逐語翻訳ではない。新規コードはMIT。

固定[MAMEのpc8801mk2sr ROM定義](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L1567)は、cgromの800H bytesをkanji1の1000Hから参照する。[8×8 layout](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L1171)と、同機が使う[共通文字表示処理](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8001.cpp#L113)ではcode×8+rowを読み、bit7を左、bit0を右へ置く。この最小形式だけを採用する。

## APIとデータ形式

| API/定数 | 内容 |
|---|---|
| `/ANK` | caller-owned contextの大きさ。`CREATE context /ANK ALLOT`等で確保 |
| `ANK-INIT` | `( source bytes context -- )`。最低2048 bytesのcaller fontへbind。コピーしない |
| `ANK-FROM-ROMS` | `( context -- )`。既存loaderのROM-KANJI1準備状態を検査し、そのbuffer+1000H、長さ800Hへbind |
| `ANK-ROW@` | `( code row context -- byte )`。code=0〜255、row=0〜7のpacked rowを取得 |
| `ANK-PIXEL@` | `( code x y context -- pixel )`。x/y=0〜7。数値0/1を返す |
| `ANK-EXPAND` | `( code destination capacity context -- )`。先頭64 bytesへ、上の行から左→右のrow-major 0/1値を書く |
| `ANK-SOURCE-BYTES` | 2048。1コード8 bytes、code昇順、各code内は上から8行 |
| `ANK-PIXEL-BYTES` | 64。1pixelを1byteとして格納 |

8bit値0/1のpixel bufferはpalette色やRGBAではない。packedな8行はROW@で読み、展開先は後続の描画側が色・幅・stride等を決める。40/80桁の倍率、200/400行への拡大、余白scanline、cursor・属性・blinkは今回のAPIへ混ぜない。

codeを範囲外から8bitへ切り詰めることはせず、明示的に拒否する。入力コードとUnicode/文字列の対応もまだ扱わない。

## 借用範囲とROM準備状態

contextの`ANK>SOURCE/BYTES/ROM-BOUND`は、参照元アドレス、呼出し側の提示bytes、loader由来かを保持する。通常のANK-INITは先頭2048 bytesだけを読む。呼出し側は借用期間中にその範囲を読出し可能なまま保持する。sourceを書き換えた場合、次のROW@等は新しいbyteを見る。context・source・展開先は別領域を確保し、重複させない。

ANK-FROM-ROMSはファイルを開かず、他ROMも要求しない。ROM-KANJI1のサイズが対象範囲を含むこととready状態を検査する。loader由来contextではROW@/PIXEL@/EXPANDのたびにreadyを再確認し、ROM-RESET後のstale読出しを拒否する。ROMを再読込する場合は、その内容と寿命を呼出し側で管理する。

ANKがkanji1の一部から来ることは、16×16漢字のI/Oアドレスwindowや漢字描画を実装した意味ではない。漢字I/Oは別の機器タスク。今回の形状は256個の8×8だけ。

## 検査とエラー

| エラー | 条件 |
|---|---|
| `ANK-STATE-ERROR`（−8940） | 読出し/展開時のnullまたは未初期化context |
| `ANK-INDEX-ERROR`（−8941） | code/row/x/yの範囲外 |
| `ANK-CAPACITY-ERROR`（−8942） | 展開先capacityが64未満。負数も含む |
| `ANK-ARGUMENT-ERROR`（−8943） | INITのnull引数・短いfont範囲、展開先null等 |
| `ANK-ROM-NOT-READY`（−8944） | loader font未準備、またはROM-RESET後のstale context |

展開の検査は書込み前に行い、失敗時には以前のdestination全bytesを保持する。capacityが64を超えていても先頭64 bytesだけを書く。バッファの実際の確保サイズ・読み書き可能性・寿命・非重複は呼出し側の責任。

実ROMのglyphを複製した状態やloaderへROMを読んだ状態でSAVESYSしない。配布物はROM未読込の専用プロセスから作り、起動時にfont contextを初期化して読み込んだROMへbindする。今回のモジュールはloader bufferへの参照だけを持ち、ROMの複製を作らない。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/crtc/characters.fs
```

固定ビルドのSigma 0.15.3で人工字形を使う。全256 code×8 rowを検査し、全pixelについてpacked getterと展開先の実byteを期待値へ比較する。zero/full、非対称な上下左右、領域前後のguard、別sourceを持つ2 context、source変更後の借用参照も確認する。

capacity不足・不正indices・null context等でdestination/contextが変わらないこと、人工bytesをloader bufferへ置いた入口検査、readyでない場合とROM-RESET後の拒否を試験する。実ROMはこの自動試験で読まない。実字形の画像化・byte列出力・実機画面の確認は行っていない。
