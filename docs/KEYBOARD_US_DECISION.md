# USキーボードの入力方式と固定Sigmaの制約

2656の調査記録と2657の採用結果。利用者はUS配列と、選択肢1の**PC88物理位置優先**を明示的に選択した。`src/keyboard-profile.fs`に明示選択profileを実装した。[COMMON map](KEYBOARD_HOST.md)とKH-INITの既定は維持する。参照元説明はソースの読解結果であり、US実機操作、実ROM文字入力、GUIからの押下・解放は未検証。

## 固定した参照元

| 対象 | リビジョン・参照位置 |
|---|---|
| MAME | `922fe7634458e210f17941c021cf597fa391323e`。[pc88_kbd.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.cpp)、[emuopts.cpp](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/emu/emuopts.cpp#L150) |
| QUASI88 | 許可済みローカル `D:/home/source/c/quasi88`、HEAD `19898729564def241def40c663c4d78759dad203`。remoteは `https://github.com/waitingmoon/quasi88.git` |
| Sigma | Git `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`、ローカル `.work/sigma-fixed-source`。[host_window.zig](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/host_window.zig#L1699) |

MAMEの上記2ファイルはBSD-3-Clauseで、著作権者表示は順にAngelo Salese、Aaron Giles。QUASI88の[LICENSE.txt](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/LICENSE.txt)はBSD-3-Clause、Copyright (c) 1998-2018, Showzoh Fukunaga, Raphaël Zumer。本書はコード・表の転載や逐語翻訳ではなく、参照位置と確認した事実を独自に説明したMIT文書である。後続の実装へコードを移植する場合は別途ライセンスを保持する。

## MAMEは通常入力とnatural入力を分ける

`emuopts.cpp` L150はnatural keyboardの既定を0にする。`pc88_kbd.cpp` L83、113..143には通常のホストキー対応 `PORT_CODE` と文字対応 `PORT_CHAR` が別に定義される。例としてUSの `[` 位置はPC88の@、`=` 位置は^、2位置のShift文字は二重引用符である。[固定キー定義](https://github.com/mamedev/mame/blob/922fe7634458e210f17941c021cf597fa391323e/src/mame/nec/pc88_kbd.cpp#L113)

したがって通常の位置対応と、選択可能なnatural入力を同一視しない。本調査ではnatural入力エンジンの同時押し・解放処理まで検証していないため、その内部動作を本エミュレータの採用仕様にはしない。

## QUASI88のUS指定とbackend差

以下の行番号は上記ローカルHEADのもの。各リンクも同一Gitへ固定する。

- [src/X11/event.c](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/X11/event.c#L487): L49の`keyboard_type`既定は1。L655..678で1は106、2は101の表を選ぶ。L487..516の101表では、US Shift+2のkeysym `XK_at`を`KEY88_QUOTEDBL`へ、`XK_equal`を`KEY88_CARET`へ、`XK_colon`を`KEY88_PLUS`へ変換する。L748..757の有効側は`XLookupString`でkeysymを取得する。
- [src/keyboard.c](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/keyboard.c#L260): L260、269、287の文字風の定数名はそれぞれ2、semicolon、minusと同じmatrix bitを指す。L494..498とL1235..1255の通常入力はそのbitを押下・解放する。これらの記号名だけでtarget Shiftを合成する処理ではない。L1332以降の後期型キー用Shift合成はF6..F10/INS等で、通常の記号変換とは別である。
- [src/SDL/event.c](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/src/SDL/event.c#L418): L33も既定1。101表はX11/windib/directx等で別に存在し、L420..426等ではUS backslashをPC88@へ割当てる。一方、前記X11表はUS `[` を@、`]`を[、backslashを]へ割当てる。**QUASI88のUS表が全backendで同じとは言わない。**
- [document/MANUAL.TXT](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/document/MANUAL.TXT#L1093) L693..696と1093..1100、[FAQ.TXT](https://github.com/waitingmoon/quasi88/blob/19898729564def241def40c663c4d78759dad203/document/FAQ.TXT#L677) L677..686は、106が基本、US101は`-keyboard 2`、刻印と結果が異なることを説明する。文書自身にUS101未検証の注意がある。これは参照元の注意であり、今回の実動作確認を意味しない。`-keyboard 0`/keyconfによる独自設定も別にある。

不足する物理キーの代用も方針の一部である。QUASI X11 L493..496は右CtrlをPC88のunderscore専用位置、graveをYenへ割当てる。SDLの上記101表も同じ代用を持つ。MANUAL L1125は右Ctrlによる「ろ」位置の代用を記す。MAMEではYenはBACKSLASH2、underscore位置はDELへ割当てており、ANSI USに元のYen/「ろ」専用キーがあるとは扱っていない。これらの代用を無断で本実装へ採用しない。

## 利用者が選ぶ二つの方式

位置優先の例はMAME通常対応／QUASI X11の表を基準にした候補であり、全backend共通表ではない。結果文字は上記のキー定義に基づく説明で、実ROM試験結果ではない。

| US側の操作・刻印 | 物理位置優先の候補 | US刻印文字優先に必要な操作 |
|---|---|---|
| Shift+2、@ | PC88 2＋Shift → 二重引用符 | PC88 @を押し、target ShiftはOFF |
| = | PC88 ^位置 | PC88 minus位置＋target Shift ON |
| Shift+=、+ | PC88 ^位置＋Shift（QUASIではtildeと同じ位置） | PC88 semicolon位置＋target Shift ON |
| Shift+semicolon、: | PC88 semicolon＋Shift → + | PC88 colon位置、target Shift OFF |
| Shift+quote、二重引用符 | PC88 colon＋Shift → * | PC88 2＋target Shift ON |
| Shift+minus、underscore | PC88 minus＋Shift → = | PC88 underscore専用位置（target Shift要否は別確認） |
| Shift+backslash、縦棒 | PC88 ]＋Shift → } | PC88 Yen位置＋target Shift ON |
| US [ / ]、Shift時 { / } | PC88 @ / [ の位置を維持 | PC88 [ / ] の位置へ文字に応じて移す |

文字優先では、同じscanでもhost Shift状態によって異なるtarget keyとtarget Shift要否が必要になる。現在の`scan→1 KB-ID`表とhost Shiftの素通しだけでは表せない。押下時に選んだ変換を解放まで保持し、左右Shiftの入力源を集約したうえで、同時に「Shift必要」と「Shift不要」の文字が押された場合の処理を決める必要がある。PC88の単一Shift bitで両要求を同時には満たせないため、優先順・順次入力化などは別の仕様判断になる。

位置優先はPC88のキー同時押しを直接表現しやすいがUS刻印と異なる。文字優先は記号を刻印どおり指定する目的に合うが、物理キー行列の同時押しとは別の変換層になる。今回採用したのは位置優先であり、文字優先のShift合成は実装しない。

## Sigma Windowsのgrave制約

固定Sigmaの`src/host_window.zig` L1699..1706はsupported集合からscan53（grave/zenkaku位置）と136（Kana）等を明示的に除く。説明コメントはIME経由のlegacy messageでphysical edgeを保持できないためとしている。US/JISの条件分岐で53を復活させるコードはこの初期化箇所にはない。[固定Windows実装](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/host_window.zig#L1699)

`src/physical_key_map.zig` L22のWindows表ではmake code0x29がscan53へ対応する。[固定scan表](https://github.com/fukuyori/ForthSigma/blob/1ebef4af1f6ae4713af9ce15a7d7a2860543969a/src/physical_key_map.zig#L22) よって、この固定APIでUS graveキーを対応表へ追加するだけでは、nativeの押下・解放を利用できるという保証にならない。QUASIのgrave→Yen代用も、そのまま実用可能とは言えない。USのbackquote/tilde入力やYen代用を必要とする方式では、別のsupportedキーによる明示的代用か、Sigma側対応を別途決める必要がある。

Sigmaの修正、terminal文字入力へのfallback、OS配列の自動判定は行わない。native poll/resyncは独立adapterで扱い、実device検証とは区別する。MAIN時刻付き入力は別のKI/KIP/KIO moduleで接続済み。2689のmomentary修飾キーは次節、物理かな/Caps toggleは2690でKH層へ接続した。

## 採用したUS物理profile

`PC88-KEYBOARD-PROFILE`の`KP-USE-US-PHYSICAL ( host -- )`で明示選択する。`KP-US-PHYSICAL-MAP ( -- addr bytes )`は借用用の読取専用256byte表を返す。書き換えてはならない。load時にCOMMONを独立表へコピーし、次の記号・代用12入力、momentary15入力、toggle2入力を追加する。KH-INITはCOMMONへ戻る。profile切替はKH-MAP!へ委譲し、未対応scanを含めた全入力源・source count・matrixがall-upでなければ拒否する。

| Sigma physical scan | PC88 target |
|---|---|
| 45 / 46 / 47 / 48 / 49 | minus / caret / @ / left bracket / right bracket |
| 51 / 52 | semicolon / colon |
| 54 / 55 / 56 | comma / period / slash |
| 73（Insert） | Yen位置の明示的代用 |
| 76（Delete） | underscore専用位置の明示的代用 |
| 225 / 229 | 左右Shift → KB-SHIFT |
| 224 / 228 | 左右Ctrl → KB-CTRL |
| 65（F8） | GRAPH（押している間だけON） |
| 58..62（F1..F5） | KB-F1..F5 |
| 68 / 69（F11 / F12） | STOP / COPY |
| 77（End） | HELP |
| 75 / 78（PageUp / PageDown） | ROLL-DOWN / ROLL-UP |
| 63 / 64（F6 / F7） | KANA / CAPS（aggregate downでvirtual反転） |

Insert→Yenは今回の資源制約を踏まえた独自の代用方針で、QUASI既定とは異なる。Delete→underscore位置はMAMEのDEL代用を参考にする。右Ctrlはunderscore代用に奪わず、左右CtrlをCTRLの2sourceへ割当てる。Backspace42→PC88 DEL-INSはCOMMONのまま。scan53（grave）、50、100、135、137は未割当て。US刻印のbackquote/tildeを文字として直接入力するprofileではない。

COMMONは64scan/63基本IDのまま、明示US profileは93scan/90targetとなる。KANA/CAPSの2つはF6/F7で接続し、KHだけで物理toggleを解釈する。OS Caps Lock57と左右Alt226/230は未割当て。Return40/KPEnter88と左右Shift/Ctrlはsourceを集約する。利用者は特殊キー割当の案1（F1..F5の名称一致、STOP=F11、COPY=F12）を明示選択し、その後2698でGRAPHをF8へ移す変更を了承した。MAME上段位置優先表との違いは利用者選択による。文字比較表は行列定義の説明で、BASIC文字出力を実証した結果ではない。

2689の固定Sigma0.15.3で`tests/keyboard/us-profile.fs`は1389 checks成功。独立期待表による256scan全比較、88target到達（90supportと混同しない）、92scan押下解放、Enter集約、2context、押下中切替の全状態保持、snapshot、custom map、KH-INIT COMMON互換を確認した。special.fsは136 checksで、左右修飾キーの全press/release順、特殊キーの実IN、Shift+英字/矢印/f1、HEADLESSのかな/Caps直接virtual設定を人工検証した。2689 keyboard全9試験8847 checks成功。2667の基本US実操作確認と、今回の追加特殊キーの実操作未確認を区別する。

2690当時の固定Sigma0.15.3試験はUS profile1399、special138、toggle100 checks成功。全256mapと独立90target maskを照合し、toggleだけはphysical release後もvirtual ONを保持、次downでOFFという期待を分離した。keyboard全10試験8959 checks成功。snapshotは既知virtual latchを維持し、未知press履歴を再現しない。

2698では利用者報告（ChatGPTが左右Altを取得し、意図しない動作）を受けて、GRAPHをF8(scan65)へ移した。F8はmomentaryであり、かな/Capsのようなtoggleにしない。US1403/special139/toggle100を含む全keyboard10試験8964 checks成功。独立期待表93scan/90target、F8から実IN、F8+文字保持、Alt単独/両側でGRAPH/CTRLを変化させないこと、CTRL+GRAPH保持中もAltが干渉しないことを人工検証した。実操作は2697で別に確認する。
