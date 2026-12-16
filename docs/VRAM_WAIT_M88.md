# M88のwait表とCPU加算条件（2768、親2465）

2026-12-16。調査対象は `rururutan/m88` のHEADをGitHub APIで照会して固定した `1c48d83070202eef43ab00db757131d0cc4768cc`。runtimeは変更していない。M88には具体的なwait selectorがあり、MAME/QUASI88より調査を進められる。ただし、その値をSR実機の正確なwait lawと認定する根拠は得られていない。

## 調査方法と固定URL

`gh api repos/rururutan/m88/commits/HEAD` でrevisionを確認し、以後contents APIのrefを上記SHAへ固定して読んだ。担当の調査はメモリ上で実施し、メインはmemory.cppとZ80_x86.cppをGit除外の `.work/references/` へ参照用に保存して再照合した。配布対象やruntimeへ原本を転載・移植していない。

| 対象 | 確認箇所 |
| --- | --- |
| [memory.cpp](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/pc88/memory.cpp) | Reset95〜105、waittable198〜215、bank切替777〜810/887〜905/958〜972、SetWait1157〜1174、VRTC1180〜1183、Out401189〜1198 |
| [base.cpp](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/pc88/base.cpp#L63)、[config.h](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/pc88/config.h#L27) | BASIC modeからSW31 bit6、port6Eとclock設定の関係 |
| [Z80_x86.cpp](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/devices/Z80_x86.cpp) | FASTFETCH24、CLK144、SetPC212、Reader8331/Reader16496、Fetcher8369/Fetcher8sx416/Fetcher16463、Writer8557/Writer16598、FETCH8 macro671、FETCHCODE2242、Exec2277/Exec02395/Exec12456 |
| [Z80_x86.h](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/devices/Z80_x86.h#L123) | GetCountでeshiftを適用 |
| [crtc.cpp](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/src/pc88/crtc.cpp#L506) | StartDisplayのVRTC0とExpandLineEndのVRTC1 |
| [履歴](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/HISTORY.TXT)、[説明書](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/readme.txt) | 既知の変更履歴と原作者の条件 |

前回の短時間調査ではPC/fetch側までを確認したが、今回、Reader8とWriter8も実addressのwaittableを加算することを確認した。「M88はfetchだけにwaitを加える」とする解釈は採用しない。

## 表の選択条件

Memory::ResetはSW31 bit6とport6E bit7から、表の先頭offsetを0/12/24/36にする。base/configの対応を照合すると、N88 V1Sは低速群、V1H/V2は高速群で、4MHzと8MHzは別群である。標準対象SR4MHzに8MHz群を混ぜない。

waittypeの下位2bitはVRTCとCRTCのdisplay-enableから作られる。上位側は通常mapping、GVRAM/ALU選択、port40 bit4による高速アクセス設定の違いである。SetWaitは選択した3値を00〜BF、C0〜EF、F0〜FFのpage waitへ設定する。したがってGVRAM選択は、条件によってはC000以上だけでなくRAM実行コードのwaitにも影響する。

VRTC更新は表示開始と垂直帰線開始で行われる。これはline/pixel単位のCPU WAIT信号位相を解く仕組みではない。`Memory::VRTC` の条件はCRTCのdisplay-enableであり、DMA channel2のenabledを直接検査する式ではない。現projectでこれをDMA有効/無効と勝手に読み替えない。

原本のselectorから得られる少数の条件例を示す。表全体やコードの転写ではなく、確認した振る舞いの要約である。

| 4MHzの条件 | 選択される値00〜BF / C0〜EF / F0〜FF |
| --- | --- |
| V1S、通常mapping、CRTC表示ON、VRTC0 | 2 / 2 / 2 |
| V1S、GVRAM通常アクセス、CRTC表示ON、VRTC0 | 30 / 30 / 30 |
| V1S、GVRAM高速アクセス、CRTC表示ON、VRTC0 | 4 / 4 / 4 |
| V1H/V2、通常mapping、CRTC表示ON、VRTC0 | 0 / 0 / 1 |
| V1H/V2、GVRAM通常アクセス、CRTC表示ON、VRTC0 | 0 / 2 / 2 |

## 単位とCPUによる消費

x86 CPUの通常CLKは、命令表の基準T（NOP4、LD A,n7等）をclockcountへ直接加算する。通常Exec/Exec0は同じclockcountを累積数へ戻す。したがって、**通常の4MHz実行経路では表値は同じ内部T単位の加算値**と読める。以前見つけたsar/salは別のExec1経路であり、GetCountのeshiftを含む倍速側の扱いを4MHzへ重ねて半分/倍にしない。

ただし消費箇所は一様ではない。

| 原本の経路 | 確認した加算 |
| --- | --- |
| opcode FETCHCODE | 現在のPC pageからcacheしたINSTWAITを加算。境界/indirectはFetcher8へ |
| Reader8 / Writer8 | 実data addressのWAITTBLを加算。direct/indirectの分岐前に加算 |
| Reader16の同page direct | 元pageのwaitを2回分加算。page境界ではReader8を2回呼ぶ |
| Reader16の同page indirect | 読取callbackを2回呼ぶが、このbranchに明示wait加算は見当たらない。directとの差がある |
| Writer16 | direct/indirect/境界を別に扱う。directと同page indirectでは元pageの2回分、境界ではWriter8を経由 |
| FASTFETCHのinline FETCH8 | 同page directではINSTWAITを加算しない。境界/indirectのFetcher8経由では加算する |
| Fetcher8sx | INSTWAITを加算する |
| Fetcher16 | まず元INSTWAITを2回分加算する。境界/indirectではさらにFetcher8を2回呼ぶため、単純なbyteごと加算と同一ではない |

FASTFETCHはこの固定版で1に定義される。未使用の#elseを通常動作として説明しない。I/O OUT終了時にはSetPCを呼び直すため、port変更後のPC mapping/wait cacheの再読込も消費条件の一部となる。interrupt/倍速/HALT等も個別経路を持ち、今回4MHz通常byteアクセスの結果だけから全命令・全機種を保証しない。

これらはM88の実装上の振る舞いであり、そのまま実機の特殊なwait挙動だとは判断しない。特にinline immediate byteの加算なしを、ハードウェア上operand readにWAITがない証明として使わない。

## 30と42の差、原作者の根拠

memory.cppの説明用commentには、4MHz低速GVRAM表示中の値42がある一方、実際の48件tableでは該当群が30である。通常実行で使われるのはtable側であり、comment側へ無断で修正しない。

履歴APIでmemory.cppの変更を辿り、original source import `22f656b27cc3229934218df4b8336fd27e739d99` のtableもメモリ上で照合した。48件のtable本文は今回のpin版と同じで、30は新しいforkの変更とは確認されなかった。この照合からcommentとの不一致の理由までは分からない。原作者履歴には1999-12-28版のV1 wait修正が記載されるが、30/42の由来や測定波形を説明する記録は今回見つからなかった。

READMEが示す[原作者のサイト](http://retropc.net/cisc/m88/)へのWeb取得はこの環境のツールでは失敗した。記事や実機測定を読んだとは扱わない。M88原本のビルド・実行・計測も行っていない。

## 純粋期待値にできる範囲

次は4MHz通常、directで同じPC page内、prefixなしの命令についてsourceから算術的に導く確認候補であり、原本binaryとの実行比較ではない。

| 条件/命令 | 導出される合計T |
| --- | --- |
| V1S通常mapping・表示中、B000上NOP | 4＋opcode wait2＝6 |
| V1S GVRAM通常選択・表示中、B000上NOP | 4＋opcode wait30＝34 |
| V1S GVRAM高速選択・表示中、B000上NOP | 4＋opcode wait4＝8 |
| V1S通常mapping・表示中、B000上LD A,n | 7＋opcode wait2＋inline immediate0＝9 |
| V1S通常mapping・表示中、B000上LD HL,nn | 10＋opcode wait2＋FETCH16の2×2＝16 |
| V1H/V2 GVRAM通常選択・表示中、B000上LD A,(HL)、HL=C000 | 7＋opcode wait0＋data wait2＝9 |

selectorの条件表と、CPU経路の算術は別に検証する必要がある。M88と同じtableだけを使い、SigmaのM1/RD/WR全てへ一律に加算すると、LD A,nなどの合計がM88と一致しない。内部IDLEのたびにCONTENDのpage waitを足す案も、M88のbyte処理とは同じではない。

## 実装可能性と残る判断

**M88のselectorを参照する近似モデルは設計可能**である。一方、M88の全CPU経路まで忠実に再現する案と、表の数値を使いながらSigmaの全busへ一貫して加算する別の近似案は、同じ動作ではない。どちらもSR実機保証にはならない。既存の独自MITコードへ原本table/コードを転写する許可やライセンス判断も今回行っていない。

最小の新API案は、実装前に採用範囲を確定した上で、`VW-SELECT ( mode clock-class display vrtc route fast -- low middle high )` のようなpure selectorと、`VW-ACCESS ( bank bus-kind fetch-path -- added-t )` のような消費規則を分離する形である。名前・stackは未実装の検討案であり、mode/route範囲外を推測の0Tで補わない。production CPUへbus-kindと必要ならfetch-pathを渡す接点を用意する設計が別途必要になる。

20〜25分単位の後続候補は、(1)近似の採用範囲/権利条件/独立期待値設計、(2)pure selectorと境界試験、(3)MAIN接続とALU/port40/remap所有・SUB非干渉、(4)実命令・CPU/DMA traceと広い回帰。全部で約80〜100分。正確なSR位相lawを目標にする場合は、追加の実機資料/波形測定が必要で、同じ見積りで完成を保証しない。

## ライセンスと作業範囲

READMEでは新規追加部分と既存M88本体の条件を分けている。対象memory/CPUはcisc著作の既存部分であり、MITやfork新規部分のBSD条件として扱わない。[readmeのsource再利用条件](https://github.com/rururutan/m88/blob/1c48d83070202eef43ab00db757131d0cc4768cc/readme.txt#L27)には、pc88配下を組み込んだ場合等のsource公開、組込みの明示と著作表示、必要sourceに限った添付、商用組込み時の事前合意などの条件がある。これは新規部分だけのBSD条件とは別である。本調査はコード・table全文・commentの転載や翻訳移植を行わず、sourceから読み取った条件と限界だけを独自の文章でまとめた。将来の取り込みは別途判断する。

新規ファイルは本書だけ。runtime・旧2764文書・Git・tqueを変更していない。テストコードやバイナリ実行の追加はなく、source照合の事実と導出した期待値を区別した。

メインも固定contents API原本のwaittable/SetWait/VRTC/Out40、CLK/FETCHCODE/FASTFETCH/Reader8/Writer8とREADMEの再利用条件を照合した。通常opcodeへの加算とinline即値byteの加算省略の違いを確認し、同じ数値を全busへ一律に加える実装をM88と同じ動作だと扱わない。新wait runtimeや原本実行比較は行っていない。
