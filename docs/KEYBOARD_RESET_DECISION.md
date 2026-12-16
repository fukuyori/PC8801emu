# warm reset後の入力状態（2418・確認待ち）

2026-12-16、現在のkeyboard host/control/pumpと既存の所有・失敗契約を照合した。2418のruntime helperはまだ追加していない。

## レモンの選択が必要な点

warm reset後のキー状態を次のどちらにするかは、既存のDECISIONS.mdでは決まっていない。

| 案 | reset後の動作 | 影響 |
| --- | --- | --- |
| 1：保持（推奨） | 押しているキーと、かな/Capsの状態を引き継ぐ | 押したままresetしたキーを継続できる。新backendへのcloneとreset専用rearmが必要 |
| 2：解除 | 全キーを解除し、かな/CapsをOFFにする | reset時に入力状態を初期化できる。保持していたキーは一度離して押し直す |

推奨理由は、warm resetでも実際の保持状態とtoggle状態を継続できるため。利用者に見える動作の選択であり、案1を実機仕様として確認したものではない。既存MAME参照にあるresetの実装だけで、この選択が利用者了承済みとは扱わない。

## 既存契約から維持する点

- snapshotはphysical held/countとfront全体を再構築し、かな/Capsを保持した後、差分をsinkへ通知する。[keyboard-host.fs](../src/keyboard-host.fs)の`KH-SNAPSHOT!`。
- KIの16slot超過は成功prefixを保持してFAILED/STOPとする。全差分を配送できたとは報告せず、CONTINUEだけで復旧しない。[KEYBOARD_CONTROL.md](KEYBOARD_CONTROL.md)。
- global reset前に入力のdetachと自pending取消し、完了後にKI-INITと再attachを行う。SCHED-RESET initializer内からidle必須の解除APIを呼ばない。
- 終了時は入力停止・自分のpendingとbindingの解除・cold入力OFF・window closeの順に整理し、foreign所有とclose失敗時のownerを保持する。
- 通常のsource切替に対するall-up条件は緩めない。案1を採る場合は、`KIP-SOURCE!`の流用ではなく同一借用先・世代を検査するreset専用rearmを設ける。[keyboard-pump.fs](../src/keyboard-pump.fs)。
- KI-RESETで世代が変わる。FAILEDなchainは、既知held状態を保持しただけで正常へ復旧したと扱わない。[keyboard-control.fs](../src/keyboard-control.fs)。

選択後にfocus受け入れ試験、入力dearm/cold終了、warm checkpoint/rearm、結合試験へ子タスクを分ける。GUIでのfocus実操作は別途検証が必要で、過去のCtrl受け入れを確認待ちへ戻さない。
