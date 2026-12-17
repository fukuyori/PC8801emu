# PC8801emu 引き継ぎ

## 2026-12-17：速度ゲート合格、実ROM headlessの映像・ディスク接続とseek自動完了

**速度ゲート（2900、完了）**：人工負荷・PCM条件除外で判定（利用者決定）。60秒×5回でwall/virtual 0.287〜0.290、最悪1秒区間0.302で合格。量子Q=16 µs（`HEADLESS-QUANTUM-NS`）。不合格時はmk2→初代88へ仕様を下げる案も利用者が示している。計測は `scripts/measure-scheduler.py --mode all|judge`、方式は [SCHEDULER_BENCHMARK.md](SCHEDULER_BENCHMARK.md)、判定は [PERFORMANCE_PLAN.md](PERFORMANCE_PLAN.md) 2.4。

**実ROM headless経路（親2860）**
- `HEADLESS-RUN-STARTED`／`CLI-EXECUTE-STARTED`：SCHED-RESET後・初命令前にstarterを実行。SCHED-EVENTとVC-STARTはinitializer内では拒否されるため、event登録はstarterで行う（[SCHEDULER.md](SCHEDULER.md)）。
- `src/machine-video.fs`（[MACHINE_VIDEO.md](MACHINE_VIDEO.md)）：CRTC/DMA/text/RTC/VRTCを接続。電源投入時の仮CRTC形式CE 98 67 DE 13（ROMの初回RESETと同じ）。
- `src/machine-disk.fs`：MAIN/SUBのdisk 8255（FC〜FFH）を接続（[DISK_PPI_IO.md](DISK_PPI_IO.md)）。
- `tests/roms/headless-run.fs` は私有ROMを使う。現状はMAINがPC 37DEHでFEH待ち、SUBがFDC MSR（FAH）をpollして停止（FDC未接続、[ROM_HEADLESS_LOG.md](ROM_HEADLESS_LOG.md)）。仮想1秒あたり実時間0.61〜0.67秒。

**FDC seek（2937の子）**
- 2938：固定MAME 922fe763でPC80S31のseek時間とnot-ready結果を確認。1ステップ(16−SRT)×2 ms＋2.5 µs、SEEK完了＋10 µs、RECALIBRATE最大77ステップ＋20 µs、not-readyは即ST0=68H＋unit、空driveはnot ready。NECデータシートは403で未照合（[FDC_RESET_IRQ.md](FDC_RESET_IRQ.md)）。
- 2939：`src/fdc-seek-timer.fs` の `FDC-SEEK-TIMER-BIND ( irq core -- )` がSEEK/RECALIBRATEをscheduler event（device 6）で自動完了させる。試験 `tests/disk/fdc-seek-timer.fs` 29 checks。mutation4種で失敗を確認。全試験194件、前回との差は新規1件のみ（0以外の終了13件は既存）。

**利用者決定（本日）**
- 2465 VRAM wait：追加根拠まで保留（選択肢1）。HANDOFF既記載の決定を再質問したため、判断を尋ねる前にHANDOFF/DECISIONS/各タスク文書を検索すること。
- seek完了時刻：SPECIFYのステップ間隔×移動トラック数から計算（即時完了は不採用）。

**次の作業**
1. 2940：ROMハーネスへSUB FDC一式（fdc-sub、seek-timer、sense等、drive空＝READY 0）を接続し、停止位置・FDCコマンド列・速度を記録。
2. 2932：BASIC画面のテキストVRAMを出力し文書化（2937完了待ち）。
3. BASIC待受時の実ROM速度測定は2932の後。子タスク未登録。ディスクイメージ読込時の測定はタスク未作成。
4. 2342（起動CLI）は受け入れ照合の結果、未完了。`scripts/test-cli.ps1` は成功したが、`--help`とPLAN.mdが示す起動入口 `pc88.fs` が存在せず、依存2341も2726実GUI確認待ち。残作業を子タスクとして登録済み：
   - 2945（完了）：`--headless` の終了条件。利用者決定で `--run-ms N`（仮想ミリ秒）を必須、未指定はエラー、期限到達で終了（[DECISIONS.md](DECISIONS.md)、[PLAN.md](PLAN.md)、33ddd13）。未実装。
   - 2946：`pc88.fs` を作成し、引数→ROM・mode→disk→load-bin→headless実行を接続。`src/cli.fs` に `--run-ms` を追加し、`CLI-EXECUTE` の期限へ渡す。依存2940。
   - 2947：`pc88.fs` の実プロセス試験を `test-cli.ps1` へ追加。依存2946。
   - 2948：`--headless` なしの起動をホスト画面・入力へ接続。依存2946・2341。
   - 2949：`--help`と文書の一致を確認し2342を受け入れ照合。依存2947・2948。
- 2726実GUI確認は未実施（利用者）。

**作業上の注意**
- 全試験はPowerShellツールから直接 `.work/perf/run-all-tests.ps1 -Out <json>` で実行（Git Bash経由ではBYEなしの試験がstdin待ちでハングする）。前回結果 `.work/perf/tests-2939.json`。
- Sigmaの検索順序は約16個まで。`cli-run.fs` はZ80を1つ残すので、装置定義は別セクションでONLYから組み直す。src fileの二重includeは `[UNDEFINED] ... [IF]` で防ぐ。
- `src/fdc-seek.fs` は定義wordlistをPC88-FDCのまま残すため、`scheduler.fs` を先にincludeする。
- `FDC-SEEK-TIMER-BIND` はqueueが空かreset直後（initializer内）で呼ぶ（古いevent idを捨てるため）。

## 2026-12-16：2665 OPN driverと固定ymfmの結合比較

固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` と、実OTB/OC/OD rawからheld DACまでを比較。短64 native prefixと262,144 CLK長列の3,641点は完全一致、0 mismatch。2つの独立driverを同一schedulerで交互動作させた列も各3,641点、計7,282点exact。固定Sigma0.15.3/Zig0.17.1。

実CPU OUTの開始CLK7/18/29/40、命令終了cycle44、driver journal CLKとfloor stamp 1752/4507/7261/10016nsを確認。YMFMのdata write log CLK40とも一致。raw順序違反・過去時刻拒否とdriver boundary/delivery/replay試験、独立OPN phase/timer/timed-bus/FM原本比較を再実行し成功。詳細とrendererの4clock境界制限は[audio/OPN_DRIVER_REFERENCE.md](audio/OPN_DRIVER_REFERENCE.md)。

**制限**: CPU fixtureはROMではなく人工OUT命令列。原本rendererが4clock境界外イベントを拒否するため、非整列CLK7/18/29のaddress-only履歴はForth journal検査のみ。原本log/outputは整列CLK40のdata writeと無音72frameで照合した。実ROM、host PCM、実機音声、SSG resampling、PIC gateは対象外。

## 2026-12-16：2709 OPN driverのprescale・warm・例外境界

2709の受け入れとして、`opn-driver-boundaries.fs`（1992）、`opn-driver-delivery.fs`（8615）、`opn-driver-reservations.fs`（899）、`opn-driver-raw-plan.fs`（112）、`opn-driver-raw-replay.fs`（81）を固定Sigma 0.15.3でPowerShellからtests/audio cwdにて実行。合計11,699 checks、全て0 failures。未知ワード・再定義warningなし。

3 scaleそれぞれ32段のnative FM状態/DACを独立FM部品と照合し、scale間9遷移・独立周期期待値・uint32 index wrap、同CLKのclass0 timer→class1 raw→class2 native、CSM、Timer A/B、WARMのpure予測、timer成功後のnative失敗prefix、capacity/serial/generation/取消/複数context、STOP/CONTINUEとheld DACを確認した。実OTB raw replayと予約交換は2772試験で別途確認済み。同一scheduler callback内の実OTBポート書込みを同時刻timer/native間へ挟む結合は未確認であり、合格範囲として主張しない。wrapは境界値の注入で、自然時間の長時間運転ではない。

ソース変更なし。結果文書のみ更新。ROM、host PCM、実機音声、独立ymfm原本との全体比較は未実施。後者は2665の対象。

## 2026-12-16：2771 raw後のtimer/native pure予測

2771で`OD-RAW-PREDICT`を追加した。live timer objectを複製・実行せず、raw後のA/B timer期限と次native CLK/indexをscalarとOPH scratchから予測する。ADDRESSのprescale選択、DATA 39のtimer start/stop・Timer B初回phase、WARM停止、現在期限保持と非timer DATA no-opを扱う。未処理class0期限、無効operation引数、元時刻以前のnative予約は拒否する。条件分岐の偽経路で条件値を明示破棄し、data stackに残さない。失敗時はscratchを清掃し、元errorを再送出する。

新規112 checksを追加し、既存control245、control-boundaries1010、driver-reservations899、lifecycle2379、delivery8615、boundaries1992と合わせて計15252 checksをtests/audioとrepository rootの両cwdで成功。各テスト0 failures、未知語・再定義warningなし。成功・拒否時ともdriver/backend/queue bytes、serial/count、data stack不変を確認した。raw予測は次段2772でOC-FIREと接続する。

## 2026-12-16：2708 binding/health段階を検証

2769でOD-INITからOCへtrusted owner/PLAN/COMMIT/ABORT tupleを登録し、同一tupleのみ再設定可能とした。/OCは2848byte（header20CELL=160byte、slot168byte）。private health checkerはregistry確認後にcached identityとACTIVE/poisonをpureに判定し、owner0 manual経路を維持する。OD-CANCEL成功・callback faultからOCへsticky STOPを通知し、初発error/CLK/IDを保持。STOP後のADDRESS/DATA/WARMはdriver/backend/slot/event/serialを変えず拒否される。

control245、control-boundaries1010、driver-reservations899、driver-lifecycle2379、driver-delivery8615、driver-boundaries1992 checksをtests/audioとrepository rootの両cwdで成功。未知語・再定義警告なし。次は2770のOC-FIRE内PLAN→OB-REPLAY→COMMIT/ABORTと実raw交換。2465 VRAM待ちは利用者選択により追加根拠まで保留、2726実GUI確認は未実施。

## 2026-12-16：2767総合境界と親2707受け入れ

全3scale/9遷移、uint32 INDEX注入のwrap16→88/52/40、late timer→人工raw→native順、STOP/CONTINUEの非0 held DAC保持、先行timer成功prefix後のnative事前失敗、満杯126foreignと偽FIREを確認。新境界1992/配送8615/予約905/lifecycle2280をメインが両cwdで成功、rootの関連音源全10本は51449 checks、0 failures。独立レビュー追加重大懸念なし。

総合試験でCANCELの不具合を2件再現・修正した。別IDで同bankを参照するOD-FIREを残してunregisterする旧動作（ECOUNT1/REGISTERED0）は、全取消前の共用queue監査で拒否する。bank交替後の診断ID0/CLK0は、安全な固定4bank選択により実activeID/CLK72を保持する。POPPED診断の正式清掃は維持した。詳細 [OPN_DRIVER.md](audio/OPN_DRIVER.md)。

2765/2766/2767により親2707のtimer/native配送を受け入れる。2708 OC自動交換、2709全体境界、2665独立ymfm比較は後続。2465 VRAM waitは資料不足のため追加根拠まで保留する。調査2764/2768は完了済みでruntime未変更。2726実GUI確認も未実施。

## 2026-12-16：2766 timer配送の統合

実timer POPから元CLKのA/B期限をscalar予測し、OPH BEFOREで次native未消費を確認、全予約preflight後にOB-ADVANCE-TO一回、実両deadlineとphase一致後に後継COMMITする。OPTコピー実行はしない。offgrid73→145/heldDAC/CSM、B初回1081→reload2233、A/B同1152→人工raw class1→native1152を独立期待値で確認。9329は旧中間実装の定数として保持し、現配送経路では使用しない。

メインdelivery8615/予約905/lifecycle2280両cwd、OB5436/OC244/境界1010/OPH29017/OPT249/OTB1701成功。独立レビュー重大不整合なし。2767の全scale/wrap/配送故障総合と2708 OC自動交換は未着手。詳細 [OPN_DRIVER.md](audio/OPN_DRIVER.md)。

## 2026-12-16：2768 M88 wait候補の追加調査

固定M88 `1c48d83070202eef43ab00db757131d0cc4768cc` に具体的なmode/表示/bank/port40別wait tableがある。メインも表selectorとCPU消費経路を照合した。4MHz通常経路の数値は内部T加算として解釈できるが、FASTFETCHのinline即値byteなどで加算が異なり、全M1/RD/WRへ同じ値を加えるとM88とも一致しない。表30対comment42の由来とSR実機測定根拠は未確定。原本は独自再利用条件でありコード/tableを転写せず調査のみ。詳細 [VRAM_WAIT_M88.md](VRAM_WAIT_M88.md)。

2465はruntime未変更・未完了。実機仕様を優先して追加根拠まで保留する案を推奨する。M88を参考に近似設計を先行するなら、実機保証との違い・加算範囲・権利条件を先に整理する必要がある。

## 2026-12-16：2765 native配送の統合

header21の実POP能力とprivate guard下で、元CLKのscratch BEFORE→SAMPLE→後継予測と全事前検査→OB-NATIVE-STEP一回→実phase一致→後継COMMITを接続。/OD624維持。POPPEDを取消数へ数えず、未知timer pointerは参照前に全proofで拒否する。失敗後はguard/能力/scratchを清掃し、backend成功prefixと元error/CLK/実POP IDを保持してSTOPする。

メインdelivery8066/予約905/lifecycle2280両cwd、OB5436/OC244/境界1010/OPH29017成功。独立レビューでも重大不整合なし。通常scale6で128 nativeを独立direct FMの全byteとDACで比較し非0音のheld、fullqueue127foreign、late6実POPも確認した。timer配送2766/全scale・wrap等の総合2767、OC自動交換2708は未着手。詳細 [OPN_DRIVER.md](audio/OPN_DRIVER.md)。

## 2026-12-16：2764 VRAM wait根拠の調査

2764は [VRAM_WAIT_FINDINGS.md](VRAM_WAIT_FINDINGS.md) に固定MAME/QUASI88と補助記事の事実・未確定・機種差・接続点・追加測定案を記録。メインも原本とローカルsourceを再確認した。指定2参照からSRの正確なVRAM wait値/位相は確定できず、QUASIのfetch近似をVRAM全accessへ拡張する根拠もない。親2465のruntimeは変更せず未完了。近似を採用するなら忠実性方針としてレモンの判断が必要。資料が揃うまで実wait導入を保留することを推奨する。

独立した音源2707は2765 native/POP後継、2766 timer/scalar、2767配送順/故障結合へ編集前に分割。2765を担当が実装中で、後続2766/2767は未着手。

## 2026-12-16：2722 OPN所有放棄と親2706受け入れ

OD-ABANDONはidle/self/registry/guard、STOP又はNOTREADY、global E-COUNT0を変更前に検査し、旧OC/OBや壊れたactive/candidate pointerを辿らず自分の固定bank/scratch/planを清掃してregistry解除する。初発ERROR/CLK/IDを保持し、未記録なら−9325/−1/0。メイン2280 checks両cwd、予約905/OB5436/OC244/境界1010成功、独立レビューで重大不整合なし。他owner/controllerは修復しない。壊れたsourceで使える診断はERROR系/POISONEDに限り、DAC/NEXT getterは呼ばない。

2718/2719/2722の成果により親2706のimmutable予約coreは受け入れ可能。実timer/native clock更新とPOPPED後継は2707、OC接続は2708に残る。2465は資料不足の可能性を調査中で、子2764に根拠を整理する。2726実GUI確認も未実施を維持する。

## 2026-12-16：2763 CPU/DMA実frame結合の受け入れ

実MAIN/SUB→実VFの2000 DMA byte→MAIN/SUBを共有ringへ記録し、tag/受信順、CPU端点ns、DMA address/TC/実occurrenceとlate appliedを独立期待値で検証。メインで外部行bufferを含む19領域比較へ補強し最終14051 checksを両cwd成功、記録有無で全byte一致。容量2では先頭CPU2件を保持し2002件dropを診断、foreign hookからの明示復旧と両hook解除も確認した。

メインの通常/debug回帰はそれぞれcore2802/memory3818/DMA1916、各8536 checks成功。通常runtime branchは維持。詳細 [BUS_DMA_TRACE.md](BUS_DMA_TRACE.md)。実VRAM wait/BUSREQ法則は2465、ROM実行や性能測定は未実施である。

## 2026-12-16：2719 OPN予約交換coreの統合

/OD624を維持し、trusted内部OD-PLAN/COMMIT/ABORTでQUEUED予約の2bank交換を実装した。元payload不変、net容量/exact serial/generation/範囲/class-device順序の事前検査、COMMIT再検査、旧取消確認→新追加→active切替、初発errorと診断保持を確認。メイン905 checks両cwd、OB5436/OC244/境界1010成功。独立レビューで保持kindの順序再検査漏れを発見し旧実装の成功を再現後に修正、再レビューも解消確認。lateはSCHED-NOWではなくLAST occurrence/orderで判断する。

callback本処理・POPPED後継予約は2707、OC自動接続は2708の未実装。global reset後のregistry公開解放は2722で対応するため、親2706はまだ未完了。詳細 [OPN_DRIVER.md](audio/OPN_DRIVER.md)。

## 2026-12-16：2762 CPU/DMA共有ringの統合

2721と親2714をc39fa42/2fe9d7aのpush・remote照合後に完了。2715は編集前見積り45〜50分のため、2762共有ringと2763実frame結合へ分割した。2762は既存BT/DT/CPU/VF無変更で両debug hookを同時所有する独立adapter。tag+元payload80byte、実callback受信順でCPUとDMAを区別し、ns sortやline内時刻を創作しない。メインレビューと76 checks両cwd、BT110/DT57成功。詳細 [BUS_DMA_TRACE.md](BUS_DMA_TRACE.md)。2763の実frame/late結合は後続。

## 2026-12-16：2721 frame-end DMA traceの統合

実画面の確認を保留して独立作業を継続した。2721はdebug限定のTEXT-DRAW scopeへ実VF occurrence/SCHED-NOWを接続。recordは対象ROWだけmarker1、scope外/別ROWはmanual0/−1/−1。例外後も前scope・foreign observerを保持し、成功byte prefixを戻さない。メインの新規18040 checks両cwd、既存manual57/register1791/通常debug DMA125・TEXT3152794・frame188は全て成功。通常ROWと通常video-frameは基点93de2c3とverbatim一致。詳細 [DMA_TRACE.md](DMA_TRACE.md)。2715 CPU/DMA結合はまだ未実施。

2719 OPN2bank交換は別担当が実装中。callback実処理2707、OC接続2708はまだ未接続。2726の実画面キー/focus/通常closeは、利用者許可取得後もツールが拒否したため未検証のまま。

## 2026-12-16 11:54 JST：入力reset実装と自動結合確認、実画面操作のツール制約

採用方針は「resetでかな/Caps OFF、通常キーは現在のphysical snapshotを反映」。2723 focusは `5d4b0ba`、2727 dearmは `44cbe40`、2728 cold close/abandonは `f301233`、2725 reset再構築は `7dcc208` として検証・push・remote照合・tque完了済み。親2724も完了。旧節の「未統合」「方針未選択」は解消した。

2726は自動結合試験707 checksと実際の操作確認demoのmock試験48 checksをメインが両cwdで成功確認。キーボード全15本は10,731 checks、0 failures。詳細は [KEYBOARD_RESET_INTEGRATION.md](KEYBOARD_RESET_INTEGRATION.md)。demoはROM不要でF6かな、F7Caps、F9reset、Esc終了。実ウィンドウとLIFE READYまでは確認したが、Computer UseによるFORTH/Sigma操作が自動承認レビューで拒否されたため、実キー/focus/通常closeは未実施。2726と親2418は完了にせず、このアプリ操作許可をレモンに確認する。既存Ctrl受け入れは取り消さない。Linux/macOS実操作も未実施。

レモンの「OK」により対象アプリ操作の許可は取得済み。新しいウィンドウで再試行しても同じアプリ操作拒否となったため、許可待ちという記述は解消し、ツール制約による未検証へ更新する。確認用プロセスは両方とも固定exeとの一致確認後に停止済み。同じ許可を再度求めず、手動確認またはツールの対象アプリ操作が可能になった後に2726を再開する。

2719音源2bank予約交換、2721 DMA frame-end trace、2722音源registry公開解放は未着手。タグ・リリースは作成しない。

## 2026-12-16 11:21 JST：入力reset方針の確定と作業再開

レモンが「reset時かな/Caps OFF、通常キーはクリア後の現在状態を反映」を採用し、「すすめて」と指示した。以前の保持/全解除の二択と確認待ちは解消した。[KEYBOARD_RESET_DECISION.md](KEYBOARD_RESET_DECISION.md) とDECISIONS.mdへ反映。native RESYNCのatomic bitmap copy/旧queue ACKをreset境界とし旧eventを新epochへ再生しない。保持中toggle sourceもheld/countに記録し、release後の新pressまでOFFを維持する。

2418を2723 focus試験、2724入力終了、2725reset再構築、2726結合試験へ分割。2724は編集前調査で30分超と判明し、2727dearm/proofと2728cold終了/abandonへ再分割。2725は2727に依存、2726は2723/2724/2725に依存する。2723と2727は専用ファイルを分けて分担中。runtimeはまだ統合前であり完了扱いにしない。

## 2026-12-16：2705・2711のメインレビューと再検証

- ローカルHEADとGitHubのmainは `2ed0c7a71fd236b22ee0ceced824b5acf52ed9b6` で一致することを本日確認した。既存5ファイルの変更を保持してレビューし、追加修正を要する問題は見つからなかった。下記の旧「統合レビュー未実施」は、この2タスクのレビューについては本節で更新する。
- 2705：OB-MUTABLE/TIME-CHECK/WORK事前計画、guard下のOPT更新、成功後のphase/NOW commit、例外時の元error・成功済みexpiry・status保持とWORK清掃を、OB/OPT/OPHの実装と追加試験で照合した。
- 2711：old poll、FIFO入口、最終result、transfer後SYNC、backendの例外順序、実POPと偽FIREの区別、CPU実行中とscheduler observer中のlifetime拒否を、adapterと試験の期待値で照合した。runtimeの追加修正は不要だった。
- 固定Sigma実行版のSHA256は上記既存値と一致した。Windows PowerShellでリポジトリ直下と `tests/` の両cwdから各19本を実行し、全て終了コード0かつ `N checks, 0 failures`、未知ワード・再定義警告なしを確認した。

| 試験群 | 本数 | 各cwdのchecks |
| --- | --- | --- |
| audio：opn-backend/control/control-boundaries/timed-bus/timer/phase | 6 | 37,657 |
| disk：fdc-*.fs全件 | 13 | 662,724 |
| 合計 | 19 | 700,381 |

再実行は `.work/sigma-fixed/bin/sigma.exe` へ各試験のパスを渡す。`tests/` cwdでは実行ファイルの絶対パスと `audio/...` / `disk/...` を使う。`rg --files` のWindows形式のパスをそのまま渡すとSigmaの相対INCLUDEが失敗したため、試験引数を `/` 区切りへ正規化して全件実行し直した。`git diff --check` も指摘なし。

2705は `d8af4821c9d84f147d01b9676b90ef61b46a97e6`、2711は `20ee7345c63fd5ed0938c7aa3ee51da50a49c958` としてそれぞれコミット・プッシュし、各時点のHEADとリモートの一致を確認してからtqueへ証拠を記録し完了にした。2026-12-16の利用者指示10・11により、検証後のタスク単位のコミット・プッシュと、利用者確認が必要な事項までの継続作業は許可済み。タグ・リリース公開は含まない。次は親2702の受け入れと2703の停止/reset/時刻上限検証を進める。

現在のtqueクライアントは1.0.0。サーバー方式で参照できる。更新直後に終了コードを確認し、3（結果不明）なら同じ更新を再実行せず要求IDを `tque request` で照会する。4は未送信なので再実行できる。番号は削除後に再利用されないがrenumberは残るため、更新前のタイトル・親の照合を続ける。

2702の受け入れ文書は `fad5340` でpush・remote一致確認後にtque完了。2703は `tests/disk/fdc-sub-lifecycle.fs` の200 checksを追加し、FDC全14本662924＋scheduler control80＋OC244/境界1010、計664258 checksを両cwdで成功。停止保持、2context切替、FDCとOCのreset前解除、解除なしresetからのFDC単独復旧がOCを直さないこと、initializer失敗、通常100ms98pollと注入した大時刻/後続overflowを確認した。runtime追加変更は不要だった。詳細はFDC_SUB.md末尾。

最新指示8に従い、独立した2713 CPU trace adapterを分担してメインレビュー待ち。2706は編集前調査で30分超と分かり、2718初期化/START/CANCELと2719予約交換計画へ分割した。2719は2718完了に依存する。各担当は専用ファイルのみ編集し、tque更新/Git操作はメインが行う。

2703は `372bcb8` でpush・remote一致確認後に完了。全子孫の完了と受け入れを照合し、2696→2687→2649→2438も同検証証拠でtque完了にした。空commitは作成していない。2439のseek/recal/drive選択は未着手。

2713は `src/z80/bus-trace.fs`、`tests/z80/bus-trace.fs`、`docs/BUS_TRACE.md` を追加。メインレビューで別active領域へのPOP出力の変更前拒否を補強し、110 checks両cwd、observer168、通常/debug core各2802をメインで成功確認した。満杯は先頭を保持し欠落数を飽和加算する。CPU本体/ABI/vendor変更なし。2714 DMA markerと2715結合は未実施。

2713は `010097a` でpush/remote一致後にtque完了。2714は調査で30分超と判明し、2720手動traceと2721 frame-end batch接続へ分割。2721は2720完了に依存。2720はCPUと独立したcompiletime opt-inを追加し、通常ROWをverbatim保持。新規57 checks両cwd、既存DMA1791/CRTC DMA125/TEXT3152794/frame188（後ろ3本は通常/debug両方）をメインで成功確認。frame batch時刻・2715 CPU/DMA結合は未実施。

2720は `b1eaa18` でpush/remote一致後にtque完了。2718の音源予約基盤は/OD624でconstructor/START/CANCEL・native0の実予約を実装し、メインレビュー後206 checks両cwdとOB5436/OC244/境界1010を成功確認した。実POP owner/ID/pointer破損と偽FIREを区別し、registryで未知pointerの参照を防ぐ。callback本処理は未接続で実POP時に-9329で明示停止する中間成果。2bank交換2719、自動clock2707、OC統合2708は未実施。source不一致後のregistryをglobal reset後に明示解放する公開lifetime経路も残る。

2718は `2a4f81a` でpush/remote一致後にtque完了。registry公開解放の未実装部分は2722として親2706へ登録し、2719の2bank実装完了後に扱う。2706はまだ完了にしない。2719・2721・2722は未着手で、担当への次の実装依頼はまだ出していない。

2418は現keyboard host/control/pumpを読み取り照合し、warm reset後の入力状態だけが利用者の選択待ちであることを確認した。[KEYBOARD_RESET_DECISION.md](KEYBOARD_RESET_DECISION.md) に保持案（推奨）と全解除案の影響・根拠・既存の失敗停止契約を記録した。案は未採用であり、入力helper/runtimeはまだ編集していない。選択後に2418をfocus試験、cold終了、warm専用rearm、結合試験へ分けて再開する。過去のCtrl受け入れを確認待ちへ戻さない。

以下は2026-12-15時点の引継ぎ記録であり、上の更新と区別する。

---

更新: 2026-12-15 22:16 JST。引き継ぎ作成のため状態を再確認した。今回、実装の追加、Gitコミット・プッシュ、tque更新は行っていない。

## 次の担当が最初に読むこと

- アシスタントはロク、利用者はレモン。リポジトリは `D:\home\source\forth\PC8801emu`、Windows PowerShellを使う。
- 利用者の最新依頼は「引き継ぎを作成して」。この文書を作成した時点では、実装の再開を依頼された扱いにしない。
- 利用者がチャットに示した最新のAGENTS.md指示を優先する。コミット・タグ・プッシュはその依頼で明示された場合のみ。リポジトリ内AGENTS.mdには以前の継続作業・自動コミット許可が残っているが、最新の利用者指示と区別する。
- 質問にはまず回答し、修正を勝手に始めない。重要な仕様不明点は先に確認する。未実施・仮説・担当報告・メインの確認結果を区別する。
- tqueの番号は振り直され得る。操作前にタイトルと親を再照合する。tque更新はWindows側メインだけ、他OSとサブエージェントは参照のみ。
- 作業開始時にタスク番号・名前・終了予定時刻（JST）を表示する。30分以上なら着手前に子タスクへ分割する。`[P]` は依存完了後に並行分担できる意味。
- 本体はForth Sigmaのみ。Python/C++は検証補助に限る。固定Sigma本体・vendor原本を変更しない。プロジェクト内Z80派生ソースの変更には出典・MIT表示と検証を残す。
- リポジトリ外・外部アクセスは最新の利用者のアクセス規則に従う。既に許可された範囲はリポジトリ内AGENTS.mdに記録されている。Queued follow-up inputsは使わない。

## 現在のGitと未統合成果物

ローカルHEADと `git ls-remote origin refs/heads/main` はともに以下で一致した。

```text
2ed0c7a71fd236b22ee0ceced824b5acf52ed9b6
Verify FDC poll capacity serial and cancellation boundaries
```

引き継ぎファイルを追加する前の未コミット変更は次の5ファイル。ステージ済み変更はなかった。

| タスク | ファイル | 状態 |
| --- | --- | --- |
| 2705 OPN backendのtimer-only時刻更新 | `src/audio/opn-backend.fs`、`tests/audio/opn-backend.fs`、`docs/audio/OPN_BACKEND.md` | 担当の実装・検証報告済み。メインで主要試験を再実行済み。統合レビュー・Git/tque完了処理は未実施 |
| 2711 FDC通知とbackendの段階別例外 | `tests/disk/fdc-sub-boundaries.fs`、`docs/FDC_SUB.md` | 担当の検証報告済み。runtime変更なし。メインで境界試験を再実行済み。Git/tque完了処理は未実施 |

この文書自身 `docs/HANDOFF.md` も未コミットの成果物。既存5ファイルの変更を破棄しない。

直近の完了コミット:

| 短縮SHA | 内容 |
| --- | --- |
| 2ed0c7a | 2710 FDC容量・serial・取消境界 |
| 6c8b965 | 2712 opt-in Z80 bus observer |
| 40be07c | 2704 OPN driverの設計 |
| 1e280a2 | 左右Ctrlの実操作記録、2417関連の完了 |
| 5a46122 | Shift・かな・Caps・特殊キー実操作記録 |
| 29faab8 | 2463 CRTC周期算出の受け入れ |
| 5fd3991 | 2701 FDC lost IDの明示復旧 |
| 737dba2 | F8 GRAPHの実操作記録 |

## 実行環境と今回の再検証

固定実行ファイルは `.work/sigma-fixed/bin/sigma.exe`、Sigma 0.15.3。

```text
SHA256 46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82
Sigma参照リビジョン 1ebef4af1f6ae4713af9ce15a7d7a2860543969a
```

上記参照リビジョンは既存のSPEC.md・VALIDATION.mdと照合した。実行ファイルのSHA256は今回再確認した。外部の別Sigma実行ファイルと混同しない。

今回、リポジトリルートから次を再実行し、表示を確認した。

```powershell
& .\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-backend.fs
# 5436 checks, 0 failures
& .\.work\sigma-fixed\bin\sigma.exe tests/audio/opn-control.fs
# 244 checks, 0 failures
& .\.work\sigma-fixed\bin\sigma.exe tests/disk/fdc-sub-boundaries.fs
# 5370 checks, 0 failures
git diff --check
# 指摘なし
```

終了コード0だけではForthの未知ワード等を見逃し得るため、必ずchecks/failuresの出力も確認する。Forthは大文字小文字を区別しないので、ローカル名が既存ワードを隠さないよう注意する。

## キーボード: 実操作の確認は完了

詳細は [KEYBOARD_DEMO.md](KEYBOARD_DEMO.md)、[KEYBOARD_US_DECISION.md](KEYBOARD_US_DECISION.md)、[KEYBOARD_SPECIAL_DESIGN.md](KEYBOARD_SPECIAL_DESIGN.md)。

- US物理配置。93 scan mapping、90 virtual targets。
- GRAPHはF8。左右Altは割り当てない。ChatGPT等に奪われるAltの代替として利用者が了承済み。
- F6=かな、F7=Capsはトグル。Shift/Ctrl/GRAPHは押している間だけ有効。
- F1～5はPC-88 f1～5、F11=STOP、F12=COPY、End=HELP、PageUp=ROLL DOWN、PageDown=ROLL UP。
- F8単独とF8+A、左右Shift単独と同時保持、かな/Caps、上記特殊キーは利用者ログで確認し記録済み。

最新Ctrlログ（2026-12-15 UTC12:13:45）では、左 `scan=224` 単独、右 `scan=228` 単独、右down→左down→左up→右upを確認した。

```text
KEY TARGET id=71 press=3 release=3 held=0
KEY SUMMARY raw=8 aggregate=6 ctrl-max-sources=2 failed=0
KEY CLEANUP owner=0 binding=0 open=0 cleanup-error=0 last-error=0
RUNNER EXIT code=0
```

左を離しても右が押されていればCTRLは解除されず、最後の右解放で解除された。左右入力と二source集約は受け入れ済み。再度同じCtrlテストを要求しない。ただし当初の「右だけ反応する」という表示の原因や、個別の色の視認まで解決したとは主張しない。runtimeの修正は行っていない。

`physical-key-input=not-verified` はrunner単体で物理入力を自動判定しないという表示。利用者ログによる受け入れ結果とは別。

`.work` のログは同じLogPathで上書きされる。Shift等の以前のログは後続実行で上書きされたため、文書ではチャットに提示されたログを根拠と明記済み。

## 2418 focus/reset/終了: 調査のみ、実装前

2418「[P] フォーカス喪失とリセット・終了を実装」はtodo。担当 `/root/core_design_review` は読み取り調査のみで、変更していない。2713のCPU ringも未着手。

担当調査による重要点:

1. 固定Sigmaの通常focus lossは `WM_KILLFOCUS → Tracker.releaseAll()` の合成release（kind2）。履歴欠落・overflow時だけkind3 snapshotとなる。既存KHは両経路でmomentary解除とかな/Caps保持に対応する。
2. window close後はavailable=falseになり、KIPのguardで残releaseをdrainできない。終了前に入力を停止・解除・自分のpendingを取り消す必要がある。
3. kind3 snapshotの多数差分はKIの16slotを超える可能性がある。現契約はfront全commit・成功prefix保持・FAILED/STOP。全同時押しを必ず解放配送できる保証はない。
4. warm resetでは既知のphysical held/countとかな/Capsを保ち、native queueを捨てず、新backendへfrontをcloneする案。固定MAMEのSR keyboard resetが空実装であることが根拠。これは互換方針の提案で、実機測定済み仕様ではない。
5. KI再初期化で世代が変わる一方、通常 `KIP-SOURCE!` はall-upを要求する。通常のsource切替条件を緩めず、reset専用rearm入口を設ける案が必要。FAILED入力をwarm保持だけで復旧扱いにしない。

参照: [固定MAME pc88_kbd.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.h#L22)。次の担当は実装前に上記方針と受け入れ範囲を確定すること。利用者了承済みの仕様として扱わない。

30分を超えるため、再開時は次の案を各約20分の子タスクとして登録してから実装する。現時点では未登録。

- focus release/resyncの受け入れ試験: 通常release、snapshot、短打prefix、トグル保持、16slot超の失敗停止。
- input dearm・cold終了helper: STOP、自KIO/KIP解除、自KI pending取消し、cold入力OFF、HW-CLOSE。foreign event/hook保持、close失敗時owner保持と明示再試行。
- warm checkpoint・専用rearm: global RESET前の全owner解除と後の再構築を分け、世代・同一借用先・backend基準を検査して既知入力を維持。
- focus/reset/終了の結合試験: 実IN、別機器event保持、prefix失敗、新旧世代、warm/cold差、close失敗復旧。

実GUIでのfocus試験は未実施。Computer Useのnative pipeが `os error 2` で利用できなかった。別手段でGUI操作済みと報告しない。利用者へ実操作を依頼する場合は、コマンドと順番を通常のチャット本文に書く。

## 音源: 次は2705のレビューと統合

設計は [audio/OPN_DRIVER_DESIGN.md](audio/OPN_DRIVER_DESIGN.md)、現状は [audio/OPN_BACKEND.md](audio/OPN_BACKEND.md)。

2705の担当 `/root/hardware_references` は編集を終了し、所有権を返している。`OB-ADVANCE-TO` を追加し、未処理native<Tを拒否、native==Tは消費せず、timer-only時刻更新を行う。/OB=2408Bを維持。FM全体の進行・held DAC・SEQを勝手に更新しないが、timer経由のCSM作用は生じる。

担当報告: backend5436 checksを2回、OC244、OC境界1010、OTB1701、OPT249、OPH29017 checks成功。メインによる今回の再実行範囲は前掲のbackendとOCのみ。

| 次の番号 | 内容・依存 |
| --- | --- |
| 2706 | immutable予約・取消。2705完了後 |
| 2707 | timer/native配送。2706完了後 |
| 2708 | OC journal replayと予約交換。2707完了後。現在は2769を受け入れ、2770でFIRE内統合を実装中 |
| 2709 | prescale/warm/例外境界。2708完了後 |
| 2665 | 全体を独立ymfm原本と比較。driver完了後 |

設計上timerはclass0/device4、rawはclass1/device0、nativeはclass2/device0。元CLKを保持し、各timer/native最早1件だけ予約する。timer予測でOPT全体をコピーして実行すると共有FMを変更し得るため、read-only scalar予測とOPH scratchだけを使う。

2708の2769で/OCを2816→2848Bへ拡張し、旧live contextは再利用しない。2770にjournal replayとの自動交換が残る。error9320～9329はdriver用予約。MAIN PIC接続、host PCM出力は未完了。

## FDC: 次は2711のレビューと統合

現状は [FDC_SUB.md](FDC_SUB.md)。2711の担当 `/root/rom_module` は編集終了済み。

- 今回追加は段階別observer/backend例外、実POPとfake FIREの区別、guard・元error・commit保持、lifetime再入の検証。runtime変更なし。
- 担当報告ではFDC全13本662724 checksがリポジトリルートと別cwdの両方で成功。今回メインは境界5370 checksを再実行した。
- 2711はtque上todo。完了処理後、2710と合わせ親2702の受け入れを照合する。その後2703「停止・reset・時刻上限」を開始する。
- 2703のSTOP/CONTINUE、全controller整合を保つglobal RESET前解除、2context、整数上限・長時間は未着手。
- 親2696→2687→2649→2438は受け入れを確認してから閉じる。seek/recal、media読書き、F8 motor/TC、実ROMのディスク起動は別途残る。

RECOVERは停止・idle・global queue空を確認して保存ID/期限だけを解除する診断API。FDCやCPUを進めず、自動CONTINUEしない。global RESET後は他controllerの保存IDも整合させてから再開する。

## CPU/DMA・描画

- 2463 CRTC周期算出は既存実装と試験で受け入れ済み。geometry epochと整数ns算出はあるが、実VRAM waitやline内DMA bus時間の保証ではない。
- 2712 debug bus observerはコミット済み。ロード前 `PC88-Z80-TRACE-BUILD` によるopt-in、通常OFF枝は従来primitiveを保持、/CPU=4664B。詳細は [BUS_OBSERVER.md](BUS_OBSERVER.md)。
- 2713 bounded CPU trace ring、2714 TEXT DMA実転送とbatch marker、2715両traceの結合はtodo。順に依存する。
- CPU記録はkind/address/base/start/end/addedTと時刻、MAIN/SUB識別を対象とし、ROM byte/opcode値を出力しない。
- 現DMAはframe-end batchを含む。markerを明記し、line内の未観測bus時刻を捏造しない。実wait lawは後続2465。
- GVRAM・palette・ALUの部品試験は完了。ROMによる全画面描画、raster、実待ち時間の完成を意味しない。

## 目標と未完了の大枠

PC-8801mkIISR標準、2×2D、YM2203、漢字第1水準、N/V1S/V1H/V2（既定V2）。詳細は [DECISIONS.md](DECISIONS.md)、全体計画は [PLAN.md](PLAN.md)。

CLI・BASIC結合、DISK-BASIC、host音声、代表作の実動作、3OSのGUI/音、性能、単独配布は完了扱いにしない。過去のCPU測定は実時間に対し約5.486倍遅く、性能課題が残る。今回の再測定値ではない。

ROMは `roms/`、Git対象外。私有ROM・D88・T88をGitや配布物へ追加しない。私有データ共有は Windows `C:\Users\n_fuk\Dropbox\.agent` と相手側 `~/Dropbox/.agent`。

Linuxは `fuk@192.168.12.12`、macOSは `fuk@192.168.12.16`、両方のrepoは `~/source/forth/PC8801emu`。WSLを使わない。SSH/Codex起動の確認と、現時点の到達性・GUI/音の検証は別。

## 再開時の順番

1. 最新の利用者依頼・Git規則を読み、`git status`、HEAD、tqueタイトル/依存を再確認する。この文書の番号を固定値と考えない。
2. 実装再開の依頼があれば、既存5ファイルを保持したまま2705と2711をレビューし、必要な回帰試験を行う。Git操作は最新依頼の許可範囲で行う。
3. 2418のwarm/cold方針と失敗停止の範囲を確定し、子タスクを登録する。確定前に推測でhelperを実装しない。
4. 依存完了後、2706音源、2703 FDC、2713 CPU計測を担当ファイルを分けて進められる。共有schedulerや所有権APIの変更はメインで調整する。
5. ルーチン試験の完了と、利用者しか確認できないGUI/音・仕様判断を分けて報告する。Ctrl入力は再び確認待ちへ戻さない。

## 2026-12-16：2772 OC FIRE raw replayと予約交換

2772「OC FIREのraw replayと予約交換を結合検証する」は検証完了。OC-FIRE内をPLAN→OB-REPLAY→COMMITとし、replay例外時はABORT後に元OB errorを再送する。`OD-FIRE-PLAN`はraw OBRからbackendを検証し、registryからdriverを特定してraw予測とtrusted PLANへ接続。公開`OD-PLAN`は従来どおりcore-entry検査を使う。

新規`tests/audio/opn-driver-raw-replay.fs`は81 checks。実OTBのADDRESS45→ADDRESS39→DATA1後のbackend sequence3、address39、TimerA deadline/successor73728、native successor72を確認。順序・容量拒否、停止owner拒否、replay失敗時の元OB-DIVERGED-ERROR保持と候補ABORTを含む。失敗注入は、OCのraw hook内で実`OD-FIRE-PLAN`を実行した後にbackend addressを崩す。最初はテスト定義内で`'`を使っていたため実行時XTが積まれずstack underflowしたが、`[']`へ修正して解消。

関連音声8試験（control245、control-boundaries1010、reservations899、lifecycle2379、delivery8615、boundaries1992、raw-plan112、raw-replay81）は計15,333 checks、全て0 failures。PowerShellからtests/audio cwdとrepository root cwdの両方で実行し、計30,666 checks成功。実ROM/host音声/実機音声は未実施。HEADは2771の`a0d77e4cab13887eee7e131f38d1e699ff151263`で、2772のcommit/pushとtque更新は未実施。
