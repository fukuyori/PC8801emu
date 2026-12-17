# イベント列と同時刻の処理順

`src/events.fs`の`PC88-EVENTS` vocabularyは、[整数ns](TIME.md)で表す独立したイベントキュー。容量は`E-CAPACITY`の128件で固定し、満杯ではエラーを返す。古いイベントや新しいイベントを黙って捨てない。CPU実行、callback実行、スケジューラへの接続はこのモジュールには含まない。

並び順は`(time, class, device, serial)`の昇順。同時刻は以下のclass順、同じclassではdevice ID順、同じdeviceでは登録順とする。device IDは呼出し側が安定した非負整数を割り当てる。この順序は初版の決定的な処理契約であり、実機の同時バスアクセスの優先順位を証明するものではない。

| class定数 | 値 | 用途 |
|---|---|---|
| `E-DEVICE-DUE` | 0 | 機器の期限イベント |
| `E-CPU-NOTIFY` | 1 | CPU間通知 |
| `E-SAMPLE` | 2 | 出力標本 |

classは0〜2のみ有効。timeとdeviceは0〜TIME-MAX、xtは非0とする。payloadは内容を解釈しない1セルで、負数も許可する。xtの非0検査は、その値が有効な実行トークンであることの検証ではない。呼出し側は有効なcallbackとpayloadの寿命を管理する。

| API | 動作 |
|---|---|
| `E-ADD ( time class device xt payload -- id )` | 検査してソート済みの位置へ登録し、一意の連番idを返す。登録後に `E-ADD-HOOK` が0以外ならそのxt `( -- )` を実行する |
| `E-ADD-HOOK` | 0または登録後に呼ぶxt。schedulerがまとめ実行の打切りに使う |
| `E-CANCEL ( id -- flag )` | 一致するイベントを取り除く。存在すればTRUE、既に取消済み・未登録ならFALSE |
| `E-NEXT ( -- ns flag )` | 先頭の時刻とTRUE。空なら0 FALSE。時刻0のイベントは0 TRUEなので区別できる |
| `E-POP ( -- record )` | 先頭を取り除き、固定scratch上のrecordを返す。空ではエラー |
| `E-RESET ( -- )` | 全イベントとscratchを消去し、件数を0へ戻す。連番を巻き戻さない |
| `E-COUNT @` | 登録件数 |

recordは`/EVENT` bytesの6セル。`record offset + @`で以下を取得する。POPの返却領域は次のPOPまたはRESETまで有効。次の操作後も必要な場合は呼出し側がコピーする。ADD/CANCELで並びが変わるキュー本体のアドレスを返却しない。

| offset | 内容 |
|---|---|
| `E-TIME` | 発生・予定時刻ns |
| `E-CLASS` | 上表のclass |
| `E-DEVICE` | device ID |
| `E-SERIAL` | 取消しに使うid。1から開始 |
| `E-XT` | callback実行トークン。保存のみ |
| `E-PAYLOAD` | 不透明なpayload。保存のみ |

不正引数は`E-ARGUMENT-ERROR`（−8850）、満杯は`E-FULL-ERROR`（−8851）、空POPは`E-EMPTY-ERROR`（−8852）。連番TIME-MAXまでは発行し、その後の登録は`E-SERIAL-ERROR`（−8853）とする。RESETでも連番枯渇は解除されない。古いidで新しいイベントを取消せないようにするためで、検査失敗・満杯・連番枯渇では既存のキュー・件数・連番を変更しない。

キューは現在のスケジューラ時刻を知らないため、過去時刻の登録も数値としては受理する。後続の配送側が、過去時刻・遅延通知・同一時刻に追加されたイベントの扱いを決める。E-POPはcallbackを実行せず、xtやpayloadを表示・ログ出力しない。

## 検証

```powershell
sigma tests/time/events.fs
```

人工callbackを使い、ソート4キー、同時刻の登録順、登録・取消し、時刻0と空の区別、128件の逆順挿入、満杯拒否と取消後の空き再利用、POP領域の寿命、RESET後のstale ID、未定義classを含む不正引数、signed最大時刻・device・連番枯渇を検査する。失敗時はキュー全体のスナップショットと比較する。callbackは一度も実行されないことを確認する。
