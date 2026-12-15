# ディスクイメージのコンテナ

`src/disk-image.fs` はSigmaの公開ZIP APIを使うForthモジュールです。Pythonは人工試験データの生成にだけ使い、実行時のZIP展開は行いません。

## ZIPの列挙と所有権

`PC88-DISK-IMAGE` vocabularyで、caller所有の `DISK-ZIP-CONTEXT-BYTES` バイトを確保して `DISK-ZIP-INIT` を呼びます。

| API | 意味 |
| --- | --- |
| `DISK-ZIP-OPEN ( path u context -- )` | 読み取り専用で開き、候補を列挙 |
| `DISK-ZIP-COUNT ( context -- n )` | D88候補数。0件のZIPも列挙できる |
| `DISK-ZIP-NAME ( index context -- addr u )` | ZIP内の完全な名前。CLOSEまで有効な借用データ |
| `DISK-ZIP-SIZE ( index context -- bytes )` | 未検証の展開後サイズ申告値 |
| `DISK-ZIP-CLOSE ( context -- )` | ZIPと候補表を解放。閉じたcontextへの再実行も可能 |
| `DISK-ZIP-LIMITS! ( archive entry context -- )` | 閉じたcontextの資源上限を変更 |

候補番号は0-basedで中央ディレクトリの順です。末尾 `.d88` のASCII大文字・小文字を区別しません。末尾 `/` のディレクトリや `.d88.txt` は候補になりません。同じ完全名の重複を列挙から削除しません。初期化や別ZIPのOPENで所有資源を消してしまわないよう、開いているcontextの再INIT・OPENは拒否します。

ZIPエントリ名はファイルシステム上の出力先にしません。通常のファイル展開もZIPの書き換えも行いません。名前・メタデータは未信頼の値として扱い、画面やログへの表示側で制御文字等に配慮する必要があります。

## 資源上限と検証範囲

初期上限はarchive・entryとも8MiBです。D88形式の最大サイズではなく、Sigmaの既定32MiB heapで、ディレクトリ・候補表・展開データ・圧縮データ・作業領域を保持するための資源方針です。上限を増やす場合はSigmaのメモリ設定も合わせて確認します。

公開 `ZIP-OPEN` はディレクトリを内部で割り当てるため、その前に通常の `FILE-SIZE` でarchive上限を調べ、確認に使ったハンドルを閉じます。ファイルは事前確認からOPEN・READ・CLOSEまで変化しないことを前提にします。外部から同時に差し替えられるファイルに対して、割り当て上限を完全に保証する方式ではありません。

基準は[Forth Sigma固定版のZIP実装](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/extension/zip.fs)と[説明書](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/docs/EXTENSION.md)です。`ZIP-SIZE` は申告値で、実際の長さ・CRC-32は `ZIP-READ` で検証されます。暗号化、ZIP64、未対応方式は読めません。ZIPを開いている状態はSAVESYSへ保存せず、`EXEC-LIMITED` でZIP操作を途中終了させて資源解放済みと扱いません。

この段階では候補の列挙と解放までです。名前・indexによる選択、entry上限を使う読み込み、CRCエラー時の出力破棄、D88 bundle接続は後続タスクで追加します。

## 人工試験

```text
python scripts/make-zip-fixtures.py --sigma <Sigma実行ファイル>
```

`.work/` 内に自己作成D88ヘッダを含むZIPを生成し、Sigmaで列挙・解放・エラー・資源上限を確認して削除します。実ROM・ゲーム・市販D88は使用しません。
