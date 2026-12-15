# 固定BEEP

`src/audio/beep.fs` は独自MITの整数ns矩形波。固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc8801.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc8801.cpp) にある周波数とgate、[beep.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/devices/sound/beep.cpp) のgate変化時再開・同値保持を仕様事実として参照した。前者はBSD-3-Clause、Angelo Salese、後者はBSD-3-Clause、Kevin Thacker。原本コードやコメントの転載・逐語翻訳は行わない。

標準clock3,993,600Hzを16×13×8で割り、2400Hz、MAIN1664Tで1周期とする。MAME beepは48,000×32Hzの内部標本を使うが、ここではresamplerを移植せず、連続時刻の整数nsで正規化−1/+1を返す。原本の内部標本列や実機アナログ振幅とのexact一致とはしない。

`PC88-BEEP` vocabulary、`/BEEP` は4cells。`BEEP-INIT ( beep -- )` はOFF/時刻0で構築。`BEEP-GATE! ( flag now-ns beep -- )` は非ゼロをONへ正規化し、gateが変わると原点をnowへ戻す。同値writeは原点を保つ。`BEEP-GATE@ ( beep -- flag )` は現在gate。

`BEEP-SAMPLE ( now-ns beep -- normalized )` は純粋なgetter。OFFなら0。ONなら `floor((now-origin)×4800/1e9)` の偶数半周期で−1、奇数で+1。128bit積で計算し、長い時刻での積overflowを避ける。nsで表現できないedgeは、そのedge以降の最初の整数nsで変わる。

gate時刻は単調非減少、sampleは最後のgate操作より前を拒否する。この小context自体には履歴を置かない。先行CPUの40h writeを共通仮想時刻に適用する接続は2609で追加する。null/未初期化は−9080、負数/古い時刻は−9081。callerは領域の寿命・非重複を管理する。

今回の範囲は既存 [BEEP最小入力](CASES.md) の40h bit5固定音。bit7は固定MAME `port40_w` にSING mask解釈のTODOがあり、前回latchのbit7によって強制OFFする処理もある。bit7による直接波形・maskの実機解釈は未確定で、この最小BEEPへ黙って混ぜない。将来bit7を扱う際は独立入力列と仕様判断が必要。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/beep.fs
```

固定Sigma0.15.3で30,014 checks成功。10,000半周期のedge直前・最初の整数ns・直後、signed64最大時刻、同値ONの位相保持、OFF→ON再開、gate正規化、独立context、古い時刻/null拒否と不変を検証した。実CPU40h、実音声、native resampler、実機は未確認。
