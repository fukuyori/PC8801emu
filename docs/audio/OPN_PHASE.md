# MAX fidelityのOPN native位相core（2628）

`src/audio/opn-phase.fs` は固定ymfmのMAX fidelityに合わせ、4chip-clockの出力gridとnative FM clockの発生数/次時刻を計算する独立MIT実装。FM operator/EG、SSG、timer、CPU、schedulerを進める機能は持たない。frontの高速な位相計数と、後続backend driverの1sample進行で同じ法則を使えるようにする部品である。

2628で整数coreと単体試験を作成し、2629で実ym2203のsample index/native counter比較を追加した。結果は後節へ記録する。PCM/busへの接続はまだ行っていない。

## 固定根拠と対象

参照はymfm `7c14828549bcfc0fde5347aa32518eb25386d68b`。

- [ym2203::generate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L855)：MAXでは出力sampleのindexがrepeatの倍数のときにclock_fmを呼ぶ。
- [update_prescale](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L893)：MAXのrepeatはscale6→18、3→9、2→6。出力間隔は入力4clock。
- [resampler index更新/constructor/configure](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L484-L561)：sampleごとにindexを1増やし、constructorは0、configureはindexをresetしない。[型](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.h#L407-L413)はuint32。
- [ym2203::reset](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L709)：resampler indexやprescaleをresetしない。cold constructorとは区別する。

これらの仕様を参照し、head/full-wrap/tailの算術とcaller-owned配置/APIを新しく構成した。原本のコード・コメント・定数表を取り込んだ翻訳ではない。原本はBSD-3-Clause、Copyright (c)2021 Aaron Giles、本coreはMIT。MIN/MED fidelity、host resampling、ハードウェア自体でのcounter wrapの挙動は対象外。

## APIと配置

`PC88-OPN-PHASE` vocabulary。`CREATE phase /OPH ALLOT` の後に `phase OPH-INIT`。contextはCELL整列した有効な非重複領域をcallerが確保する。`/OPH`=6CELL、Sigmaの8byte CELLで48byte。

| API | 意味 |
| --- | --- |
| `OPH-INIT ( phase -- )` | cold: NOW=0、次grid=0、index=0、累積FM ticks=0、scale6。明示cold再初期化は新しい世代の時間原点 |
| `OPH-BEFORE ( at phase -- )` | grid点がstrictly < atの出力sampleを高速計数。NOW=atへ。sample@atは含まない |
| `OPH-SCALE! ( scale at phase -- )` | 旧scaleでBEFORE(at)を終えた後にscaleを変更。index/累積値をresetせず、以後の倍数判定だけが変わる |
| `OPH-SAMPLE ( at phase -- native-due )` | at=次gridだけ許可。1出力sampleを消費し、native FM clockならTRUE、それ以外FALSEを返す |
| `OPH-WARM-RESET ( at phase -- )` | BEFORE(at)を行い、reset時点でのindex/累積値/scaleを維持する。FM/SSG/timer reset自体は別module |
| `OPH-TICKS@ ( phase -- count )` | 1 cold世代中で自然増加する非負signed64の累積native FM ticks |
| `OPH-INDEX@ ( phase -- uint32 )` | 次の出力sampleの32bit index |
| `OPH-NEXT-SAMPLE@ / OPH-NEXT-NATIVE@ ( phase -- at )` | 次の出力grid点/次のnative FM更新点 |
| `OPH-NOW@ / OPH-SCALE@ ( phase -- value )` | 最後の操作時刻/scale。全getterはcontext不変 |
| `OPH-COUNT ( index samples scale -- native-ticks )` | 独立した純粋整数計数。index0..2^32−1、samples0..TIME-MAX、scale2/3/6 |

配置cell0..5はself mark、NOW、次grid時刻、次index、累積ticks、scale。getterはmarker/field範囲/4clock grid/time windowを検査するが、任意の不正なプロセスポインタを安全に読める保証ではない。raw cellの直接変更や内部helperの直接呼出しは外部APIに含めない。次2629のverification fixtureで内部状態をseedする場合は試験用と明記する。

## 同時刻の順序

順序はtimer/device期限→CPU bus操作→出力sample。同時刻のBEFORE/SCALE/WARMはsampleより先に実行する。

cold BEFORE(0)ではsample0を含まずticks=0。同じBEFORE(0)を繰り返しても0。sample0を消費するとticks=1となり、次gridは4。標準scale6でBEFORE(72)はsample0..68を消費し、ticks=1/index18。sample72を消費した後にticks=2となる。従ってwrite@72-before-generateのTimerBへ渡す値は1であり、単なるelapsed/dividerを使わない。

SAMPLEを実行した同じ時刻へBEFORE/SCALE/WARMで戻ることは-9142。無言で次clockへ繰り上げない。SAMPLEの二重実行、次gridを飛ばしたSAMPLE、時刻逆行も拒否する。BEFOREの同時刻繰返しは、まだその時刻のsampleを消費していなければ許可する。

NEXT-NATIVEは次indexから通常の次repeat倍数までの距離と、uint32が0へwrapするまでの距離の小さい方を採る。wrap直後のindex0もnativeなので、無限精度indexのmoduloへ置き換えない。例えばindex=2^32−4は全scaleでnative、その16clock後のwrap index0もnativeとなる。

frontはBEFOREの高速経路を利用できる。backendはFM updateを飛ばさず、NEXT-NATIVE/1sample進行を用いて必要なFM-CHIP-STEPを呼ぶ。BEFOREの計数だけを行って、FM operatorを後からまとめて進める契約ではない。PCM/SSG出力とscheduler接続は後続。

## O(1)の大きなjump

W=2^32、repeat=3×scale。連続するsample index範囲[start,start+length)の倍数個数を `ceil((start+length)/repeat)−ceil(start/repeat)` とする。

計数対象を最初のwrapまでのhead、完全な周回、最後のtailへ分ける。完全1周のnative数は `ceil(W/repeat)`。したがって処理量はjumpの長さに依存せず、サンプルごとのloopを回さない。N全体をindexへ直接足さず、N mod Wだけを足して32bitへmaskする。

1周はscale2/3/6で715827883/477218589/238609295 tick。2周はその2倍。start=0、samples=TIME-MAXの整数期待値はそれぞれ1537228673524957184/1024819116399132672/512409559273308160。これらは整数式の境界定数であり、TIME-MAX sampleのnative実行を行ったという意味ではない。

## 範囲と事前拒否

- -9140: scaleまたは純粋COUNTのindex範囲不正。
- -9141: null/self mark/内部fieldの不正context。
- -9142: 時刻逆行、sample後の同時刻へ戻る操作、次grid以外のSAMPLE。
- 共通TIME-RANGE-ERROR (-8840): 負時刻/負sample数、次grid/次native時刻/累積ticksのsigned64 overflow。

BEFOREはceil除算で必要sample数を求め、`samples <= (TIME-MAX−next_grid)/4` を検査してから乗算/加算する。累積ticksの加算も先に検査する。SAMPLEは次grid+4と、nativeの場合のticks+1を先に検査する。すべて計算を終えてからcontextをcommitし、失敗時は全byteを保持する。

次grid自身が表現可能でも、そのsample後のnext_grid+4を表せなければsampleを処理前に拒否する。最大の表現可能gridはTIME-MAX−3で、この点はBEFOREの未消費点として保持できるが、SAMPLEは次grid overflowで失敗する。native_due=FALSEならticks=TIME-MAXの数値fixtureでも0加算で進行できる。cold以外では累積値をwrap/resetしない。

## 単体結果と残範囲

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/opn-phase.fs
```

固定Sigma0.15.3、SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82` で **29017 checks, 0 failures**。

- 3scale×72開始index（先頭36/末尾36）×sample数0..96を、boundedな1sampleずつの独立したmodulo法則と比較。
- 全9prescale遷移×変更時刻0..80を、boundedなSAMPLE列と高速BEFOREで比較。任意clock、同時刻、repeat変更時のindex保持を含む。
- NEXT-NATIVEを先頭/末尾indexのbounded探索と比較し、選んだ点が実際にnativeであることを確認。全getterのwhole-context不変も確認。
- uint32 wrap直前/直後のnative、累積値の非wrap、warm保持、最大sample数と巨大BEFOREを定数時間で確認。
- 2context、cold、strict-before、72-before-generate=1、逆行/同時刻順、引数不正、next-grid/next-native/ticks overflowでの全context不変を確認。

試験内の逐次sampling探索は小さなbounded範囲の独立照合用であり、runtimeの巨大jumpには使わない。2628単体の時点ではnative sourceの走行比較は未実施だった。2629の比較結果を下記へ追加する。bus/IRQ、PCM、実機、Linux/macOS実行は引続き未検証。


## 2629：実ym2203でのnative比較

```powershell
python scripts/check-opn-phase.py --sigma ./.work/sigma-fixed/bin/sigma.exe
```

固定Sigma0.15.3（上記hash）・Zig0.17.1/C++14 O2で **9734行×12=116808整数exact**。C++ oracleとForthの両方を2回生成して同じ結果を確認した。runtime opn-phase.fsの修正は不要だった。

| 範囲 | 実行/入力 | 行数 |
| --- | --- | --- |
| 自然進行 | epoch0から実generate。全9prescale遷移×18sample位相×4subclock=648caseと初期境界列 | 5846 |
| 明示save-state注入 | 3scale×72index位置×2周回数=432seed、その後はboundedな実generate | 3888 |
| 合計 | 同じ入力をForthへ適用 | 9734 |

自己作成fixtureは `tests/audio/opn-phase-cases.json`、referenceは `tests/audio/reference/phase-clock.cpp`。MAXのsample_rate(3993600)=998400も検査する。12整数は連番、操作時刻、次4clock grid、uint32 index、累積native FM ticks、native低8/低4、prescale、address latch、最後のTimerB初回duration、次native時刻、明示SAMPLEでのnative_due（それ以外-1）。

自然prefixにはstate注入を含めず、実ym2203.generateを最大128sampleずつ実行する。MAXは1sample当たり高々1回のFM clockなので、この範囲のnative8bit差分から失われない累積64bit値を追跡できる。native低8とForth累積mod256、低4とmod16を全行で比較する。elapsed/dividerからcounterを推定しない。

次native時刻もC++側へmodulo式を再実装しない。public snapshotをcloneへ復元し、最大18sampleを実generateしてnative counterが増える最初の点を探索する。ForthのNEXT-NATIVEの式を独立した走行観測で照合する。

### write時刻・prescale・warm

自然prefixでBEFORE(72)は実native counter=1/index18、TimerB value255の即時load/stop probeは初回duration=1080clock、明示sample72後はcounter=2/native_due=1となる。TimerB durationは原本ymfm_set_timer callbackの正の値から採取する。load直後に同時刻で停止し、次のgenerateまでタイマーを残さない。Forth側は実phase countを既存OT-B-CLOCKSへ明示的に渡して照合する。これはTimerB満了/IRQ試験を代替するものではない。

raw address2D/2E/2Fも実chipへ渡す。2Eはscale2ではNOP、scale6から3へ変わる条件を明示検査する。648caseでprescale変更前後の任意clockと同時刻warm resetを通し、index・counterの保持と以後の更新点を照合した。FM/SSG振幅はゼロの人工パッチのみ使う。

### 保存形式のguardと注入試験

固定形式はwholechip482bytes=address1+last-FM4+engine405+SSG56+resampler16。counter低8はwholechip offset15、prescaleは10、resampler index32は466。public engine.save_restoreの405bytesがwholechip[5..409]と一致すること、cold値、各generate blockのindex差分とcounter増分上限を検査する。サイズ欠落、engineとのcounter不一致、不正prescaleを与える3種類のmalformed packetも拒否した。原本10fileのsnapshot verifyとsource manifest/hashを記録する。

注入seedはindex先頭0..35/末尾2^32−36..2^32−1で、周回数0または500000000を指定する。clock=(laps×2^32+index)×4、累積tickのseedは固定整数法則から求め、原本のcounter低8とsampleindexをpublic save_restoreで設定する。その後のsingle sample、raw prescale、warm、周回を跨ぐ短い区間は実generateする。

**注入までの何億周という履歴をnativeで走行したものではない。** fixtureへ与えたprefixと、その後のnative走行による位相/index/counter差分を区別する。Forthでも同じ試験専用seedを使用する。自然進行の648caseとは別集計。

public save_restoreは参照FM cacheをinvalidateするが、今回観測するsampleindex/total clocks/prescaleは変更しない。EG/cache cadence/PCM波形の一致をこの採取器から主張しない。

### 巨大jumpは算術比較として分離

別のhuge.fsでは3scaleそれぞれTIME-MAX−3へ1回でBEFOREした結果と、997個の時刻partitionに分けた結果を照合し、整数期待定数にも一致させた。Forth2回の再現と、partition側のcount変造拒否も確認。ここは算術の整合性試験であり、nativeとの比較フラグはfalse。何十億sampleもgenerateするloopは実行しない。

### 負例・hash・生成物

時刻72のcounter、TimerB初回duration、sample native_due、wrap index、warm後counter、次native時刻の6変造に、よくある4誤実装モデルを加えて拒否した。モデルはelapsed/divider floor、prescaleでindex reset、warmでindex/count reset、無限64bit indexでmoduloを取るもの。計10 trace/model負例、save-format3負例、huge算術1負例。

全行canonical SHA256は `12fa8d0a819d706abc8d1fcc6a1a8db966f4e12f2bdd9a1b493183ec4885e384`。`.work/opn-phase/result.json` に自然/注入の別hash、固定参照SHA、fixture/source/program/output hash、保存形式、実compiler/command、Sigma版/hash、各比較範囲と未実施を保存する。生成input/時刻列/Forth/実行体/cacheも `.work/opn-phase/` 内。vendorは変更していない。Python/C++の--helpも確認する。
