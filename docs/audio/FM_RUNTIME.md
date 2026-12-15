# Forth FMレジスタ状態（2477）

`src/audio/fm-state.fs` はYM2203の3チャネル・12オペレータのレジスタ状態を扱う。このファイル自体は波形・位相・EGの進行を行わない。位相の独立更新は [FM_PHASE.md](FM_PHASE.md)（2479）に追加した。attack/decay/sustain/releaseのEG進行は [FM_ENVELOPE.md](FM_ENVELOPE.md)（2480〜2482）に追加した。単一operatorと全8algorithm/feedbackは [FM_CHANNEL.md](FM_CHANNEL.md)（2483〜2486）で扱う。CSMの明示Timer満了通知と自動キーは [FM_CSM.md](FM_CSM.md)（2599）で接続した。実Timer期限の生成は [OPN_TIMER.md](OPN_TIMER.md)、SSG-EG全8modeは [FM_SSGEG.md](FM_SSGEG.md) に実装結果を記録する。CPU bus/host audioへの時刻接続は後続。C++を実行時にリンクしない。

## APIと配置

`PC88-FM` vocabularyで `CREATE context /FM ALLOT` により呼出側が領域を確保し、最初に `context FM-RESET` を実行する。contextはCELL境界に配置する。各APIのcontextは最後の引数。グローバルな選択中の機器は持たない。

| API | スタック・意味 |
| --- | --- |
| `FM-RESET` | `( fm -- )` 冷間初期化。レジスタ/位相/キー/カウンタ/予約は0、EG attenuation=1023・stage=release4、FM-MODIFIED=7 |
| `FM-WARM-RESET` | `( fm -- )` EG counterとprepare countを保持してreset。dirty=7 |
| `FM-WRITE` | `( value register fm -- )` レジスタ書込み・ラッチ・通常キー更新 |
| `FM-REG@` | `( register fm -- byte )` **診断用の有効レジスタ像** |
| `FM-OP-OFFSET` | `( channel slot -- offset )` 論理slot 0..3（O1..O4）からレジスタオフセット |
| `FM-KEY-MASK@` / `FM-KEY@` | `( channel fm -- mask )` / `( channel slot fm -- flag )` 通常キー保持 |
| `FM-ALGORITHM@` / `FM-FEEDBACK@` | `( channel fm -- value )` 各3ビット |
| `FM-CH-FREQ@` | `( channel fm -- packed )` 通常のBLOCK:FNUM |
| `FM-OP-FREQ@` / `FM-OP-FNUM@` / `FM-OP-BLOCK@` | `( channel slot fm -- value )` CH3特殊モードを反映 |
| `FM-OP-REG@` | `( base channel slot fm -- byte )` base=0x30,40,50,60,70,80,90 |
| `FM-DT@`, `FM-MULTIPLE@`, `FM-MULTIPLE-X2@`, `FM-TL@`, `FM-KSR@`, `FM-AR@`, `FM-D1R@`, `FM-D2R@`, `FM-SL@`, `FM-RR@`, `FM-SSG-EG-ENABLE?`, `FM-SSG-EG-MODE@` | `( channel slot fm -- value )` ビットデコードのみ。MULTIPLE-X2は0→1、その他→2倍 |

channel=0..2、slot=0..3、register/value=0..255。範囲外や不正なparameter baseは `FM-ARGUMENT-ERROR` (-8900)。書込み引数の検証は状態変更より先に行う。contextポインタの有効性・確保サイズは呼出側の責任。

配置定数はバイト単位。先頭256バイトが有効レジスタ像、`FM-LATCHES` から2CELLが通常/特殊の共有上位ラッチ。続く `FM-EG-COUNTER` (=272byte) の1CELLが全operator共通のuint32 EG x.2カウンタ。続く `FM-PREPARE-COUNT` (=280byte) と `FM-MODIFIED` (=288byte) の各1CELLを2598で追加した。`FM-CHANNELS` (=296byte) から3個の `/FM-CHANNEL` (=8CELL)：キーmask、algorithm、feedback、FB older/newer/in/capture-pending（cell3..6）、予約1CELL。`FM-OPERATORS` から論理channel-major・slot順の12個の `/FM-OPERATOR` (=16CELL)：通常key Boolean、`FM-OP-PHASE` (=1CELL) のuint32位相、cell2..5にEG attenuation/stage/applied normal-key/inverted（最後はSSG-EG後続用）、cell6にCSM live、予約9CELL。`/FM` はSigmaの8バイトCELLで **2024バイト**（2480で2008、2598で2024へ拡張）。予約領域はresetで0にし、今回のwriteでは更新しない。将来の拡張を可能にする余白であり、実機内部状態の配置を表さない。

2480ではglobal counter1CELLを追加したため、FM-CHANNELS以降のoffsetは8byte移動した。callerは再ロードした `/FM` と配置定数で領域を再確保する。旧raw contextの保存互換は対象外。EGステージ定数と配置定数は循環includeを避けるためfm-state.fsに置く。

## 固定根拠と採用した挙動

参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。レジスタ処理の翻訳部分はBSD-3-Clause派生で、著作権・条件・免責全文をForthファイル先頭にも保持。独自の配置/API部分は本プロジェクトのMIT。

- [opn_registers_base::reset/operator_map/write](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L65-L192)：OPNレジスタはゼロreset。論理O1/O2/O3/O4のオフセットはchannelを足した0/8/4/12。レジスタ順を論理slot順と混同しない。
- A4..A6のhighは**通常群で共有する1個**のラッチにlow6ビットを保持し、その後のA0..A2のlow書込みが対象チャネルのhighも確定する。AC..AE/A8..AAは別の共有ラッチ。highだけでは有効像を更新しない。A3/A7/AB/AFは無視。
- ymfmがラッチ置場に借用するB8..BFへの外部書込みを無視する。本実装はラッチを別領域に置くので、そのレジスタ像は0のまま。ymfmの非公開診断配列とのバイト一致は主張しない。
- KEY ON 28のbits4..7をO1..O4に保持する。low2bits=3はキーに影響せずraw28のみ記録。YM2203ではbit2は無視（OPNAの追加3ch選択を実装しない）。今回のキー値は通常キー源であり、CSM自動パルスやEG遷移ではない。
- [cache_operator_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L279-L299)：27のbits6..7が非ゼロのときだけCH3はO1=A9/AD、O2=AA/AE、O3=A8/AC、O4=A2/A6を選ぶ。特殊周波数自体の原本波形照合は [CH3_EXPECTATIONS.md](CH3_EXPECTATIONS.md)。
- [各getter](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h#L199-L238)：ALG/FB、DT/MULTIPLE/TL/KSR/各rate/SL/RR/SSG-EGをdecode。D1R bit7はOPNA用AMなので今回のOPNではdecode対象外。

`FM-REG@` は実機I/O読出しではない。YM2203はFMレジスタの一般readbackを提供しない（[ym2203::read_data](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp)）。他の256内アドレスも診断像には保持するが、SSG/LFO/OPNA等の機能が動くという意味はない。I/Oポート・ステータスとの接続は後続タスク。

## 実行試験

PowerShellで `& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-state.fs`。

初回実行版はSigma **0.15.2**だった。その後 [固定版検証記録](../VALIDATION.md) の新ビルドSigma **0.15.3** で **2380 checks, 0 failures** を再確認した。2479の位相領域割当て後も2380項目を再実行し成功。位相更新の新規試験79項目は [FM_PHASE.md](FM_PHASE.md) に別記する。`python scripts/snapshot-ymfm.py --verify` も原本10ファイルの一致を確認した。

全領域reset、2contextの非混在、全12slot・全7parameter groupの対応、通常キーON/OFF・無効ch・OPNA bit、共有highラッチと通常/特殊の独立、特殊周波数4slot、64通りのALG/FB、引数拒否時の不変性を試験する。2480ではreset期待をEG初期値へ更新し、予約領域を含む全byteも検査して **2412 checks, 0 failures** を確認した。レジスタ状態試験とattack原本比較の結果は区別し、後者は [FM_ENVELOPE.md](FM_ENVELOPE.md) に記録する。合成音声・実機・EG全段階は未検証。


2486ではchannel予約cell3..6を `FM-CH-FB-OLDER / FM-CH-FB-NEWER / FM-CH-FB-IN / FM-CH-FB-PENDING` と命名した。構造サイズ・offsetは移動せず `/FM`=2008のまま。reset値は全4field=0で、既存state試験 **2412 checks, 0 failures** を保持する。CLOCK→getter→CAPTUREの順序はFM_CHANNEL.mdに従う。

## prepareとwarm reset（2598）

2598でheaderを2CELL増やし、channel/operator以降が16byte移動した。callerは `/FM`=2024で再確保し、旧raw context保存の互換性は扱わない。cold resetはprepare count=0、dirty mask=7。warm resetはEG counterとprepare countを保持してdirty=7とする。レジスタ/位相/通常キー/EG/feedbackはresetする。clock prescale・timer等は別のOPN contextの責任で、このhelperに含めない。

[engine.clock](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1280-L1302) の `modified != 0 || prepare_count++ >= 4096` を翻訳した。dirtyが非ゼロならcountの加算を短絡し、全12operatorのprepare後count/dirtyを0へ戻す。その後cleanの4096tickではprepareせずcount=4096となり、4097tick目にprepareして0となる。FM-CHANNEL-CLOCKが駆動する。低levelのFM-EG-PREPARE/FM-OPERATOR-CLOCKは従来どおり呼出し毎にprepareするので、engine tick経路へ重ねて呼ばない。

[engine.write](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1398-L1420) に従いFM-WRITEはbyte検証後に全chをdirtyにする。無効frequency channel A3/A7/AB/AF、非公開B8..BF等の無視されるwriteもdirtyとなる。FM-WRITEはFM engine単位の低level入口で、0..15を直接渡してもengine.writeと同様にdirtyとなる。実YM2203バスのSSGアドレス0..15は既存OPN-DATA!が分配しFM-WRITEへ渡さないため、dirty/countを含む全FM contextが不変。

[engine.reset](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1218-L1239) はprepare count/env counterを代入せずmode0書込みでdirtyを付ける。FM-WARM-RESETはこの保持範囲を実装する。OPN側の従来のEGcounter手動save/reset/restoreはこのhelperへ置換が必要で、メイン担当が統合する。

固定Sigma0.15.3・SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` でstate2429、新prepare297、CH3 44、channel86、operator24、attack73、decay45、release116、phase79、tables67343、既存OPN3724項目が成功。全256有効engine addressのdirty、引数/sequence拒否の全context不変、4097tick境界、dirty短絡、warm/cold保持範囲、バスSSG16アドレスの全FM不変を確認した。

`python scripts/check-fm-prepare.py --sigma ./.work/sigma-fixed/bin/sigma.exe` は検証専用C++14 subclassから原本protected count/dirtyを直接読み、12operatorのEG attenuation/stage/applied KEY/位相整数部まで **12000tick・624000整数exact**。通常write、無視アドレス、warm reset2回と、dirtyなしの診断用直接normal-key注入によるperiodic prepare観測を含む。直接注入はバス操作ではない。Forth2回一致と3変造拒否も成功。warm直後の保持count自体は単体、次tick以後の原本一致はtraceで確認する。

`.work/fm-prepare/result.json` に実compiler版/command、入力/出力/Sigma hashを保存。Zig0.17.1 C++14 O2、Sigma0.15.3。canonical SHA256: `9c978510d3b56628a7a4f2eb26d36723eec324748a5eac459347a4df1f8c935c`。`--help`確認済み。原本10ファイルsnapshot verify成功、C++は検証専用でruntimeへリンクしない。

既存channel checkerの2583549 scalar行（canonical `0809612f05df28cc8480778a59d87938885c905c2ea825b212d1be31f2ba1c58`）、11一般case753664frame、4CH3 case262144frame、feedback/CH3各81920frameの実ym2203 native波形を再比較し、全て整数exact・旧hash維持。CSM通知/自動KEYは次2599、実TimerA接続・SSG-EG・実機一致は未検証。


2599: operator予約cell6をFM-OP-CSM-LIVEへ割当て、normal|CSMのprepare時合成とCSM消費を追加した。サイズ2024/offsetは不変。TimerA mode80専用通知・IRQ enableとの独立・warm reset・原本4000000整数と実ym2203 720000frame exactは [FM_CSM.md](FM_CSM.md)。低level PREPAREとengine cadenceの区別を維持する。
