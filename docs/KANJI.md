# 第1水準漢字ROMのI/O

`src/kanji.fs` は第1水準漢字ROMのword address latchと読出しを実装する。[固定MAME pc8801.cppのkanji_r/kanji_w](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp#L776)からForthへ移したBSD-3-Clause派生物で、copyright-holderはAngelo Salese。条件全文を `LICENSES/BSD-3-Clause-MAME.txt` に保持する。caller-ownedな借用view、binding検査、独立contextとMAIN専用のI/O登録を追加した。

| port | OUT | IN |
| --- | --- | --- |
| E8 | word addressの下位8bitを更新 | ROMの `address*2+1` |
| E9 | word addressの上位8bitを更新 | ROMの `address*2` |
| EA / EB | 無効果 | FFH |

アドレスは16bit、ROMは131072bytes。読出しも書込みも自動増分しない。portは下位8bitでdecodeし、OUT値も下位8bitに正規化する。EA/EBはMAMEでも未解明のread start/end registerで、今回の無効果/FFは参照実装に合わせた方針。実機の役割を解明したものではない。第2水準のEC〜EFにはhandlerを登録しない。

## APIと寿命

`PC88-KANJI` vocabularyを使用する。callerが `/KANJI` bytesを確保し `KANJI-INIT` を呼ぶ。初期addressは0、sourceは未設定。

| API | スタックと契約 |
| --- | --- |
| `KANJI-INIT` | `( context -- )` 借用sourceとlatchを初期化 |
| `KANJI-BIND` | `( source bytes context -- )` 131072bytesの借用sourceへ接続 |
| `KANJI-BIND-ROM` | `( context -- )` ROMモジュールの第1水準へ接続。ready/sizeを事前検査 |
| `KANJI-READY?` | `( context -- flag )` 現在sourceを読めるか |
| `KANJI-ADDRESS@` | `( context -- word-address )` 現在の16bit latch |
| `KANJI-READ` | `( port context -- byte )` E8〜EBの読出し |
| `KANJI-WRITE` | `( byte port context -- )` E8〜EBの書込み |
| `MAIN-KANJI` | `( -- context )` MAIN用の独立context |
| `MAIN-KANJI-ATTACH` | `( -- )` MAINのE8〜EBへIN/OUTを登録 |

人工sourceはcallerがメモリの寿命を管理する。BINDはコピーも所有権取得もせず、latchを変更しない。nullやサイズ違いは `KANJI-ARGUMENT-ERROR`（-8950）とし、失敗時はcontext全体を保持する。初期化済contextへの範囲外portも同じエラー。source未設定や実ROMの未準備は `KANJI-NOT-READY`（-8951）で拒否する。E8/E9へのlatch書込みとEA/EBのFF読出しにはsourceを必要としない。

ROM由来bindingは各E8/E9読出しでROM-KANJI1のready、131072bytes、固定bufferとの一致を確認する。`ROM-RESET` 後の未準備状態を有効な借用データとして読めない。後で同じ固定領域へ正常にロードされreadyになれば新しい内容を読む。bindingはロード世代のsnapshotではなく、ready検査付きの固定領域viewである。人工bindingはROM-RESETから独立している。

実ROMの使用例は、利用者が許可されたROMを既存loaderで読み込んだ後に次を実行する。

```forth
MAIN-KANJI KANJI-INIT
MAIN-KANJI KANJI-BIND-ROM
MAIN-KANJI-ATTACH
```

`IO-RESET` はhandler表を消すので、その後はATTACHを再実行する。MAINのCPU port dispatcher自体は `MAIN-IO-ATTACH` で別途接続する。SUBのhandler、CPU状態、RAM、応答hookは変更しない。SAVESYS起動時はROMをロードしてview/handlerを再構築し、実行中の借用pointerや私有ROM bytesを保存イメージへ入れない。

漢字の16×16描画、文字コード変換、ANK抽出は別機能で、今回のI/O読出しだけでは実装済みとはしない。

## 人工試験

```text
<Sigma実行ファイル> tests/kanji/ports.fs
```

自己作成131072bytesのパターンを使う。各wordのeven byteを `(word>>8) XOR A5H`、odd byteを `(word AND FFH) XOR 5AH` とし、latch値をそのまま返す誤実装やbyte順を取り違えた実装を区別する。全65536wordの両byte・非増分、port上位8bit全256値、EA/EB、第2水準の未登録、実Z80のIN/OUT、2context、失敗時状態保持、ROM-RESET後のstale拒否を検証する。ROM固定領域へ入れるテストデータもこの人工パターンで、実ROMは読み込まない。fixtureに私有ROM bytesを含めない。
