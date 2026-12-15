# FM SSG-EGの参照入力と状態列（2553）

FMオペレータの90h群にあるSSG-EGを対象とする。SSG音源の3チャンネルとは別の機能。参照は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`（BSD-3-Clause、Copyright (c) 2021, Aaron Giles）。実行版へC++を組み込まず、まず未改変の原本から比較用状態を採取する。

入力は `tests/audio/fm-ssgeg-cases.json`。enabled mode0..7とdisabled対照を、AR31のfast/AR20のslow_attack各profileで作成した計18件。全caseでFNUM=8809、DT0/MULT1、TL0、D1R/D2R28、SL0、RR15から始める。最初の768tickではKEYを保持し、fastの繰返し形状を複数周期通す。各caseは新規engineでresetし、2048FM engine tickを進める。

| tick | 操作 |
| --- | --- |
| 0 | 全patchを設定しO1だけKEY ON |
| 768 / 896 | KEY OFF / 再KEY ON |
| 1152 / 1216 | TL63 / TL0 |
| 1280 | AR31へ変更。途中rate変更と初期attack特例を区別 |
| 1536 | enabledなら(mode+3) mod8へ変更 |
| 1600 / 1664 | SSG-EG disable / 元modeを再enable |
| 1792 | 最後のKEY OFF |

各tickで明示writeを配列順に実行してからengine.clockする。単位はFM engine tickで、音源入力clock/ns/host標本ではない。state/phaseはclock後、operator raw出力はその状態から取得する。

## 8モードと採用する原本規則

根拠は原本 `ymfm_fm.ipp` の [clock_ssg_eg_state](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L623)、start_attack/start_release、clock_envelope、envelope_attenuation。原本の注釈や図を転載せず、後続実装で比較する条件を整理する。

| mode | 反復/保持 | 反転 |
| --- | --- | --- |
| 0 | 反復、SSG再開で位相もreset | 初期非反転 |
| 1 | 1回後に保持 | 最終raw減衰1023・非反転 |
| 2 | 反復、位相継続 | 周期ごとに反転切替 |
| 3 | 1回後に保持 | 最終raw減衰512・反転 |
| 4 | 反復、SSG再開で位相もreset | 初期反転 |
| 5 | 1回後に保持 | 最終raw減衰512・反転 |
| 6 | 反復、位相継続 | 初期反転、周期ごとに切替 |
| 7 | 1回後に保持 | 最終raw減衰1023・非反転 |

SSG状態判定はraw減衰bit9を見て、通常EG更新の前に行う。非attackの線形増分はraw減衰512未満で4倍、attackの指数更新まで4倍にはしない。保持モードのattack中処理、連続モードの再attack、release中の最大減衰強制を分ける。反転は出力時の `(512−attenuation) AND 1023` と通常KEY OFF時の減衰変換へ影響する。KEY ONによる再attackとSSGによる再attackは、位相reset/初期反転設定の扱いが異なる。これらは後続2554/2555でForthへ実装する。

## 採取と検証

```powershell
python scripts/render-fm-ssgeg.py
python scripts/render-fm-ssgeg.py --help
```

検証専用MIT wrapper `tests/audio/reference/ssgeg.cpp` は未改変原本のengine.clock、operatorの公開debug/cache/compute_volumeと公開save_restoreを読む。10byte保存形式はphase0..3、atten4..5、stage6、inverted7、applied KEY8、live KEY sources9。phaseと反転は公開getterにも照合してから解釈する。wrapperへSSG-EGの更新規則を再実装しない。

採取列はtick、EGcounter、raw減衰、stage、raw32bit位相、applied KEY、live KEY sources、反転、operator raw出力、AR/D1R/D2R/RR実効rate、SL、TLの15整数。ケースごとに別processで2回採取し、byte単位で再現を確認する。全18件36,864行・552,960整数を採取した。

独立条件として、KEY edge、disable後の反転解除、disabled対照の非反転、fast各保持modeの最終raw値/反転、mode0/4の複数位相reset、mode2/6の反転切替と位相継続を検査した。各caseのKEY edge変造18件を拒否した。入力header/全18組/byte範囲/時刻順と初期patchを検証する。

原本10fileをsnapshot verifyしてからZig0.17.1/C++14で実行した。`.work/fm-ssgeg-reference/result.json` に列定義、各入力/状態hash、suite/wrapper/checker/vendor/実行ファイルhash、compile commandと実compilerを保存する。開始時に旧成功報告を除去する。

これは**原本の参照状態採取と条件検査**。ForthのSSG-EG、native PCM、実機、host音声はまだ比較しておらず、報告でもfalseとする。Forth側は引き続きSSG-EGを明示拒否する。後続実装では通常EG/CSMの旧基準も保持し、この列と同じ入力・更新順を比較する。
