# フォーカス喪失の入力契約と合成試験（2723）

`tests/keyboard/focus.fs` は、focus loss後のphysical queueを人工生成し、既存KN→KH→KI→scheduler→実MAIN INまで検証する。runtime変更はない。実ウィンドウでfocusを失わせた測定ではなく、GUIの動作確認は別に行う。

## 通常のfocus loss

固定Sigma参照 `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` の `src/core/physical_keys.zig` を `git show` で確認した。`Tracker.releaseAll()` はscan4〜255を昇順にupdate(false)する。以前の短打履歴を破棄する操作ではない。履歴が失われた場合のkind3 snapshotとは区別する。

試験ではかな・CapsをONにし、A・F8 GRAPH・左右Shift・左右Ctrlを保持する。未読のB press/releaseを置き、その後にreleaseAll相当のkind2をscan順に追加した。raw8件から、B press/release、A release、GRAPH release、CTRL release、SHIFT releaseの6 logical eventが正確な順で残る。左右modifierは最後のsourceが離れたときだけlogical releaseとなる。snapshot acknowledgementは発生しない。

receipt直後のfrontは通常キーとmomentaryが全解除され、かな・CapsはONを保持する。backendはscheduler配送まで旧状態を保つ。配送後の実MAIN INはrow2=FF、row8=DF（かなだけON）、row10=7F（Caps ON）。SUB入力と他所有者のeventは変わらない。

## snapshotとの差と容量超過

kind3で空bitmapを適用した場合、physical held256bitと全front matrixを先にcommitし、その後logical差分をKIへ渡す。通常focusの4logical解除なら成功し、かな・Capsを保持してbackendへ配送できる。

alphabet26キーを事前に13件ずつ配送して保持した試験では、空snapshotは全frontを解放した後、logical ID17〜32の16件だけをKIへ保存し、17件目でKI-FULL-ERRORとなる。成功prefixを保存し、KH/KI FAILED、scheduler STOPとなり、各guardは解除される。backendは26キーすべてを保持したままで、STOP中にはprefixを黙って配送しない。MAIN入力も失敗状態を拒否する。全キーの解放通知が常に配送できるという保証ではない。

両ケースで他所有者のeventの6field全byteを照合し、保持を確認する。失敗cleanup時も自分のKIだけを解除し、foreign eventは元のownerから取消可能である。

## 検証と範囲

基点 `38a4002d62619350086e3f47c329f5bf824225ba`、固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。

- focus：658 checks、0 failures。repo直下・tests cwdの両方で確認。
- 既存integration106、pump113、native2563 checks、全て0 failures。
- 未知ワード・再定義警告なし、最終DEPTH0、`git diff --check`成功。

focus lossのかな・Caps保持と、利用者が指定したreset時のかな・Caps OFFは別契約である。本試験はresetの新仕様を実装・検証したものではない。実GUI focus loss、画面の色、reset、終了・closeのlifetime、Linux/macOSの物理操作は今回未実施。

メインレビュー後もfocus658 checksを両cwdで再実行した。既存keyboard10本8964 checksも成功し、focusを含む11本は9622 checks、0 failures。進行中のlifecycle追加試験はこの合計へ含めない。
