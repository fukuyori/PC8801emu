# CH3モード切替とCSMの組合せ比較（2590）

新しい `scripts/check-fm-ch3-modes.py` は既存の固定CSM oracleとForth採取器を再利用し、モード遷移・通常KEY・満了通知の順序を照合する。指定した因子の全4096組と、cadence/共有周波数ラッチの代表列が原本と一致した。runtimeの修正は不要だった。

参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。検証専用C++は既存 `tests/audio/reference/csm.cpp` のまま。原本・既存checker・runtimeを変更せず、Python標準libのみで入力とForthプログラムを生成する。C++をruntimeへリンクしない。

## 対象因子と4096ケース

| 因子 | 値/数 |
| --- | --- |
| 遷移前27上位bits | 00/40/80/C0の4通り |
| 遷移後27上位bits | 同じ4通り。全16有向遷移に据置も含む |
| 遷移後normal KEY mask | O1..O4の0..15、16通り。遷移前は各bitを反転したmask |
| Timer IRQ enable bits | 00/04/08/0Cの4通り |
| 明示満了通知 | TimerA/TimerB、2通り |
| 同時刻event順序 | 満了→KEY→mode、mode→KEY→満了の2通り |
| 積 | **4×4×16×4×2×2=4096** |

旧/新KEY mask全256組の直積ではなく、補集合への切替により全4slotのON/OFF edgeを通す。normal KEYを保持したCSMは既存8profileと通常回帰で扱う。IRQ enableは各短期scenarioの遷移前後で固定し、enableの途中書換は既存8profileと代表列で扱う。

各scenarioは4 FM tick。tick0でwarm reset後にパッチ・4周波数・旧normal mask・旧modeを設定しclockする。tick1で表のevent列を適用し、tick2で無視アドレスB8へのwriteにより次のprepareを要求する。tick3でwarm resetする。前scenarioからのEGcounter/prepare count保持も原本と同じだが、レジスタ/phase/KEY/feedbackはresetされる。

ALGはnormal mask下位3bitから0..7を選び、FBは0。これはALG/FB全組合せ試験ではなく、KEY/modeの因子網羅を複数routingへ分散するための設定。FB0..7でのCSM波形は既存 [FM_CSM.md](FM_CSM.md) の8profileを保持する。

4096ケースは `itertools.product(before, after, mask, irq, timer, order)` の順で生成し、連続16scenarioを1chunkへまとめる。各chunkでIRQ/timer/orderが全組合せとなる。256chunk全てが成功して初めてresult.jsonのcomplete=trueとなる。`--matrix-chunks 1` 等は所要時間確認用でcomplete=false、長期列も省略するため完了試験には使わない。

## 波形と独立した条件

原本probeはengine.clock/output、protected prepare count/dirty、公開operator/channelの保存値を直接採取する。各tick100整数の形は [FM_CSM.md](FM_CSM.md) と共通。Forth側のpure getter前後では全contextの不変性を検査する。

原本列のexact照合に加え、次を独立して判定する。

- TimerAの通知時点でmode80の場合だけ全4slotのCSM liveが立つ。IRQ enableには依存しない。TimerBと00/40/C0では立たない。
- tick0は旧normal KEY、tick1は新normal KEYと未消費CSMの論理和、tick2は新normal KEYだけ、tick3は全KEY OFFとなる。通常KEY sourceの全4bitはCSMが上書きしない。
- 周波数はnormal=8571、special O1=8809/O2=9001/O3=9213/O4=8571（packed BLOCK:FNUM）。DT0/MULT1なので `step=((FNUM*2)<<BLOCK)>>2` からnormal全slot3032、special4936/6472/8168/3032となる。00だけがnormalを選ぶ。
- tick1のphaseはKEYが0→1のslotだけ0へ戻って新stepとなり、その他は旧phase+新step。tick2はそのphaseへ同じ新stepを加える。mode/周波数writeだけではphaseをresetしない。warm resetのtick3は周波数/phaseとも0。

KEY値の変造とphaseの変造を独立条件にも渡して拒否させる。原本列との単純な等価比較だけで条件の正しさを代用しない。

短期scenarioは4tickの境界試験なので、各caseが聴覚的に十分長い発音をするという主張はしない。native波形も整数exactで比較し、長期CSM列には初期静音とCSM区間の非ゼロを別途要求する。

## cadence境界と共有ラッチ

3本の8500tick列ではmode80・ALG7・normal mask0でtick2にTimerAを通知する。

| 長期列 | 境界で確認すること |
| --- | --- |
| timer-a-at-cadence | tick4099直前count4096でTimerAがdirty4を立て、periodic KEY OFFを短絡してONを維持。新たなclean4097tick後のtick8196で解除 |
| timer-b-at-cadence | 同じtick4099でTimerBはdirtyを立てず、periodic prepareによるCSM解除を妨げない |
| dirty-before-cadence | tick4098のB8 writeがcount4095でprepareし1tick早く解除。tick4099のTimerAで再KEY ON。tick8196のTimerBは再び解除を妨げない |

これらはカウンタ値を直接注入せず、全clockを実行して境界へ到達する。CSM source消費を「次tickで必ずKEY OFF」とする実装や、dirty時にもprepare countを加算する実装を区別する。

512tickの共有ラッチ列は全16mode遷移を32tick間隔で通す。A4 high→A2 lowによるnormal群のch間共有、AD high→AA/A9 lowによるspecial群のslot間共有、normal/special群の独立、無効A7 highによる非更新、KEY mask変更・TimerA/Bを含む。IRQ enable4通りとstatus reset bits=00/10/20/30も配置する。このresetビット列は全因子の直積ではなく代表配置であり、**FM状態/波形への影響**を原本と比較する。Forthのtimer status/IRQ処理自体を検証したという意味ではない。

新単体 `tests/audio/fm-csm-modes.fs` は全16mode遷移について、具体的な共有latchの有効値、mode write前後のphase不変、4slot周波数選択、reset/IRQ bitsとCSM選択の分離、TimerB通知の全context不変を **369 checks, 0 failures** で確認する。

## 実行結果と再現

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-csm-modes.fs
python scripts/check-fm-ch3-modes.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`、Zig0.17.1/C++14 O2を使用した。

| 列 | FM tick / 整数exact | 実ym2203 native frame exact |
| --- | --- | --- |
| 4096短期scenario | 16384tick / 1638400整数 | 294912 |
| 3長期列 | 25500tick / 2550000整数 | 459000 |
| 共有ラッチ列 | 512tick / 51200整数 | 9216 |
| 合計 | **42396tick / 4239600整数** | **763128** |

nativeは実ym2203.generateを4chip clock間隔で実行し、Forthは72clock更新した全3FM channelのraw和を4clock単位で保持し整数DAC roundtripを適用する。SSG3出力は原本側で常時0を要求する。epoch0、event先、DAC後の整数差0、時間ずらし/正規化/位相探索なし。全state/native列はForthで2回生成してexact再現した。

256matrix chunkのstateでは等価比較の1整数変造と独立KEY/phase条件の2変造、nativeでは1整数変造を拒否する。長期3列と共有ラッチ列ではstate/native各1変造を拒否し、合計 **1032負例**。全260列の[state canonical hash,native canonical hash]配列をcompact JSONにしたSHA256は `df9df73181033a7a867129e9a62f234937d2185f249fab0b3951c1882799c3a4`。

生成物は `.work/fm-ch3-modes/` 内のinput、生成Forth、原本/Forth時刻列とresult.jsonのみ。result.jsonに全因子、complete、実compiler/command、Sigma版/hash、入力source/hash、各列のcanonical/output hash、旧基準のmetadata/hashを保存する。Pythonのproject module bytecode cacheは作らない。原本10ファイルsnapshot verifyとCLI --helpを確認した。

旧基準も固定canonicalを検査し、そのmetadata内の入力source hashが現在のファイルと一致することを要求する。別に既存checkerを再実行して維持を確認する。

- CSM8profile: 4000000整数・720000 native frame、canonical hash配列SHA `354aa6df8b365306899f685f1b7b2aa65955c62ea6c9d8a3471597345541158a`。
- normal/CH3 channel: 2583549 scalar行、canonical `0809612f05df28cc8480778a59d87938885c905c2ea825b212d1be31f2ba1c58`。15固定waveと2synthetic nativeも旧PCM hashを保持。
- prepare: 624000整数、canonical `9c978510d3b56628a7a4f2eb26d36723eec324748a5eac459347a4df1f8c935c`。
- EG: 1610716行、canonical `213438a8012eda53e8ae38b9f457c5746300c974f2971372f2685e7b97413cab`。runtime変更なし、現在の入力sourceとの対応も検査。

対象は上表の因子と代表長期列である。Timer満了は引続き明示注入で、実Timer期限生成/status/IRQとのForth統合は2475側の後続。全レジスタ値・考えられるすべてのevent時刻の直積、SSG-EG、実機/host audio、Linux/macOS実行を網羅した結果ではない。
