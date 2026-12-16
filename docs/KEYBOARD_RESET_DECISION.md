# reset後の入力状態（2418・採用方針）

2026-12-16、レモンの指摘を受け、**かな/CapsはOFFにし、通常キーはクリア後に現在のphysical snapshotから再構築する**方針で実装を進める。押し続けているA・矢印・Shift・Ctrl等の押し直しは不要。これは仕様確定の記録であり、runtimeの完成を示さない。

snapshotにかな/Capsのphysical sourceが含まれていてもvirtual latchはOFFとする。sourceのheld/countは再構築するので、押したままの重複downでは反転せず、release後の新pressで初めてONになる。focus喪失時のtoggle保持とresetは区別する。

固定SigmaのGFX-KEY-RESYNCはhost lock下で32byte bitmapをcopyし旧未読queueをACKする。resetではこのsnapshot/ACKを新状態の境界に使い、旧toggle操作や旧短打を新epochへ再生しない。snapshotはSigmaのtrackerが保持する状態であり独自のOS照会や発生timestampを作らない。ACK後の失敗では旧queueを戻せないためSTOP・未接続・元errorを保持し、自動再試行しない。[固定原本](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/core/physical_keys.zig)。

実物資料とQUASI88の通常RESET非初期化は保持案の根拠になるが、実機RESET前後の直接測定ではない。今回のtoggle OFFは、調査結果と区別した本アプリの採用仕様である。[実物資料](https://www.eximradar.jp/?p=1130)、[指定QUASI88原本](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/pc88main.c)。アプリ終了時のcold入力OFFはcleanupであり、実機の電源再投入で機械式ロックが解除されるという意味ではない。

## 過去の比較案（未採用）

当初は次の2案で確認を求めたが、現在は上記の「toggle OFF・通常キー再取得」に確定した。

| 案 | reset後の動作 | 影響 |
| --- | --- | --- |
| 1：保持（推奨） | 押しているキーと、かな/Capsの状態を引き継ぐ | 押したままresetしたキーを継続できる。新backendへのcloneとreset専用rearmが必要 |
| 2：解除 | 全キーを解除し、かな/CapsをOFFにする | 当初は押し直しが必要と説明したが、現在状態を再取得する今回の方式には当てはまらない |

当初の案1の推奨理由は入力の一貫性だった。利用者が採用した今回の方針では、toggleだけをOFFにし、通常キーは現在状態を反映する。

## 既存契約から維持する点

- snapshotはphysical held/countとfront全体を再構築し、かな/Capsを保持した後、差分をsinkへ通知する。[keyboard-host.fs](../src/keyboard-host.fs)の`KH-SNAPSHOT!`。
- KIの16slot超過は成功prefixを保持してFAILED/STOPとする。全差分を配送できたとは報告せず、CONTINUEだけで復旧しない。[KEYBOARD_CONTROL.md](KEYBOARD_CONTROL.md)。
- global reset前に入力のdetachと自pending取消し、完了後にKI-INITと再attachを行う。SCHED-RESET initializer内からidle必須の解除APIを呼ばない。
- 終了時は入力停止・自分のpendingとbindingの解除・cold入力OFF・window closeの順に整理し、foreign所有とclose失敗時のownerを保持する。
- 通常のsource切替に対するall-up条件は緩めない。`KIP-SOURCE!`の流用ではなく同一借用先・世代を検査するreset専用rearmを設ける。[keyboard-pump.fs](../src/keyboard-pump.fs)。
- KI-RESETで世代が変わる。FAILEDなchainは、既知held状態を保持しただけで正常へ復旧したと扱わない。[keyboard-control.fs](../src/keyboard-control.fs)。

2418を2723 focus試験、2724入力終了、2725reset再構築、2726結合試験へ分割した。2724は調査で30分超と判明し、2727dearm/proofと2728cold終了/abandonへ分割。2725は2727に依存し、2726は2723/2724/2725に依存する。GUIでのfocus実操作は自動試験と区別する。過去のCtrl受け入れを確認待ちへ戻さない。
