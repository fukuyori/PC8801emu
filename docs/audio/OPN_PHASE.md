# MAX fidelityのOPN native位相core（2628）

`src/audio/opn-phase.fs` は固定ymfmのMAX fidelityに合わせ、4chip-clockの出力gridとnative FM clockの発生数/次時刻を計算する独立MIT実装。FM operator/EG、SSG、timer、CPU、schedulerを進める機能は持たない。frontの高速な位相計数と、後続backend driverの1sample進行で同じ法則を使えるようにする部品である。

この子タスクは整数coreと単体試験まで。実ym2203のsample index/native counterとの比較は次2629で行う。29017項目の成功をnative比較済みやPCM生成済みとは扱わない。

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

試験内の逐次sampling探索は小さなbounded範囲の独立照合用であり、runtimeの巨大jumpには使わない。次2629では実ym2203.generate/save_restoreとsampleindex wrap seedを使い、native低8/low4 counterと自然増加64counterをmodulo比較する。今回まだnative sourceの走行比較、bus/IRQ、PCM、実機、Linux/macOS実行はしていない。
