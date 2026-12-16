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
| `DISK-ZIP-READ ( name u context -- )` | 完全名で選択してサイズ・CRC検証付き読込 |
| `DISK-ZIP-READ-INDEX ( index context -- )` | 候補番号で選択して読込 |
| `DISK-ZIP-DATA ( context -- addr bytes )` | 最後に成功した読込データの借用ビュー |
| `DISK-ZIP-SELECTED-INDEX ( context -- index )` | 最後に成功した候補番号 |

候補番号は0-basedで中央ディレクトリの順です。末尾 `.d88` のASCII大文字・小文字を区別しません。末尾 `/` のディレクトリや `.d88.txt` は候補になりません。同じ完全名の重複を列挙から削除しません。初期化や別ZIPのOPENで所有資源を消してしまわないよう、開いているcontextの再INIT・OPENは拒否します。

ZIPエントリ名はファイルシステム上の出力先にしません。通常のファイル展開もZIPの書き換えも行いません。名前・メタデータは未信頼の値として扱い、画面やログへの表示側で制御文字等に配慮する必要があります。

## 資源上限と検証範囲

初期上限はarchive・entryとも8MiBです。D88形式の最大サイズではなく、Sigmaの既定32MiB heapで、ディレクトリ・候補表・展開データ・圧縮データ・作業領域を保持するための資源方針です。上限を増やす場合はSigmaのメモリ設定も合わせて確認します。

公開 `ZIP-OPEN` はディレクトリを内部で割り当てるため、その前に通常の `FILE-SIZE` でarchive上限を調べ、確認に使ったハンドルを閉じます。ファイルは事前確認からOPEN・READ・CLOSEまで変化しないことを前提にします。外部から同時に差し替えられるファイルに対して、割り当て上限を完全に保証する方式ではありません。

基準は[Forth Sigma固定版のZIP実装](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/extension/zip.fs)と[説明書](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/docs/EXTENSION.md)です。`ZIP-SIZE` は申告値で、実際の長さ・CRC-32は `ZIP-READ` で検証されます。暗号化、ZIP64、未対応方式は読めません。ZIPを開いている状態はSAVESYSへ保存せず、`EXEC-LIMITED` でZIP操作を途中終了させて資源解放済みと扱いません。

entryの上限は、申告サイズを使う `ALLOCATE` と `ZIP-READ` より前に適用します。実際のデータがサイズ・CRC検証を通るまで読込成功を公開しません。サイズだけが大きいZIPでも、巨大な出力領域を先に確保しません。

## 候補選択とデータの有効期間

名前指定はZIP内の完全な名前のバイト一致です。拡張子を列挙するときの大小文字無視とは別で、`dir/B.D88` を `dir/b.d88` と同じ選択にはしません。空指定は候補1件時だけ自動選択し、0件ならNOT-FOUND、複数ならAMBIGUOUSです。同じ完全名が重複している場合もAMBIGUOUSとし、候補番号を明示すれば各データを選べます。

新しい読込を試みると、前回のデータを先に破棄します。選択失敗・容量超過・CRC不一致・読み込み失敗でも古いデータを有効とは扱いません。新規バッファも失敗時に解放し、`DISK-ZIP-DATA` は成功状態がなければエラーにします。一方、archiveと候補一覧は開いたままなので、別entryを再試行できます。CLOSEはすべてのデータも解放します。

`DISK-ZIP-LOADED?` は、ZIPとして読めたbytesの有効性です。D88構造の妥当性ではありません。0バイトentryもZIP読込としては成功し得ます。借用データは次の読込試行・破棄・CLOSEまで有効で、SAVESYSへ保持しません。

## D88との接続

起動CLIのD88単体ファイル読込は8MiBを上限とし、header・全track sectorを検査してからFDCへ渡す。これはD88形式の上限ではなく、ZIPと同じSigma heap資源方針である。連結D88が複数imageを含む場合、現在のCLIにはimage番号指定がないため、自動で先頭を選ばずエラーにする。CLI-D88-CLOSEはFDCからunmountした後に呼び、借用中のbufferを解放する。

起動CLIのZIP読込も候補entryの完全名を指定し、候補が1件だけなら省略時に自動選択する。複数候補で名前を省くと曖昧エラーになり、entry内に複数imageを含むD88はimage番号指定がないため拒否する。ZIP contextが展開データを所有するため、FDCからunmountした後に `DISK-ZIP-CLOSE` を呼ぶ。

`CLI-DISK-INIT`、`CLI-DISK-APPLY ( fdc -- )`、`CLI-DISK-CLOSE` の順で使う。APPLYはCLIのdisk1/disk2をFDC unit 0/1へ接続し、片方の失敗時には先に装着したdriveもunmountしてreaderを解放する。既定ではD88 contextのwrite-protect状態を立て、`--write` は保護されていないimageへのFDC WRITE DATAを許可する。元から保護されたimageは `--write` でも書き込めない。ここで許可する変更は実行中メモリ上のimageだけで、D88ファイルへの永続保存やZIP保存は行わない。取り外し時はFDCの転送状態をresetし、unmount後にreaderを解放する。

このreaderはcaller所有contextを使う。CLI-D88-CONTEXT-BYTESの領域を確保し、CLI-D88-INIT、CLI-D88-LOAD (path length context)の順で呼ぶ。FDCへ渡す借用contextはCLI-D88-IMAGE (context -- image-context)から取得し、unmount後にCLI-D88-CLOSEで解放する。load失敗時はimage bufferとheader/sector contextを無効化する。

ZIP contextはD88 bundleと選択imageのcontextを内蔵します。callerは更新後の `DISK-ZIP-CONTEXT-BYTES` で確保し、これらの内蔵contextを個別に初期化・解放しません。

| API | 意味 |
| --- | --- |
| `DISK-ZIP-PARSE-BUNDLE ( context -- )` | 読込済bytesを連結D88として検査。全imageのheaderを検査 |
| `DISK-ZIP-BUNDLE ( context -- bundle )` | 検査済bundleの借用context |
| `DISK-ZIP-SELECT-IMAGE ( image-index context -- )` | 0-based image番号を選びheader contextを公開 |
| `DISK-ZIP-IMAGE ( context -- image-context )` | 選択済imageの借用context |
| `DISK-ZIP-VALIDATE-SECTORS ( context -- )` | 選択imageのsector列だけを明示検査 |
| `DISK-ZIP-LOAD ( name u image-index context -- )` | 名前指定で読込・bundle検査・image選択 |
| `DISK-ZIP-LOAD-INDEX ( candidate image-index context -- )` | ZIP候補番号指定で同じ処理 |

ZIP候補番号と、そのentry内のD88 image番号は別の0-based番号です。bundleの名前・サイズ・offsetは `PC88-D88` の既存APIで参照できます。track offsetの基準は選択されたimage自身です。LOADはheaderまでを保証し、選ばれていないimageのsector構造は保証しません。sector参照の前には明示検査が必要です。媒体・密度の対応可否は別のmount層で判断します。

新しいREAD、PARSE-BUNDLE、CLOSEでは前のD88 viewを無効化します。imageの再選択では前のimage/sector viewを無効化します。D88解析・選択・sector検査の失敗時も、bundleとimageの有効状態を消し、bytesを解放します。archiveと候補一覧は残るため、READ/LOADから再試行できます。解放済bytesを指す有効contextは残しません。外部へコピーしたcontextやpointerを保持しても寿命は延びません。すべての内蔵contextと借用viewは元のcontext/dataと同じ寿命で、実行中pointerをSAVESYSへ保存しません。

## 人工試験

```text
python scripts/make-zip-fixtures.py --sigma <Sigma実行ファイル>
```

`.work/` 内に自己作成D88ヘッダ・sectorを含むZIPを生成し、Sigmaで列挙・解放・エラー・資源上限・連結D88選択を確認して削除します。空entry、破損header/offset/sector、CRC・長さ不一致、失敗後再試行、32回の再読込も確認します。全ZIPのSHA-256を試験前後で比較し、原本bytesの不変を確認します。実ROM・ゲーム・市販D88は使用しません。

## 破損入力の回帰検証

PowerShellで次を実行します。起動時の作業ディレクトリには依存しません。必要なら `-Python <Python実行ファイル>` も指定できます。

```powershell
./scripts/test-disk.ps1 -Sigma <Sigma実行ファイル>
```

runnerはheader、sector、連結image、固定破損入力、ZIP統合の順に実行します。native終了コードが0でも、各試験固有の成功完了行がなければ直ちに失敗します。後続試験を続けて失敗を埋もれさせません。最後に各試験のassertion数の合計を表示します。

`tests/disk/d88-corrupt.fs` はtrack offset 688、sector 2件（各header 16bytes・data 32bytes、count 2）、全長784bytesの人工imageを基準とします。688〜783bytesの96切断では宣言サイズも切断長に更新します。長さ688はtrack offsetがimage末尾のためheader段階で拒否し、689〜783はheader検査を通したうえでsector段階の拒否を確認します。単に元の宣言サイズを残してheader検査だけを繰り返す試験にはしていません。

短いheader、offsetの範囲境界、countの不整合、最終sectorの1byte超過、連結後半の破損と修復も固定の期待値で検証します。各失敗後のcontextの無効状態、正常入力での再parse、入力全体のsnapshot一致、入力とcaller-owned contextの前後guardを確認します。低層sector検査の失敗はheader有効状態を保ちsector状態だけ無効化する既存契約を確認し、ZIP統合層の失敗はdataと全viewを破棄する別の契約として検査します。

初回の実行ファイルはSigma 0.15.2でした。その後、[固定ソースから作った0.15.3](VALIDATION.md)で再実行し、header 222、sector 82、image 73、破損入力1906、ZIP統合492、合計2775 assertionが成功しました。ZIPの原本SHA-256一致とエラー後の再読込もこの実行に含みます。実ディスクやOSの媒体動作の検証を意味するものではありません。
