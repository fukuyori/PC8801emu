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

## 40hの時刻付き接続（2609）

`src/audio/beep-main.fs`、`PC88-BEEP-MAIN` vocabulary。既存RTCのOUT40後置observerへ接続し、RTCのSTB/CLKとlatch処理を保つ。`MAIN-BEEP-ATTACH ( beep -- )` はcallerがINITしたBEEPを単一マシンへ借用し、既存observerを保存して合成する。同一targetへの再attachはcallbackを自己連鎖させない。RTCのports resetでhookを外した後も、再attachできる。

新しいtargetへのbindはqueue空かつ両CPU時刻0だけで許可し、現在40h latchのbit5を時刻0のbaselineにする。CPU実行中・通常scheduler callback中のattachは拒否し、正規machine reset initializerは許可する。targetの寿命は全保留イベントより長く保ち、pending中のdetach/rebindを行わない。単一bindは意図した制約で、複数マシン同時接続ではない。

各OUT40でbit5を1bitの値として保存し、**class1/device0、port handler開始ns**の通知を登録する。callbackは元時刻でBEEP-GATE!を行い、発生時刻とSCHED-NOWの適用時刻を別々に記録する。CPUが先に書いても、共通到達時刻より前にbackend gateを書き換えない。通知の順番は既存queueのtime/class/device/serialに従う。SCHED-STOPは保留を保持し、CONTINUE後に同じ順で配送する。

`MAIN-BEEP-SAMPLE ( now-ns -- normalized )` はbackendのcopyへ、その時刻以下の自分のpending通知だけを順に適用して読むpreview。backend、queue、IRQ等を進めない。単一threadの同期APIで、hook再入中は拒否する。audio標本をclass2で配送する場合は、同時刻class1が先に適用される。

`MAIN-BEEP-PORTS-RESET ( -- )` はqueue空・非実行時に借用を解除し、自分のhookがまだ設定されている場合だけ前observerを復元する。BEEP本体をresetしない。machine resetではSCHED-RESETによるqueue清掃後、ports reset、CPU/RTC/BEEP初期化、再attachの順に行う。IO-RESETだけの再attachでは保留を失わない。最後の登録ID、発生/適用時刻は `MAIN-BEEP-LAST-ID/AT/APPLIED` で診断する。

元RTC writeはobserver呼出前にcommit済み。queue満杯の登録失敗や前observerの例外は元エラーを返すが、RTCや登録成功済み通知を戻さない。hook guardは例外時にも解除する。前observerはgate通知登録後に呼ぶ。無条件の再試行や通知の黙った破棄は行わない。復旧は停止してobserverを修復するかmachine resetする。binding/queue寿命違反は−9082、再入は−9083、不正内部payloadは−9084。

```powershell
.\.work\sigma-fixed\bin\sigma.exe tests/audio/beep-main.fs
.\.work\sigma-fixed\bin\sigma.exe tests/rtc/io.fs
```

固定Sigma0.15.3で新45 checks、BEEP30,014 checks、RTC104 checks成功。実Z80のLD A/OUTで7TのOUT開始marker、複数保留/未来previewの不変、同時刻serial、stop/continue/reset、SUB拒否、queue満杯とRTC commit保持、前observer例外/再入とguard復旧、再attachを確認した。40h bit5の人工CPU経路の確認であり、bit7・host音声・実機の確認ではない。
