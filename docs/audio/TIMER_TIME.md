# OPN timerの周期と期限

`src/audio/timer-time.fs` は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の [update_timer](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1476) と [engine_mode_write](https://github.com/aaronsgiles/ymfm/blob/7c14828549bcfc0fde5347aa32518eb25386d68b/src/ymfm_fm.ipp#L1567) の周期式を独立Forth APIとして構成したMITコード。元コード・コメントの転載や逐語翻訳はない。原本はBSD-3-Clause、Copyright (c) 2021, Aaron Giles。

`PC88-OPN-TIMER-TIME` vocabulary。すべて**音源入力clock**単位で、nsやFM tickと混同しない。

| API | 契約 |
| --- | --- |
| `OT-A-VALUE ( reg24 reg25 -- value10 )` | raw各byteを検証し、reg24×4 + (reg25 AND 3) |
| `OT-A-CLOCKS ( value10 scale -- duration )` | (1024−value10)×12×scale |
| `OT-B-CLOCKS ( value8 scale total-fm-ticks first -- duration )` | 通常16×(256−value8)×12×scale。firstなら括弧のFM tick数から(total-fm-ticks AND 15)を引く |
| `OT-DEADLINE ( now duration -- due )` | 非負nowと正durationを検査し、signed64上限以下で加算 |

scaleは2/3/6のみ。A値0..1023、B値0..255。A最短は1 FM tick、B通常最短は16 FM tickで、初回の補正によって最短1 FM tickになる。total-fm-ticksは外部FM clock driverが保持するnative engine相当の更新回数。単純なelapsed clock÷dividerで代用せず、prescale変更や初回標本時点をdriver側で扱う。

実行中timerの値やscaleを変えても既に予約済みの期限は動かさず、次のreloadで使う。B補正は停止→load時だけ、満了後のreloadでは使用しない。走行・status・CSM・IRQの状態処理は2615、CPU/bus/scheduler接続は2607で実装する。ここにはイベント登録やstatus変更はない。

不正値は−9100、負数時刻/負FM回数/ゼロduration/期限overflowは共通−8840。すべて純粋な算術APIでデバイス状態を変更しない。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/timer-time.fs
```

固定Sigma0.15.3で117,772 checks成功。全1024A値×3scale、rawA両byte全組、全256B値×3scale×32初期phaseの初回/継続、最大FM回数、期限上限と失敗を検証。Bのphaseは16tickごとに繰り返すことも含む。これは算術照合であり、nativeの走行期限列やstatus/IRQ/CSMを実行した試験ではない。
