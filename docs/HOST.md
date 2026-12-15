# ヘッドレスのホスト境界

`src/host.fs`の`PC88-HOST` vocabularyは時計・入力・画像・PCMの受け口をDEFERで提供する。ロード時にHEADLESS-RESETとHOST-HEADLESSを実行し、固定時計、人工入力列、自前バッファへのコピーを使う。デスクトップ、SDL、音声デバイス、ホスト実時計にはアクセスしない。

| hook | スタックと契約 |
|---|---|
| `HOST-CLOCK` | `( -- monotonic-ns )`。ホスト側の単調な経過時間ns。ヘッドレス既定値は明示設定した固定値 |
| `HOST-RTC-SEED` | `( -- unix-seconds )`。UTCのUnix秒で表すRTC初期seed。経過時間ではない |
| `HOST-INPUT` | `( now-ns -- time code pressed present )`。指定仮想時刻以下の先頭入力を1件取得。空・未来の入力だけなら`0 0 FALSE FALSE` |
| `HOST-FRAME` | `( addr bytes -- )`。不透明な画像用byte blockの受け口 |
| `HOST-PCM` | `( addr bytes -- )`。不透明な音声用byte blockの受け口 |

`' adapter IS HOST-FRAME`等で差し替えられる。HOST-HEADLESSで全hookをヘッドレスへ戻す。HEADLESS-RESETは蓄積データを消すがhookの差替えは変更しない。切替え・初期化は実行外の境界で呼出し側が行う。

## 時計と入力

HEADLESS-CLOCK! `( ns -- )`は0〜TIME-MAXの非減少値を設定する。同じ値の再設定は可能で、負数はTIME-RANGE-ERROR、巻戻しはHOST-ARGUMENT-ERRORとなる。HEADLESS-RESETで0へ戻せる。呼ぶたびに自動加算する時計ではない。

HEADLESS-RTC! `( unix-seconds -- )`は別の非負seedを設定する。既定0は試験用の人工値で、現在日時を示さない。実装予定のRTC機器がこのseedをどう暦へ変換し、仮想時間に沿って進めるかは機器層の契約。ホスト単調時計、RTC seed、[SCHED-NOW](SCHEDULER.md)を同じ時計として扱わず、HOST-CLOCKの値をCPUのCYCLESへ加えない。

HEADLESS-ADD-INPUT `( time code pressed -- )`で人工キー入力を登録する。timeは仮想ns、codeは機器に未変換の非負整数。pressedは0ならrelease、それ以外ならpressとしてForthのFALSE/TRUEへ正規化する。time順に安定ソートし、同じtimeでは登録順を保つ。HOST-INPUTはtimeとcodeが0のreleaseも`present=TRUE`で空と区別する。now-nsが負数ならTIME-RANGE-ERROR。入力poll自体は時計を進めない。

入力容量はHEADLESS-INPUT-CAPACITYの128件。負time/codeはHOST-ARGUMENT-ERROR（−8860）、満杯はHOST-INPUT-FULL-ERROR（−8861）で、既存入力を捨てない。入力は取得時に消費されるため、同じ試験を再実行する際はHEADLESS-RESETして同じ列を登録する。キーボード行列、文字コード、修飾キー、SDL key codeとの対応はまだ定めていない。

## 画像・PCMの保持

sinkへ渡すaddr/bytesの内容はcallback呼出し中だけ借用できる。差替え先が後でも使う場合は、その呼出し中に自分のバッファへコピーする。既定sinkは最後の1blockを自前snapshotへコピーし、元バッファへの参照を保持しない。

| headless API/定数 | 内容 |
|---|---|
| `HEADLESS-FRAME@` / `HEADLESS-PCM@` | `( -- addr bytes )`。最後のsnapshot。初期bytes=0 |
| `HEADLESS-FRAME-COUNT @` / `HEADLESS-PCM-COUNT @` | 空blockを含む受信回数 |
| `HEADLESS-FRAME-CAPACITY` | 1048576 bytes（1MiB） |
| `HEADLESS-PCM-CAPACITY` | 65536 bytes（64KiB） |
| `HEADLESS-INPUT-COUNT @` | 未取得の入力件数 |
| `HEADLESS-RESET` | 時計・seed・入力・両snapshot・受信回数を初期化 |

snapshotの返却アドレスは、同じsinkへの次の受信またはRESETまで有効。それ以上保持する場合は呼出し側がコピーする。容量は検証用の資源方針で、PC-8801の機器仕様ではない。1MiBなら将来640×400 RGBAの1024000 bytesを収められるが、現段階で画像の解像度・pixel formatを保証する意味ではない。

長さの負数や非空blockのnullアドレスはHOST-ARGUMENT-ERROR、上限超過はHOST-BUFFER-ERROR（−8862）で、以前のsnapshot・長さ・受信回数を保持する。長さ0はnullアドレスでも受け付ける。有効なアドレスと実際に読めるbytesは呼出し側の責任。

PCMのsample format、channel数、rate、48kHzへのresamplingは未実装。画像生成・音源生成・デバイス出力の統合も後続。ここで受けるbyte blockに、現在それらの形式があると仮定しない。

実行中の私有ROMやゲーム由来データをsnapshot等へ残した状態でSAVESYSしない。配布用は既存方針どおりROM未読込の専用プロセスから作り、ホスト状態もHEADLESS-RESET等で清掃する。本モジュールはバッファをファイルへ保存せず、ロード時のROM読込みも行わない。

## 検証

```powershell
sigma tests/time/headless.fs
```

固定時計とRTC seedの独立、CPU仮想時刻との分離、時刻順・同時刻安定順のpress/release、空入力の4結果、入力満杯・不正引数を検査する。小さな人工入力列を2回再実行し、生成した画像用4 bytesと音声用4 bytesを全バイト比較する。期待する個別byte、借用元を変更した後のsnapshot、容量ちょうどと超過、全hook差替えも確認する。hashの一致だけで同一とは判定しない。

この試験の音声用byteはpress/releaseから作った人工値であり、有効なPCM波形や実際の発音の確認ではない。画面の見た目、実キー入力、音声出力、実ROM互換性は未検証。
