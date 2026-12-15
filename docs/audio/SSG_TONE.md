# SSG tone・固定音量・gate

`src/audio/ssg-tone.fs` は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の `ymfm_ssg.cpp/.h` をForthへ移したBSD-3-Clause派生部分を含む。Copyright (c) 2021, Aaron Giles。条件と免責はソース先頭および `vendor/ymfm/LICENSE` に保持する。caller-ownedな配置と借用APIは独自MIT。

`PC88-SSG` vocabulary。`/SSG-TONE` は8cells。`SSG-TONE-INIT ( raw16bytes ssg -- )` は既存の16個のraw register byteを借用し、toneの3counter/3stateを0へ初期化する。借用元の寿命はcallerが管理し、領域を重ねない。OPNなら `opn OPN>SSG +` が借用元となる。I/O callbackやregister書込みは既存OPNが所有し、toneは書き換えない。

| API | 契約 |
| --- | --- |
| `SSG-TONE-RESET ( ssg -- )` | counter/stateだけ0。借用registerを維持 |
| `SSG-TONE-CLOCK ( ssg -- )` | SSG engineの1tick。入力クロック1tickではない |
| `SSG-TONE-PERIOD@ ( ch ssg -- value )` | 0..4095。coarse上位4bitを無視 |
| `SSG-TONE-COUNT@ ( ch ssg -- value )` | counter診断 |
| `SSG-TONE-STATE@ ( ch ssg -- bit )` | 現在の0/1出力 |
| `SSG-FIXED-OUTPUT ( noise-bit ch ssg -- amplitude )` | 純粋な出力getter、noise-bitは0/1、chは0..2 |

counterを加算してから現在period以上なら0へ戻してstateを反転する。period0と1はどちらも毎tick反転し、period変更ではcounterを消さない。tone/noiseの各disable bitと現在stateをORし、両gateをANDする。両disableの場合は固定DCとなり、muteではない。固定音量0は0、15は16382。raw音量の上位bitはdecode時に無視するが、bit4のenvelope選択は−9072で明示拒否する。

noiseの発振器とenvelope本体は後続2473/2474。ここではnoise状態を明示引数にする。engine tickを実inputclockへ接続するdivider、標本保持、prescaler変更、OPN reset時の自動tone reset、PCM混合とhost出力はこのAPIには含まない。既定prescale6のnative参照では16入力clockごとにSSGを更新し、4clock標本へ保持する。これは比較adapter側で扱う。

null/未初期化contextは−9070、不正channel/register/noiseは−9071。検証失敗はcontextを変更しない。書込み可能なcontextや借用pointerの有効領域はcallerの契約であり、任意pointerの安全性を保証するAPIではない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/ssg-tone.fs
```

固定Sigma0.15.3で61,458 checks、0 failures。全4096periodの初回更新、最大周期と変更途中のcounter保持、全64mixer×16音量×2noise×2tone×3channel、独立context、resetと失敗時不変を確認した。

```powershell
python scripts/check-ssg-tone.py --sigma ./.work/sigma-fixed/bin/sigma.exe
python scripts/check-ssg-tone.py --help
```

2601では既存native参照のtone3件、6,144標本×3channelを整数完全一致で照合した。音量正規化・位相合わせ・許容誤差はすべて0。各caseを新規構築し、書込みはOPN bus APIを通し、SSGは同じraw16bytesを借用する。rendererのtimer期限処理と、generate内部のSSG更新を区別し、明示writeの後にSSG tickを行う。16clock境界以外では保持する。比較器の標本変更・切詰め・1標本循環移動の9負例を拒否した。

原本10ファイルと参照metadata・入力・実行ファイル・PCMのハッシュ連鎖は既存検証器を再使用する。成功報告 `.work/ssg-tone/result.json` は毎回除去してから生成し、Sigma・実装・検査器のhashを保存する。入力クロックdividerは比較adapterにあり、runtimeの時刻接続が完了したことにはしない。noise/EG、実機、host音声は未確認。
