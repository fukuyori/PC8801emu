# 3チャンネルFM出力（2488）

`src/audio/fm-chip.fs` は既存Forth FMをチップ単位で使うための独自MIT接続。`PC88-FM-CHIP` vocabularyで、caller-owned `/FM`=2024byteを借用する。新しい状態やglobal contextは追加しない。

| API | 契約 |
| --- | --- |
| `FM-CHIP-SAMPLE ( fm -- raw )` | 3channelのDAC前値を加算。純粋getter、加算幅を16bitへ先に狭めない |
| `FM-CHIP-DAC ( fm -- signed16 )` | 加算後に既存FM-DAC-ROUNDTRIPを適用。純粋getter |
| `FM-CHIP-STEP ( fm -- signed16 )` | CHANNEL-CLOCK→DAC getter→CAPTURE-ALLを1回ずつ実行 |

STEP前には前tickのcaptureを完了させる。既存pendingがあればclock開始前に−8907で拒否する。getterとSTEPはchipclock/nsを自動で進めない。実tick時刻や標本保持、prescale変更は後続の音源時刻driverの責任。FM内部はForthだけを使い、ネイティブコードをリンクしない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/fm-chip.fs
python scripts/check-fm-ssgeg-pcm.py --sigma ./.work/sigma-fixed/bin/sigma.exe --chip-api
python scripts/check-fm-ssgeg-pcm.py --help
```

固定Sigma0.15.3で3,007 checks成功。SSG-EGを含む全12operatorを1000tick進め、STEPと明示したpublic API列の値・全FM状態を比較し、getterの純粋性とpending拒否時不変を確認する。ALG7全carrierの人工peakでは加算前のraw±98,016を保ち、DAC後だけ32767/−32768へ制限する。

公開チップAPIで生成する21caseの1,890,000 native標本、混合3profileの1,500,000状態整数が原本とexact一致し、2回再現・69負例拒否を確認した。18caseはSSG-EG全8mode/disabledをfast/slow attackで比較し、3profileは12operatorのmode分散・ALG/FB・通常KEY・CSM・共有周波数・warmを比較する。全channelの連続書込・release後の静音と再発音を含む。詳細は [FM_SSGEG.md](FM_SSGEG.md)。

2488では、2556で再採取した通常EG/prepare/全ALG・feedback/CH3/CSM基準も現在runtimeのhashで一致することを確認した。数値とcanonicalは同文書に記録する。レジスタの一般readbackは診断APIであり、実YM2203のreadbackとはしない。IRQとtimer coreは別モジュール、CPU bus・ホストPCM/resampling・他OS・実機は未確認。
