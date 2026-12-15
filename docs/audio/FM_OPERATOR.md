# 単一FMオペレータのサンプル接続（2483）

`src/audio/fm-operator.fs` は位相・EG・対数波形表を接続し、YM2203の単一operatorのDAC前の整数値を返す。通常ADSRに加え、2555で [SSG-EG全8mode](FM_SSGEG.md) を接続した。algorithm/feedbackとCSMは [FM_CHANNEL.md](FM_CHANNEL.md) / [FM_CSM.md](FM_CSM.md) に実装結果を記録する。host audio・resamplingは後続。実行時はForthだけを使う。

## APIと時刻

`PC88-FM-OPERATOR` vocabulary。`fm-envelope.fs` と `fm-tables.fs` は必要時にincludeする。caller-owned `/FM`=2024byteを使う（2598のprepare header追加後）。最初に `FM-RESET` する。

| API | スタック・意味 |
| --- | --- |
| `FM-OPERATOR-QUIET?` | `( ch slot fm -- flag )` raw EG attenuation>896 |
| `FM-OPERATOR-ATTEN@` | `( ch slot fm -- effective-attenuation )` SSG反転後のEGへTL*8を加え最大1023 |
| `FM-OPERATOR-SAMPLE` | `( phase ch slot fm -- raw14 )` 整数phaseの低10bitを使った、変調済み位相を受けるサンプルgetter |
| `FM-OPERATOR-OUTPUT` | `( ch slot fm -- raw14 )` 保存中の位相から値を取得 |
| `FM-OPERATOR-CLOCK` | `( fm -- )` PREPARE→EG clock→全12operatorのphase更新を1 FM tickとして接続 |

phaseは1周期1024段階の**整数部**を渡す。内部のraw32固定小数点位相をそのまま渡すAPIではない。OUTPUTは `FM-PHASE-INDEX@` で小数10bitを除いて使う。SAMPLEの引数は高bitや負数も低10bitに折り返すため、後続の変調回路から整数位相+変調量を渡せる。

getterはいずれも時刻・EG・KEY・位相・counterを進めない。CLOCKはサンプルを返さず、現在の設定で1tick（prescale6では72chip clocks）だけ進める。通常KEY要求はレジスタ書込みで保持し、CLOCK内のPREPAREでedgeを適用する。held/coalesced KEYの契約は [FM_ENVELOPE.md](FM_ENVELOPE.md) に従う。

2483当時はSSG-EGを−8904で拒否し、CSMも未接続だった。2599でCSM、2555でSSG-EGを受理するよう更新した。下記の非SSG式・比較結果は通常EGの基準として保持し、SSG反転/KEY境界と全体比較は [FM_SSGEG.md](FM_SSGEG.md) に従う。

## 固定ymfmからの移植

基準は `7c14828549bcfc0fde5347aa32518eb25386d68b`。Forthへの翻訳部分はBSD-3-Clause、Copyright (c) 2021, Aaron Giles。条件・免責全文をForth先頭に保持。独自API/接続と検証wrapperはMIT。vendor原本は未変更。

- [fm_operator::compute_volume](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L472-L494)：raw EG>0x380ならquiet。phase低10bitで対数波形を引き、EG減衰を加え線形振幅へ変換し、波形符号で正負を付ける。
- [envelope_attenuation](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L763-L785)、[OPN cache](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L329-L343)：OPNではeg_shift=0、AM無し、TLを8倍し、EG+TLを1023へclamp。eg_shiftの既定値は [opdata_cache](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.h#L60-L80)。SSG-EGの反転処理は今回は使わず、enable時は未対応エラーにする。
- [ym2203::clock_fm](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L948-L962)：FM tickの後にチャネル出力を加算し、最後にDAC roundtripを行う。**raw operator値はこのDAC変換前**。

```text
if raw_EG > 896: raw = 0
else:
    effective_EG = min(raw_EG + TL*8, 1023)
    log_wave = waveform[phase & 1023]
    magnitude = attenuation_to_volume((log_wave & 0x7fff) + effective_EG*4)
    raw = (log_wave & 0x8000) ? -magnitude : magnitude
```

最大の減衰入力は2137+1023*4=6229で、既存変換APIの0..8191内。rawは符号を含む14bit範囲（実際のピーク±8168）。DAC後の値・一般的な16bit PCMの正規化振幅とは区別する。

## 原本との整数比較

PowerShell、リポジトリrootで実行:

```powershell
& ./.work/sigma-fixed/bin/sigma.exe tests/audio/fm-operator.fs
python scripts/check-fm-operator.py --sigma ./.work/sigma-fixed/bin/sigma.exe --reference-dir ./.work/audio-main-check
python scripts/check-fm-operator.py --help
```

Sigmaは固定Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` の **0.15.3**、実行版SHA-256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。Zig **0.17.1** の `zig c++ -std=c++14 -O2` で検証専用 `tests/audio/reference/operator.cpp` を構築する。未改変 `ymfm_opn.cpp` を同じ翻訳単位へincludeし、ymfm_ssg.cpp/ymfm_adpcm.cppをリンクする。nativeコードは検証専用で、Forth実行版へ組み込まない。

出力・build/cache/tmpは全て **`.work/fm-operator/`**。`operator.exe`、`dump.fs`、`oracle.txt`、`forth.txt`、`result.json` と4ケースのForth入力/時刻列/PCMを保存する。結果JSONはcompiler/版/command、Sigmaパス/版/hash、固定参照SHA、元manifest/全runtime依存ソース/検証入力/出力hashを記録する。

| raw・中間値・tickの検証 | 件数 |
| --- | ---: |
| 全TL128×全phase1024、EG0 | 131072 |
| EG12値×TL5値×全phase1024 | 61440 |
| 全TLのEG+TL clamp直前/一致/直後×8位相 | 3072 |
| 高bit/負数に相当するwrap phase | 12 |
| 全EG1024×TL5のeffective EG（原本式による中間値） | 5120 |
| 全EG1024のquiet判定（原本式） | 1024 |
| 6種AR、初期点+2048tick×7値 | 86058 |
| 合計 | **287798** |

EG12値は0,1,7,8,15,127,511,512,895,896,897,1023、TL5値は0,1,63,126,127。clamp境界はEG=1023-TL*8の±1を0..1023へ収める。raw比較は実際の原本 `compute_volume(phase,0)` を呼ぶ。effective EGとquietの中間値行は、公開debug attenuation/cacheから上記の原本式を検証wrapperで評価したもので、private methodを呼んだものではない。quiet閾値付近は丸め後のrawがいずれも0になるため、閾値そのものは中間述語でも検査する。

tick列は実原本engine.clockの後に、減衰・stage・raw32位相・counter・raw sample・effective EG・quietの7値を記録。AR=0,1,10,20,29,31、途中TL変更、KEYOFF/ON、DT/multiple・FNUM変更を含む。位相は公開save_restoreの固定10byteから読み、原本コードを改変しない。ForthはFM-OPERATOR-CLOCKを使う。getter前後の**context全2008byte**を比較し、静的な全周期読出しと各tickの読出しで不変を要求する。単体試験も別contextの非混在・全状態不変・quiet/clamp/sign/KEYOFFを確認する。

## 既存4ケースのnative FM/DAC後比較

`fm_single_operator_1..4`（各262144chip clocks）を変更せず使用する。checkerは固定suite/headerとイベント履歴を確認し、**algorithm7、feedback0、選択slotのTL0・他3slotのTL127、SSG-EG0、固定DT0/multiple1、通常KEYは選択slotだけ**という孤立条件を機械検査する。条件を崩したalgorithm、他slot TL、KEY bitの3負例を各ケースで拒否する。

この孤立条件のため、選択operatorのrawをDACへ通すだけで基準FM出力と比較できる。algorithm実装の代わりに一般化したものではない。状態は各ケースでFM-RESETし、JSONのwriteを同時刻内の入力順で適用してからsample処理を行う。

- native FM tickは **time0,72,144,...**。既存原本 [generate](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_opn.cpp#L855-L867) / fidelity最大時のprescale6の18sample反復に合わせる。
- 出力間隔は4chip clocks。native tickだけで状態を進めrawを採取し、次のtickまで保持する。KEYON=1024は次のnative tick=1080でPREPAREされ、KEYOFF=131072も次のnative tickで適用される。遅延補正や位相探索を行わない。
- Forthの `FM-DAC-ROUNDTRIP` を保持rawに適用した値がDAC後FM。元の参照はSSGが静音であることを検証済みなので、既存4出力s32le形式へ `[FM,0,0,0]` として格納して比較する。ここでSSG波形のForth生成を検証したとは扱わない。
- 元のrender-manifest/metadata/入力/PCM/ログ/実行ファイルのhash chainは既存checkerで検証する。getter全context不変、時刻0起点、18sample保持、全65536frameの整数exactを要求し、振幅正規化・clock offset・許容誤差は全て0/無し。

実測: 単体 **24 checks, 0 failures**。原本 **287798行exact**、raw/時系列3破壊負例拒否を繰り返し確認。4ケースは各 **65536frame exact**、各ケースの1整数改変と1frameずらし（計8件）を拒否し、孤立条件の破壊12件も拒否した。再採取でもscalar正規化hashと4ケースのPCM/raw hashは同一。既存release116/attack73/D-S45/state2412/phase79/table67343の回帰も固定Sigma0.15.3で成功した。原本式を含むscalar列の正規化SHA-256は `acef15714b67b889b090e42678e3d6c7d06466c0314b6cc0d4cc170ad43d1bbd`。

4ケースのForth/原本PCM SHA-256は全て `7fac543ecee3d36121fbf0f2ea7de2c514899ee094ac67d226df389c7a1e7824`。保持raw値のJSON SHA-256も全て `318f9c5c66ca61972f2aff64052d8e2e25f6031a7c7ea18dd07e1fe8e2e5c562`。rawとDAC後のhashは形式も量子化も異なるため同一にはしない。

これは単一carrierと特定4入力のForth照合である。一般algorithm/feedback、複数carrierのclip、CSM、SSG-EG、実機音声、host audio/resampling、Linux/macOSは未検証。
