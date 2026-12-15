# Sigma native keyboard adapter

`src/keyboard-native.fs` は、Sigmaのnative physical queueを `keyboard-host.fs` へ接続する独立MIT実装。文字入力やASCII変換を経由せず、COMMONまたはcallerのcustom mapを使う。JIS/US記号のlayout tableは変更しない。

## 固定したAPI根拠

Sigma source revision `1ebef4af1f6ae4713af9ce15a7d7a2860543969a` を使用する。リポ内 `.work/sigma-fixed-source` の次の箇所を確認した。

| 原本 | 確認した事項 |
| --- | --- |
| `src/core/words_graphics.zig:96-124` | available/supported、可変stackのevent、32byte resync、destination検査がackより先 |
| `src/core/physical_keys.zig:7-55` | kind1 press/2 release/3 resync、256edge queue、overflow後のheld維持、snapshot取得と未読履歴破棄 |
| `src/graphics/graphics.fs:798-802` | GRAPHICSの公開4語は対応GFX primitiveのwrapper |
| `src/core/help_text.zig:1487-1496` | availabilityはwindowを開かない、scan0..255、resyncのatomic copy/ack契約 |
| `src/host_window.zig:159-190` | OS別physical requestへ委譲。adapterからwindow作成は呼ばない |

原本のstackは `KEY-EVENT ( -- scan kind true | false )`、`KEY-RESYNC ( address -- )`、`SCAN-INPUT? ( -- flag )`、`SCAN-SUPPORTED? ( scan -- flag )`。eventなしではfalseの1cellだけを返す。kind3のscanは0。bitmapは32byteで、usage nはbyte n/8のbit n%8である。

KEY-RESYNCはhost側lock下で現在のbitmapを取得し、未読edge queueをackして破棄する。transport snapshot待ちではresync要求が残る。overflow以前の256edgeは先に配送されるので、通常pollでは短打のpress/releaseを保持できる。snapshotから失われた個々の短打を復元することはできない。

`REQUIRE-GRAPHICS` によりGRAPHICS語を登録し、次のDEFERを対応GFX primitiveへ初期設定する。library読込とKN-INITはnative query/event/resyncを実行しない。画像やwindowを作成するAPIも呼ばない。SOURCE flagsの取得には接続しない。

## caller-owned API

`PC88-KEYBOARD-NATIVE` をsearch orderへ追加する。`/KEYBOARD-NATIVE` bytesをcallerが確保・初回zero初期化する。contextはhost pointer、mutation guard、32byte snapshot、16byte旧matrix作業領域を持つ。KH contextのlayoutは変えていない。

| API | 契約 |
| --- | --- |
| `KN-INIT ( host native -- )` | READYなKHとbind。contextの領域重複を拒否。native状態を変更しない |
| `KN-POLL ( limit native -- consumed )` | limitは0..256。0はnative呼出しなしで0。空queueで終了。kind3も1件に数える |
| `KN-NEXT ( -- scan kind true | false )` | DEFER、default `GFX-KEY-EVENT` |
| `KN-RESYNC ( bitmap -- )` | DEFER、default `GFX-KEY-RESYNC`。32byte copyとackを同時に実施 |
| `KN-AVAILABLE? ( -- flag )` | DEFER、default `GFX-SCAN-INPUT?`。明示queryのみ |
| `KN-SUPPORTED? ( scan -- flag )` | DEFER、default `GFX-SCAN-SUPPORTED?`。Sigmaの入力範囲検査を保持 |

DEFERはprocess内共通のnative transport差替え点であり、context固有ではない。稼働中やcallback中に差し替えず、単一ownerがnative queueを消費する。他のconsumerによるKEY-EVENT/KEY-RESYNCの同時消費は対象外。providerは正しいstack契約を守り、adapter/host/mapを副作用で書き換えない。

kind1/2はKH-EVENTへ順次渡す。kind3ではnative snapshotを採用してpollを直ちに終了する。要求がstickyのままでも同じpoll内でsnapshotを繰り返さないためである。次回pollで残った要求を処理できる。snapshotの未割当てscanもsource heldに保持する。support query結果からmapを勝手に補正せず、snapshotに立つbitのmappingはprofileの契約に従う。

MAIN/SCHEDとの時刻、focusによる方針、受信marker、実window生成はここに含めない。各eventへ架空の時刻を付けない。

## KH snapshot APIと通知順

追加APIは `KH-SNAPSHOT! ( bitmap bytes oldmatrix-workspace host -- )`。bitmapは正確に32byte、workspaceは書込可能な16byteをcallerが用意する。bitmap/workspace/host/KB/mapの重複を事前拒否し、map全256要素を検証する。KHの既存layoutとエラー番号を使う。

1. 旧matrixをworkspaceへ保存する。
2. source held32byteを置換し、全aggregate countをゼロから再計算し、matrix全体を再構成する。
3. LAST-SCAN=-1、LAST-KIND=3を確定する。
4. supported KB-IDの昇順に旧matrixとのaggregate差分だけをobserverへ通知する。

全状態が確定してから最初の通知を行う。同じtargetへ複数scanが対応する場合、countが2から1へ減ってもreleaseは出ない。変化がないsnapshotではedge通知はない。resyncの差分通知順は失われた物理eventの順序を再現するものではない。

mapとbitmapの値は呼出し中に外部から変更しない。KHのmutation guard下で通知し、observerはheld/count/matrixのgetterを利用できる。KNのmutation guardもpoll全体で有効。

## エラーと回復

エラーは既存－9193 `KH-STATE-ERROR` と－9194 `KH-ARGUMENT-ERROR`。pollのlimit/context等の事前不正ではnativeを消費せず、hostをFAILEDにしない。snapshotも引数/mapの事前不正ではhost/matrixを保持する。

native処理開始後のtransport例外、不正event、snapshot adoption例外、observer例外は元のerrorを保持してKHFAILED/LAST-ERRORを記録し、KN/KH guardを解除する。callbackthrow時は全snapshot状態が既にcommit済みで、まだ通知していない差分もある。native ackと外部callback副作用を巻き戻さず、自動retryしない。callbackが成功しても旧stateの復元は行わない。

FAILED後はpollを拒否する。callerはconsumerとqueueへの配送を止め、KB/KH/KNを含む入力chainを明示再INITし、profile/observerも設定し直して再開する。resyncだけで通知失敗を回復したとは扱わない。初期化による旧consumerの解放/同期もcallerが管理する。

## 検証

```powershell
.\.work\sigma-fixed\bin\sigma.exe --version
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/native.fs
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/host.fs
.\.work\sigma-fixed\bin\sigma.exe tests/keyboard/basic.fs
```

固定Sigma0.15.3、実行版SHA256 `46f3a203f252163f7cc81562cc7e7cca529bb10a5241c2b5246f39a2d5f16c82`。native2413 checks、既存KH557 checks、KB3249 checks成功。mockは実native backendを開かず、次を検証した。

- 可変stackの空event、0/2/256件bound、残queue、短打両edge。
- COMMONのReturn aliases、custom map、多重scan count、未割当てscan、2context分離。
- atomic snapshot/ackのmock契約、残履歴破棄、sticky再要求、同じsnapshotの冪等性。
- 全source/count/matrixを通知前commit、人工全256scan→1IDのcount256。
- native event/resync例外、observer例外、再入、guard cleanup、FAILED後拒否、明示chain再INIT。
- snapshot length/null/領域重複/全map事前検証と不正時state保持。

**実physicalキー操作、実OSのevent配送やatomic lockの動作、実US/JIS配列、focus lossは未実施。** Sigma原本確認とmockによるadapter実行を、実device検証と区別する。
