# 仮想時刻とレート

`src/time.fs`の`PC88-TIME`は、ホストの時計から独立した整数ナノ秒を使う。時刻・CPUサイクルは0〜9223372036854775807、レートは1〜同上。範囲外は`TIME-RANGE-ERROR`（−8840）で拒否する。ナノ秒未満を実機の精度保証とは扱わない。

| API | スタックと丸め |
| --- | --- |
| `T>NS` | `( tstates hz -- ns )`、floor(tstates × 10⁹ / hz) |
| `NS>T-CEIL` | `( ns hz -- tstates )`、ceil(ns × hz / 10⁹) |
| `PERIOD-NS` | `( index frequency -- ns )`、原点0からの第index回の時刻。index=0は原点 |
| `TIME-SCALE-FLOOR` / `TIME-SCALE-CEIL` | `( value multiplier divisor -- quotient )`、整数比の汎用変換 |

`UM*`で128bit積を作り、`UM/MOD`で除算した後に64bitへ絞る。積を先に64bitへ丸めない。商がunsignedで収まってもsigned上限を超えたら失敗とし、ceilの最後の加算も検査する。Sigmaは64bitセルが前提。

CPUサイクルからの時刻は累積サイクル総数から毎回計算する。周期イベントも累積indexから計算し、丸めた単一周期を繰り返し加算しない。例えば600Hzの最初の2回は1666666ns、3333333ns、600回目はちょうど1秒となる。

CPUを少なくとも指定整数nsまで動かす期限への変換にはceilを使う。floorで表したあるサイクルの時刻を逆変換すると同じサイクルへ戻るが、整数nsでは区別できない高レート一般について、この往復一致を保証するものではない。実行ループは命令単位の超過を別に保持する必要がある。

## 採用クロックの根拠

- `MAIN-HZ`=3993600。[固定MAME本体](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp)のMASTER_CLOCKは31948800/8。
- `SUB-HZ`=4000000。[固定MAMEの標準PC80S31](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/bus/nec_fdd/pc80s31k.cpp)のサブZ80は8000000/2。同ソースはクロック構成の確認をTODOとしており、この値は参照実装に合わせた初版の方針。実機で測定済みとはしない。

CRTC、FDC、音源等のイベントレートは部品ごとに設定する。画面を固定60Hzとせず、ホスト経過時間をCPUサイクルに足さない。

## 検証

```powershell
sigma tests/time/conversion.fs
```

両CPUの1秒・1年、64bitを超える中間積、signed最大値、ceil境界、600Hzの長期index、MAINの連続10000サイクルの丸め・逆変換と次のnsを検査する。負数・ゼロレート・商のoverflowも失敗として確認する。このモジュール単独ではCPUの同期、I/O配送、実機互換性を検証していない。
