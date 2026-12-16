# native入力のreset再構築（2725）

`src/keyboard-reset.fs` は独自MITのForth helper。採用仕様は [KEYBOARD_RESET_DECISION.md](KEYBOARD_RESET_DECISION.md)。かな/CapsをOFFにし、通常キーは固定Sigmaの現在snapshotから復元する。通常の `KIP-SOURCE!` のall-up条件と既存ABIは変更しない。

## APIとcallerの責任

callerは `/KR=544byte` の専用領域を確保し、稼働中の同一input/front/backend/KH/KN/pump/io/windowを持つ `/KL=112byte` を借用する。初回は全zeroとする。KR自身への借用領域・profile・window stagingの重複を拒否する。通常source切替ではなく、native入力専用のreset経路である。HOST-INPUTモードを物理snapshotとして扱わない。

| API | 動作 |
| --- | --- |
| `KR-INIT ( lifecycle reset -- )` | 同一borrowと世代を記録。稼働前または前回reset成功後に使用する |
| `KR-PREPARE ( reset -- )` | 所有・全pending proof・profile/counterを検査し、KL-DEARMで自分の入力を停止・解除する |
| `KR-REARM ( reset -- )` | global reset成功後、snapshotから入力chainを再構築する。成功してもSCHED-STOPを保持する |
| `KR-STAGE@ / KR-ERROR@ / KR-FAILED-STAGE@` | pure診断 |

順序はKR-INIT→KR-PREPARE→他ownerの停止/解除→callerのglobal RESET→他機器の再構築→KR-REARM→callerによるCONTINUE。global RESETをhelper内部で実行しない。initializer内ではKRやKLのidle必須処理を呼ばず、入力contextを先に再初期化しない。CPU再初期化で失われるMAIN/SUB I/O dispatcherもcallerが再接続する。

REARMはSCHED READY、両CPU時刻とNOW=0、元KI世代・借用先、pending0・入力未接続、保存した全16port baseline、profile全256byte、window所有・native availabilityを検査する。これらの状態条件はcallerが正しいglobal resetを実施したという契約の確認であり、schedulerに新しいreset世代APIを追加して呼出履歴を証明するものではない。

KI世代はDEARMでは変えず、再構築のKI-INITで1増える。世代・sequence上限はPREPARE前に拒否し、wrapやsequenceの無断初期化をしない。旧profile pointerと全内容、KIの旧sink、KI/KHの旧errorをcheckpointへ保存する。profileは使用中に解放・変更しない。

## 採用とcommit

1. KH-INITと保存profile、KN-INITで新しい入力状態を作る。この時点のsinkは0。
2. KN-RESYNCで32byte bitmap取得と旧未読queue ACKを行う。通常pollの短打保持と違い、reset境界以前の入力は新epochへ再生しない。
3. callback後にもborrow・profile・global binding・全port baseline・sink0を再確認する。foreign所有を発見したらsnapshot適用と再bindへ進まない。
4. KH-SNAPSHOT!をsink0で適用し、held/countと全frontを再構築する。かな/Capsは初期OFFを保持する。保持中のtoggle sourceはrelease後の新pressまでOFFになる。
5. KI-INITで全frontをbackendへcloneする。26キー保持でも16slotの通知列を生成しない。通常focus時の差分配送とは別契約である。
6. 旧sinkを戻してからKI-ATTACHし、同一sourceのreset専用rearmでpump MODEをnativeへ設定する。KIOを再接続し、新KI世代でKLを再構築する。

frameやCPUの途中で反映される個別通知ではなく、停止中の新epoch構築である。以後の通常入力は従来のKH→KI→scheduler→MAIN INを通る。

## 失敗と復旧

PREPAREの事前拒否は入力・queueを変更しない。REARMの失敗は必ずSTOPし、元errorと失敗段階を保存する。成功済みのsnapshot ACKや状態を巻き戻さず、自動再試行しない。自分の途中bindingは外し、pump MODE0・KI READY=falseへ戻す。foreign binding/port/sinkは保持する。旧sinkを一時的に外した後の失敗でも、自分が未接続かつsink0の場合だけ旧sinkを戻す。

`KR>CLEANUP-ERROR` は後処理の別errorを保持し、主errorを置換しない。FAILED checkpointを再REARMしない。診断を採取し、KL-CLOSEまたは必要なcold-abandonで旧borrowを解決してから、callerの明示cold初期化で新しいcheckpoint領域を用意する。KRへの外部callback登録はないが、busy中の領域破棄は禁止する。

旧KI/KHのFAILEDはsnapshotだけで解除しない。この明示reset経路はKH/KN/KIを再初期化し、旧errorをcheckpointへ残して新chainを作る。CONTINUEだけで故障したchainを復旧したとは扱わない。

stageはBOUND=1、PREPARED=2、CAPTURING=3、REBUILDING=4、ACTIVE=5、FAILED=6。errorは−9360状態、−9361引数、−9362所有、−9363再入。他moduleの元errorはそのまま返す。

## 検証

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。PowerShellから `tests/keyboard/reset.fs` を実行する。固定Sigmaのinclude深さ制限を避け、fixtureはpump/io/windowを先にロードする。

新規92 checks、0 failures。現在A/左右Ctrl/Shiftとtoggle sourceの復元、かな/Caps OFF、実MAIN IN、旧短打/toggleのACK、重複downとrelease後のtoggle、完全FAILED chainの再構築と旧診断保持、ACK後例外・所有衝突、foreign保持、profile不正/変化、guard、世代/sequence上限、繰返しreset、26キーのcloneを検証した。

windowとnative queueはmockであり、この試験だけで実GUI・実機・実ROM・他OSのresetを確認したとはしない。全機器を統合したmachine resetの実装ではなく、各ownerの前解除・後再構築が必要である。
