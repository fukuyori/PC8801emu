# 標準PC80S31のμPD765A command frontend

2437の調査と実装記録。2634では`src/fdc.fs`にcommand識別・長さmetadataだけを実装した。context/phase/data registerは2635・2636、reset/IRQ、seek、media read等の実処理も後続へ分ける。対象は固定MAMEの標準PC80S31とNEC μPD765A。未実装の処理を成功statusで置き換えない。

## 参照元と機種境界

- NEC発行の[μPD765A/μPD765B datasheet](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/UPD765_Datasheet_OCRed.pdf)。Table2/3/4、印刷5-7、5-11〜5-18をPDF画像でも確認した。メーカー資料のscan/OCR版であり、OCRの列ずれは表画像と照合した。表・図・説明文を転載せず、識別値と状態関係を独自表に整理する。
- 同じくNEC発行の[μPD765A/7265 scan](https://hxc2001.com/download/datasheet/floppy/thirdparty/FDC/NEC/upd765A.pdf)、印刷6-22〜6-24（PDF20〜22頁）のSIS、Specify、invalid説明も画像で確認した。A/B資料と異なる節番号の資料として区別する。
- MAME `922fe7634458e210f17941c021cf597fa391323e`、[pc80s31k.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)の標準device、[upd765.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.cpp)の`check_command` / `start_command` / `execute_command` / `msr_r` / `fifo_r` / `fifo_w`、[upd765.h](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/machine/upd765.h)のbit定義。前者はAngelo Salese / Olivier Galibert、765本体はOlivier Galibert、いずれもBSD-3-Clause。

標準deviceはSUB Z80=4MHz、FDC入力=8MHz、250000bit/s、300rpm、物理drive2台。PC80S31K/VAの8KiB ROM、2DD/2HD、F0 vector、F4 mode、PC/AT DOR/DSR/CCR、CONFIGURE/DUMPREG/LOCK等の拡張は混ぜない。FDC chipのunit fieldは2bitで0〜3のまま保持し、boardの未接続unit2/3を0/1へaliasしない。

8MHzはchip clock、250kbpsは採用media data rateで別の量。8MHzだから自動的に500kbpsへ変えない。300rpmのindex間隔は200msだが、回転・data deadlineの実動作は後続で接続する。MAMEにもclock配置確認TODOがあり、これらは参照実装に合わせたprofileで、実機測定値ではない。

NEC資料はBの最終byte overrun/DRQ解除/clock同期の差を明記する。VERSION応答はA=80H、B=90H。今回はAなので10H系をinvalid80Hとして扱う固定MAME decoder案と整合する。Bや後発super-I/Oの機能を「765共通」として加えない。

## command表

Wはopcodeを含むcommand総byte数、Rは直接result数。`U`はunit/head byte、`CHRN`は4byte、`S`はSRT/HUT byte、`L`はHLT/ND byte。`R7`はST0/ST1/ST2/CHRN。表のmaskは`(opcode AND mask)=値`。上位可変bitはMT=80H、MF=40H、SK=20H。

| command | 値 | NEC表のmask | MAME採用案mask | W / 後続parameter | R | 実行内容の担当 |
| --- | --- | --- | --- | --- | --- | --- |
| Read Diagnostic / Read Track | 02 | 9F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | media後続 |
| Specify | 03 | FF | FF | 3 / S, L | 0 | frontendで実設定を保存 |
| Sense Drive Status | 04 | FF | FF | 2 / U | 1 ST3 | drive signal後続 |
| Write Data | 05 | 3F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | write後続 |
| Read Data | 06 | 1F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | 2440以降 |
| Recalibrate | 07 | FF | FF | 2 / U | 0 | 2439＋SIS/IRQ |
| Sense Interrupt Status | 08 | FF | FF | 1 | 1〜2 ST0[, PCN] | 2438/2439 |
| Write Deleted Data | 09 | 3F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | write後続 |
| Read ID | 0A | BF | 1F | 2 / U | 7 | media後続 |
| Read Deleted Data | 0C | 1F | 1F | 9 / U, CHRN, EOT, GPL, DTL | 7 | media後続 |
| Write ID / Format Track | 0D | BF | 1F | 6 / U, N, SC, GPL, D | 7 | format後続 |
| Seek | 0F | FF | FF | 3 / U, NCN | 0 | 2439＋SIS/IRQ |
| Scan Equal | 11 | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Scan Low or Equal | 19 | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Scan High or Equal | 1D | 1F | 1F | 9 / U, CHRN, EOT, GPL, STP | 7 | scan後続 |
| Invalid（VERSION含むA未対応opcode） | その他 | — | 上の識別に不一致 | 1 | 1、80H | frontend |

固定command03/04/07/08/0Fはbyte完全一致で、上位bitを付けてもそのcommandにはしない。それ以外のMAME識別はlow5bitなので、NEC表が固定0にしているreserved上位bitも受ける。初版はメインの承認に基づきこのMAME aliasを採用した。一次表のstrict maskと同じであるとはしない。

NEC mask列はA/B Table4のbit欄の比較値。Read Diagnosticには同表でSKが描かれる一方、A/7265のRead Track機能説明（印刷6-20）はskip不可とする。この相違をopcode受付maskで実行機能の保証へ変換しない。Read Track実行時のflag扱いはmedia実装時にあらためて確認する。

Seek/Recalibrateのresult0は「完了statusを即返す」という意味ではない。非同期動作と後のSIS resultへ分かれる。NEC Table4とA/7265 Figure4は通常のseek/recalibrate IRQ→SISにST0/PCNの2byteを示す。一方、固定MAME `execute_command`のSISはpending reasonありならST0/PCN、全unitにreasonがなければ80Hだけの1byteになる。MIN/MAX=1/2はこの**条件付きのMAME採用範囲**を表し、一次表の通常resultを1byteへ変更したものではない。IRQ/reason未実装の現段階でSIS resultを生成することもない。

## 実装済みmetadata（2634）

`PC88-FDC` vocabularyの独自Forth/MIT API。command値・長さ・maskという事実を独立tableとして構成し、MAMEのcode/commentの転載・逐語移植はしていない。MAME自体の著作権・ライセンスは上記の通りで、今後codeを流用する場合はBSD全文・変更記録を残す。

ID0=`FDC-CMD-INVALID`、ID1〜15は表の有効command順。`FDC-COMMAND-COUNT`は有効15件で、invalidを含むmetadataのID範囲は0〜15。opcodeそのものとIDを混同しない。

| API | スタック・契約 |
| --- | --- |
| `FDC-DECODE` | `( opcode -- id )`、low8へ正規化して採用maskで識別 |
| `FDC-OPCODE` | `( id -- byte )`、canonical opcode。invalid ID0は診断値0 |
| `FDC-DECODE-MASK` / `FDC-NEC-MASK` | `( id -- mask )`、採用maskと一次A/B表mask。invalidの0は非適用表示で、all-match規則として使わない |
| `FDC-COMMAND-BYTES` | `( id -- n )`、opcodeを含む総W |
| `FDC-RESULT-MIN` / `FDC-RESULT-MAX` | `( id -- n )`、直接resultの条件付き範囲 |
| `FDC-COMMAND-NAME` | `( id -- addr length )`、dictionary内の固定ASCII名 |
| `FDC-INVALID-RESULT` | 80Hというprotocol定数。まだresult処理を実行する機能ではない |

byte入力の正規化に対し、metadata IDは正規化せず、−1/16等を−9200でtable参照前に拒否する。raw table/row helperは内部用でcallerが書き換えない。phase、cold FDC context、FIFO、MSR、IRQ、drive/media stateはまだない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/disk/fdc-commands.fs
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`で392 checks、0 failures。実装maskを再計算しない独立256byte ID oracle、全metadata/name、reserved上位alias、fixed command上位拒否、A Version invalid80分類、byte正規化、全getterの不正IDを検査した。リポジトリ直下と`tests`から実行した。

## MSRとphase

MSRはread-only。標準SUB FA=MSR、FB=data read/write。F8 TC/motorは別のboard接続で、FA writeへPC/ATのDSRを追加しない。bitはRQM80、DIO40、EXM20、CB10、drive busy0F。EXMは資料でいうnon-DMA execution表示で、SpecifyのND bitそのものをそのまま常時MSRへ出すのではない。

固定MAMEに合わせるphase表案（drive busyは別途OR）：

| 状態 | MSRの基本値・条件 |
| --- | --- |
| command待受、収集byteなし | 80 |
| commandの残parameter待ち | 90 |
| execution、byte転送中でない | 10 |
| non-DMA execution、転送active・read方向、未要求 | 70 |
| non-DMA execution、転送active・write方向、未要求 | 30 |
| non-DMA read byte要求 | F0 |
| non-DMA write byte要求 | B0 |
| result読出し待ち | D0 |

根本条件はCB=execution中、EXM=`ND AND transfer-active`、RQM=`internal byte request`、DIOはread方向のactive non-DMA転送または要求中、resultではRQM/DIO/CBが1。DMA経路とDACKは後続で、ND=0にしただけでCPU PIO転送可能とはしない。drive busyはseek/recalibrateと未読完了理由の状態であり、selected unitやCBから自動生成しない。

MSR readはcommand/result位置を進めない。result data readは1byteだけ進め、最後の読出しでcommand待受へ戻る。最終byte以外で勝手に次commandを受理しない。Specifyは3byte収集後に設定を保存してcommand待受へ戻り、resultを作らない。

固定MAMEの不正方向アクセスには独自挙動がある。command待受のdata readはFF、partial commandならFFをparameterとして収集し得る。result中writeは無視される。execution中はbyte requestがある場合だけ転送し、要求なしreadはFF、writeは無視。さらにdata registerアクセスはIRQへ影響し、SIS途中のbusy解除や未読理由の再assertもある。これらはIRQ実装2438/seek2439へhookを残して接続し、frontend段階のIRQ0を完成実装として扱わない。

一次資料のRQM波形を、今回のphase-only coreでµs単位まで再現するとはしない。固定MAMEのcommand/resultは同期的にreadyを返す。ホスト待ち時間記述だけを根拠に独自の固定RQM low timerを加えない。bitcell・byte deadline・overrunは後続media/timer設計で決める。

## runtime/APIの提案

以下は未実装の後続案。全てForth、caller-owned `PC88-FDC` contextとする。固定command9byte/result7byte領域、収集位置、command ID、phase、Specify、transfer方向/active/request、drive busy、後続handler slotを持つ。配置はmetadata child後、他機能用領域と合わせて決定する。

| 候補API | 契約案 |
| --- | --- |
| `FDC-INIT ( fdc -- )` | frontend cold構築。reset IRQを完成したとはしない |
| `FDC-MSR@ ( fdc -- byte )` | phaseとbackend requestからMSRを合成。読出し非消費 |
| `FDC-DATA! / FDC-DATA@` | `( byte fdc -- )` / `( fdc -- byte )`。収集・転送・result drain、方向違いは上記採用方針 |
| handler設定 | command IDごとの実行xt。完全収集後に呼ぶ。未接続の有効commandは診断errorで停止し、invalid80や正常resultへ偽装しない |
| backend用result/transfer API | result bytes publish、byte request設定/消費。人工backend fixtureでphaseの機械部分を検証し、media成功とはしない |

有効だが未実装のcommandはcommand全bytesとIDを保持したexecution入口で診断THROWする案。partial入力へ巻き戻して自動再試行せず、handler追加後の再試験はfresh resetから行う。単なるinvalid opcodeの80H resultとは区別する。backend result publishは長さ・contextを変更前に検査し、範囲外なら状態を保持する。runtimeのcell/byte境界・CATCH cleanup・複数context分離も人工試験する。

CPU port/glue、ns時刻、TC/motor、reset IRQ、4unit reason、seek/PCN、D88 media readは今回のcommand frontendと分離する。人工backend hookはtestで与えるdataを返すもので、未実装実機機能を固定成功値で動かすstubではない。

## 30分以内の子タスク案

全表＋phase/data register＋backend境界を一括にすると30分を超えるため、メインが以下へ分割した。

1. **2634 参照表・decoder metadata**：実装と392 checks済み。disk/ROMは使わない。
2. **2635 context・収集・result drain**：後続。caller context、Specifyとinvalidの実処理、結果1/2/7byte、partial command、境界・2context・不正方向を試験。未実装valid commandのfalse successは作らない。
3. **2636 MSR・実行handler境界**：後続。ND/active/request/direction/drivebusyのMSR組合せ、実行xt、人工byte backend、未接続/throw/不正publish・状態保持を確認。2のMSRをpublicにする場合はこの子で最終統合する。

採用maskは承認済み。後続のwrong-direction挙動、未実装commandの失敗状態は上記案を基に実装前に固定する。reset/IRQは2438、seek/recalibrateは2439、readは2440以後へ依存分離する。現時点はmetadata試験だけで、FDC command executionやmedia転送を実行したとはしない。
