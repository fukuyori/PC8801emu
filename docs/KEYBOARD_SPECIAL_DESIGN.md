# 修飾・特殊キーの調査

2688の調査記録。既存の[US physical profile](KEYBOARD_US_DECISION.md)に特殊キーを追加する前に、行列・保持・受信制約を整理する。2693で利用者が案1を選択した。以下の割当を2689/2690で実装する。

## 採用したUS割当

2026-12-15、利用者回答「1」により機能キーの名前を合わせる案を採用した。その後、利用者から左右AltがChatGPTに取得され意図しない動作があるとの報告があり、2698でGRAPHをF8へ移し左右Altを未割当とする変更を了承した。

| host physical key | PC-88 target | USB scan |
| --- | --- | --- |
| 左右Shift | SHIFTへ集約 | 225 / 229 |
| 左右Ctrl | CTRLへ集約 | 224 / 228 |
| F8 | GRAPH（押下中ON） | 65 |
| F1〜F5 | f1〜f5 | 58〜62 |
| F6 | かな切替 | 63 |
| F7 | Caps切替 | 64 |
| F11 | STOP | 68 |
| F12 | COPY | 69 |
| End | HELP | 77 |
| PageUp | ROLL DOWN | 75 |
| PageDown | ROLL UP | 78 |

F9/F10、左右Alt、Caps Lock、Pause、PrintScreenはこのprofileで追加割当しない。既存Insert→Yen、Delete→underscore、Backspace→DEL/INSは維持する。2698後は93scan/90targetとなる。かな/Caps以外はmomentary入力で、Shift+f1〜f5は独立した同時押しである。

Altは固定Windows実装でWM_KEYDOWN/UPだけでなくWM_SYSKEYDOWN/UPもphysical trackerへ渡し、左右を別scanとして取得する。ただしhost側の取得・予約操作と衝突するため、エミュレータの入力mapから外した。native RAWにAltが記録される場合もGRAPH/CTRLには反映しない。GRAPHの実操作はF8単独とF8+文字で2697により確認する。

## 行列の出典

固定MAME `922fe7634458e210f17941c021cf597fa391323e` の [pc88_kbd.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.cpp) のPC-8001共通KEY8/9とPC-8801のKEYA/B差分を照合した。著作者/ライセンスは原本に表示されたBSD-3-Clause。原本コードは転載しない。指定されたローカルQUASI88 `19898729564def241def40c663c4d78759dad203` のsrc/keyboard.cのPort8〜B表とも位置が一致する。

| ID | row/bit | キー |
| --- | --- | --- |
| 68 | 8/4 | GRAPH |
| 69 | 8/5 | かな |
| 70 | 8/6 | SHIFT |
| 71 | 8/7 | CTRL |
| 72 | 9/0 | STOP |
| 73〜77 | 9/1〜5 | f1〜f5 |
| 83 | A/3 | HELP |
| 84 | A/4 | COPY |
| 87 | A/7 | CAPS |
| 88〜89 | B/0〜1 | ROLL UP / ROLL DOWN |

以上15targetを加えると全90target、row0〜AはFF、Bは03、C〜Fは00のsupport maskとなる。行列のactive-lowという既存契約は変更しない。後期keyboardの追加rowやf6〜f10専用bitをmkIISRの標準行列へ追加しない。

MAMEはかな/CapsをPORT_TOGGLEとして定義する。QUASI88のFN_KANA/FN_CAPSもpress時に保持bitを反転する。左右Shiftは同じ行列bit、CTRLも1bit、GRAPHも1bit。複数physical sourceの片方を離しただけで他方を解除しない既存の集約方式を使う。

QUASI88は後期型F6〜F10でShift合成を行うが、今回の利用者選択は物理位置優先である。ホストF6〜F10の名前から、未確認のShift合成を自動追加しない。PC-88側のShift+f1〜f5は、独立したSHIFTと機能キーの行列値として入力する。

## 固定Sigmaの制約

実行版はSigma0.15.3/SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`、source `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`。

`.work/sigma-fixed-source/src/physical_key_map.zig`、host_window.zigのWindows capability構築を確認した。WindowsはPause scan72とPrintScreen scan70を除外しており、STOP/COPYの唯一の入力にできない。F1〜F12、End、PageUp/PageDown、左右Shift/Ctrl/Altはmapに存在する。WindowsのCaps Lock scan57はmapに存在するが、darwinの対応native keycode57は0で、macOSで同じ物理scanを受け取れる契約にはなっていない。OS共通の代替を用意する。

これは固定sourceの確認であり、新たな実キー操作を行った結果ではない。windowを開いていない状態のKN-SUPPORTED?はfalseとなるため、その値を個別キー未対応の証拠にしない。native capabilityはwindowを開いた後に確認する。MacのFn/media優先設定など実キーボード側の操作は別の物理確認となる。

QUASI88のX11/SDLはEnd→HELP、PageUp→ROLL DOWN、PageDown→ROLL UPを持つ。ROLLの名前からPageUp/Downを逆に読み替えず、採用するhost policyを明記する。MAMEは上段の並びを優先してF1→STOP、F2→COPY、F3〜F7→f1〜f5としている。ホストのF1〜F5名を合わせる案とは異なるため、利用者へ両案を提示した。

## 保持とresyncの実装条件

以下は2689/2690の実装前のproject方針案であり、未実装。

- momentaryキーは既存source countの0→1/1→0だけを通知する。
- かな/Capsはaggregateの最初のdownで行列値を反転する。repeatやupで反転せず、同時に別aliasを押しても二重反転しない。observerは反転後のvirtual pressed値を受ける。
- source bitmapとcountはphysical状態、かな/Capsの行列bitはvirtual保持状態として区別する。物理keyが上がっていてもvirtual bitは保持できる。
- resync snapshotは現時点で押されている物理sourceしか示さない。失われたかな/Caps操作の回数を復元できるとは扱わず、既に確定したvirtual保持を維持する。snapshot内のdownから新しいtoggleを捏造しない。
- resync後にdownで保持中のtoggle sourceは、upを経て次の新しいdownまで再反転しない。momentaryの解放は通常どおり時刻付きKI通知を経由する。
- cold INITは両virtual latchをoffへ戻す。単なるfocus境界はかな/Capsを勝手にoffにしない。既存all-up source切替条件にはvirtual保持も含め、切替前にoffへ戻す必要があることを明記する。
- 失敗時のfront commit/observer exception/FAILED停止を既存KI/KH/KNと揃え、通知欠落を黙って再試行しない。HEADLESS入力は既存KB-ID/virtual pressedを明示する契約を維持し、物理toggle押下を再解釈しない。

検証には左右sourceの全release順序、Shift+文字/矢印/機能キー、かな/Capsの反復down/up/複数alias/resync/focus、observer throw・満杯・時刻配送・実MAIN INを含める。実ROMの文字変換や実機の特殊キー動作は人工行列試験と区別する。

## 既存APIと回帰への影響

read-onlyの別担当レビューでも、toggleはKHの物理集約に限定する必要があると確認した。KB-KEY!/KB-PRESS/RELEASE、KI-ADD/backend配送、HOST-INPUTはvirtual状態の直接設定を維持する。これらで再度toggleすると二重反転になる。KB-RELEASE-ALLは全virtual解除APIのままにし、focus処理にはtoggleを保持するsnapshot経路を使う。

ID上限128、held bitmap32byte、count128cellsは増やさず、KH/KN/KIのcontext layout変更は不要の見込み。かな/Capsの分類とKH down処理・snapshotの旧virtual2bit保持復元が主要な変更点になる。これは実装前の見積もりであり、実装時の検証を置き換えない。

既存試験ではinvalid ID68がGRAPHとして有効になるため、新しい未対応IDへ変更する。全KB support90と基本profile75の到達範囲を混同せず、独立した基本maskまたは特殊profileの期待表を使う。rowB全未使用という期待は低2bit追加に合わせて更新する。物理source countとvirtual pressedが常に一致するというobserver fixtureは、toggle試験では使わない。demoの75/76固定表示とrunnerの期待件数も2691で確認する。
