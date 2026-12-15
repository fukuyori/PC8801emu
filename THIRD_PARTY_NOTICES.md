# 第三者コードの出典

新規コードはルートのMITライセンスに従います。参照した実装と、実際に取り込んだコードは区別します。

## Forth Sigma

- 取得元: <https://github.com/fukuyori/ForthSigma>
- 参照チェックアウト: `D:\home\source\zig\forthz`
- リビジョン: `1ebef4af1f6ae4713af9ce15a7d7a2860543969a`
- バージョンファイル: `0.15.3`
- ライセンス: MIT、Copyright (c) 2026 fukuyori
- 原本: `vendor/sigma/emu/z80/{z80,cpu}.fs`、`vendor/sigma/emu/6502/bus.fs`、`vendor/sigma/LICENSE`、`vendor/sigma/VERSION`。Gitの固定blobから取得し、ローカル作業ツリーの変更は取り込まない。
- 検査情報: `vendor/sigma/manifest.json` に各ファイルのGit blob IDとSHA-256を記録。
- 実行用: `src/z80/bus.fs` は原本とバイト一致。`src/z80/cpu.fs` は割り込みIM0のNOP受理（6T、pushなし、HALT解除）と、全IM共通のINT受理時応答hook `INT-ACK-XT` を追加。hookはR/IFF更新後・サイクル加算前、返値を8bit化し、0なら従来のBUS-BYTEを使い、POWER-ONで解除する。CPU別保存領域の末尾にhook用1セルを追加した。vendor原本は変更しない。`src/z80/z80.fs` はローダーの配置とINCLUDEをソースファイル相対に変更したもの。
- debug計測: `src/z80/cpu.fs`へロード前compiletime flagで選ぶbus observerを追加した。通常primitive/HALT枝とCPU context ABIを保持し、debug枝だけM1/RD/WR/IDLE/HALTの完了metadataを通知する。固定Sigma実行体、参照リポジトリ、vendor原本は変更しない。新しい`src/z80/trace-loader.fs`とobserver試験は独自MIT実装で、MAME/QUASIコードの移植はない。契約と未完了bus/例外の範囲は[BUS_OBSERVER](docs/BUS_OBSERVER.md)に記録する。
- 回帰試験: `vendor/sigma/emu/z80/tests/run.fs` に原本を保持。`tests/z80/run.fs` は先頭の出典・実行例とINCLUDE先を変更。IM0 NOPの追加後、未対応命令の拒否試験を0x00から0x01へ変更した。
- 単命令/ベンチ: `vendor/sigma/emu/z80/tests/{steps.fs,public.py}` と `vendor/sigma/emu/z80/bench/mix.fs` に原本を保持。`tests/z80/` へ実行用を配置し、ForthのINCLUDEと出典・実行例を変更。Pythonはパス、引数案内、空入力/プロセス失敗の検出、リポジトリ内一時ファイルを改善した。
- `tests/z80/synthetic/nop.json` は本プロジェクトで作成した最小データ。外部のSingleStepTests本体は含めない。
- 再取得: `python scripts/snapshot-sigma.py --source <SigmaのローカルGitチェックアウト>`。この補助は固定版の原本だけを更新し、実行用のローカル変更を上書きしない。

MITの原文は `vendor/sigma/LICENSE` に保持する。以後、実行用ソースを修正したときはこの節へ変更内容を追記する。

## 仕様参照

MAME・QUASI88は仕様の参照先です。参照しただけでコードを取り込んだものとは扱いません。部品ごとの出典・ライセンスと固定リビジョンは [仕様表](docs/SPEC.md) に記録します。

## ymfm（オフライン検証専用）

- 取得元: <https://github.com/aaronsgiles/ymfm>
- リビジョン: `7c14828549bcfc0fde5347aa32518eb25386d68b`
- 原本: `vendor/ymfm/src/` のYM2203関連9ファイルと `vendor/ymfm/LICENSE`。ハッシュと取得URLは `vendor/ymfm/manifest.json` に保持。
- ライセンス: BSD-3-Clause、Copyright (c) 2021, Aaron Giles。全文は同梱LICENSEおよび各原本に保持。
- 原本は未改変。C++14の検証専用プログラムから利用し、Forthエミュレータの実行版にはリンクしない。
- 構築と確認範囲: [音源ビルド手順](docs/audio/BUILD.md)。最小smokeの成功は完全ケース・IRQ・BUSYや他OSの成功を意味しない。

## ymfm由来のForth実行時レジスタ処理

`src/audio/fm-state.fs` のレジスタ書込み、上位ラッチ、キー選択、operator mapping、周波数選択、ビットdecodeは、上記固定ymfmの `opn_registers_base<false>` (`ymfm_opn.cpp` / `ymfm_opn.h`) をForthへ翻訳した派生物です。BSD-3-Clause、Copyright (c) 2021, Aaron Giles。著作権・条件・免責全文を同ファイル先頭と `vendor/ymfm/LICENSE` に保持します。配布時にもこれらの通知を保持します。

変更内容は、caller-ownedな3ch/12operator状態、別領域の2個の周波数上位ラッチ、診断用API、引数検証をForthで構成したことです。独自の状態配置/APIはMIT。波形・EG進行はまだ実装せず、ymfm C++を実行版へリンクしません。詳細は [FM実行時状態](docs/audio/FM_RUNTIME.md)。オフライン用原本は未改変です。

`src/audio/fm-tables.fs` のquarter log sine/power表512要素、反転・減衰lookup、DAC encode/decode/roundtripも同じ固定ymfm (`ymfm_fm.ipp` / `ymfm.h`) からForthへ移植したBSD-3-Clause派生物です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。16進表の十進整数化、powerのX変換の事前適用、Forth整数による指数・負数丸め、入力域検証を加えました。独自APIと検証用 `tests/audio/reference/tables.cpp` wrapperはMIT。原本C++はオフラインの全値比較にのみ使い、実行版には組み込みません。再現方法と確認範囲は [FM変換表](docs/audio/FM_TABLES.md)。

`src/audio/fm-phase.fs` のDT128定数・キーコード/step計算・uint32位相加算も固定ymfm (`ymfm_fm.ipp` / `ymfm_opn.cpp` / `ymfm_fm.h`) からのBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。Forth整数化、caller-owned位相cellと明示reset/read/write/clock API、引数検証を加えました。独自API・配置と検証用 `phase.cpp` wrapperはMIT。未改変原本C++の直接includeはオフライン検証専用で、実行版にはリンクしません。範囲と限界は [FM位相更新](docs/audio/FM_PHASE.md)。

`src/audio/fm-envelope.fs`の増分64定数、effective rate/keyscale、divide3 x.2 counter、通常KEYのedge・attack開始・attack進行と後続stageへの受渡し、および`src/audio/fm-state.fs`のEG reset初期値は、固定ymfm（`ymfm_fm.ipp` / `ymfm_fm.h` / `ymfm_opn.cpp`）からForthへ翻訳したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。Forth整数による減衰更新、caller-owned EG状態と専用counter、PREPARE/CLOCK API、引数検証・SSG-EG未対応の明示を加えました。独自API/配置と検証用`envelope.cpp` wrapperはMIT。原本engineはオフライン照合専用で、実行版へC++を組み込みません。[FMエンベロープ](docs/audio/FM_ENVELOPE.md)に範囲を記録します。

FMエンベロープには、同じ固定ymfmの`cache_operator_data/clock_envelope`に由来するD1R/D2Rのkeyscale、SL=15の31への展開、decay/sustainの段階遷移と線形増分・1023飽和を追加しました。BSD-3-Clause、Copyright (c) 2021, Aaron Giles、条件・免責はForth先頭に保持。途中rate/SL変更・ゼロrateを含む原本engineのオフライン比較を拡張しています。独自API・検証wrapperはMIT。

release rate（RR*4+2へkeyscaleを加算し最大63）、releaseの線形増分・1023飽和も同じ原本由来のBSD-3-Clause派生処理です。通常KEY edge・held/coalesced書込み・再triggerと位相resetを、未改変原本の公開debug/save_restore APIへ全12operatorで照合しています。原本の10byte保存形式の読取・位相境界値注入はオフライン試験のみです。実行時にC++を使わず、SSG-EG/CSMは後続タスクとして分離します。[FMエンベロープ](docs/audio/FM_ENVELOPE.md)に範囲を記録します。

`src/audio/fm-operator.fs`のquiet判定、EG+TLの1023 clamp、対数波形・減衰からの線形振幅と符号付与は、固定ymfm `fm_operator::compute_volume/envelope_attenuation`の非SSG-EG・非LFO OPN範囲をForthへ翻訳したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。独自getter・PREPARE/EG/phase tick接続と検証wrapperはMIT。原本C++はオフライン照合専用です。raw operator値とDAC後値を区別し、孤立条件を確認した4ケースでnative72clock更新/4clock保持も整数exact照合しました。algorithm/feedback、CSM、SSG-EGとhost audioは後続です。[単一FMオペレータ](docs/audio/FM_OPERATOR.md)に範囲を記録します。

`src/audio/fm-channel.fs`のalgorithm0〜7接続、modulator合計後のsigned half shift、位相変調と出力shiftは、同固定ymfm `fm_channel::output_4op`からForthへ翻訳したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。独自の純粋getter、caller-owned CLOCK接続・事前検査と検証wrapperはMIT。原本C++はオフライン照合専用です。[FMチャネル](docs/audio/FM_CHANNEL.md)に範囲を記録します。

routingとcarrier合成を分離し、各carrierを個別にsigned shiftします。O4を初期値として必要なO1/O2/O3を順に加え、追加のたびに`[-clipmax-1, clipmax]`へclipする原本順を保持します。O4単独carrierには無条件clipを加えません。同原本`fm_channel::clock/output_4op`由来の2段feedback履歴shiftとFB1〜7のO1変調も追加しました。独自配置はchannel予約cell3〜6をolder/newer/in/pendingへ割り当て、純粋getterを保つ明示CAPTUREと順序検査を加えたMIT部分です。FB0でも毎tick保存し、KEY/周波数変更で履歴をresetしません。原本の公開6byte状態と実ym2203 native波形へ照合し、CSM・SSG-EGは後続です。

`src/audio/opn-io.fs`のaddress/data/status、BUSY、SSG port方向とprescalerは、同固定ymfm `ymfm_opn.cpp/ymfm_ssg.cpp/.h`からForthへ移したBSD-3-Clause派生物です。Copyright (c) 2021, Aaron Giles、条件・免責全文をForth先頭に保持。独自104byte配置、borrowed FM、整数chipclock検査、callbackのcommit契約はMIT。[OPN I/O](docs/audio/OPN_IO.md)に採用範囲を記録します。timer/IRQ・SSG波形は後続です。

OPNの表現済状態にはwarm resetを追加し、EGcounter・address・prescale・BUSY等を保持してregister/履歴をresetします。原本の公開save_restoreと5445行を比較しました。未表現のlastFM/resampler/SSG発振器の状態までForthが一致したとはしません。未接続inputのFFは本プロジェクト方針で、ymfm基底external_readの既定0とは異なります。

`src/audio/opn-main.fs`は固定MAMEのmk2sr 44/45 port mapとMSX-controller bit配線を照合した独自MITのMAIN glueです。参照元は`pc8801.cpp`（Angelo Salese）と`msx/ctrl/ctrl.h/joystick.cpp`（Wilbert Pol）、いずれも対象はBSD-3-Clauseですが、コード・コメントの転載や逐語翻訳はありません。chipclock時刻・guard・borrowed bus・PA/PB provider・PB pin observerを構成しました。[OPN MAIN](docs/audio/OPN_MAIN.md)に未接続の実controller・timer/IRQ・SSG波形・native prescale周期駆動を記録します。

## MAME由来のIRQ制御

`src/irq.fs`は固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`src/mame/nec/pc8001.cpp`（Curt Coder, Angelo Salese）と`src/devices/machine/i8214.cpp`（Curt Coder）の制御を、正規化したPC-88用状態へForthで移したBSD-3-Clause派生物です。著作権表示と条件全文は`LICENSES/BSD-3-Clause-MAME.txt`に保持します。割込番号の反転をlogical source番号へ統一し、caller-owned配置・診断API・引数検証を追加しました。MAMEの`int_dis_hack`を含む採用方針とQUASI88との差異は [IRQ](docs/IRQ.md) を参照。原本の実行コードをネイティブ部品としてリンクしません。

## uPD3301 CRTCの仕様参照

`src/crtc.fs`は、固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`src/devices/video/upd3301.{cpp,h}`と固定QUASI88 `b74475c0ad245b2f45cbd1737f9223f175dc3152`の`src/pc88/crtcdmac.c`を照合し、コマンド・bit定義と採用する互換動作から独自に構成したForth状態機械です。MAMEの対象ファイルはBSD-3-Clause、copyright-holders: Curt Coder, Angelo Salese。QUASI88は差異の照合用です。原本のコード・コメントの転載や逐語翻訳をせず、caller-owned配置・parser/APIは新規MITコードです。status bit7、破壊読出し、ME=0等は参照実装由来の初版方針で、実機確認済みとはしません。[CRTC](docs/CRTC.md)に採用範囲を記録します。

`src/text-attributes.fs`の属性pair展開と色・装飾ラッチは、同固定MAME `upd3301::default_attr_fetch`と`pc8001_base_state::attr_fetch`からForthへ移植したBSD-3-Clause派生部分を含みます。copyright-holders: Curt Coder, Angelo Salese、条件・免責全文をForth先頭に保持。独自caller-owned context/API/入力検査はMIT。短いFIFO末尾の仮想80による範囲外読出し防止、明示frame初期化、未対応mode拒否を追加しました。[テキスト属性](docs/TEXT_ATTRIBUTES.md)にQUASI88との差異と採用範囲を記録します。

`src/video-io.fs`は固定MAMEのCRTC/DMA port mapとOUT30のbit・初期値を接続上の事実として参照し、既存機器APIへ結線した独自MITコードです。外部コード・コメントの転載や逐語翻訳はありません。借用CRTC/DMA、MAIN port-cycle時刻、設定latch、後置write observerと明示resetを構成しました。[VIDEO I/O](docs/VIDEO_IO.md)に未実装の走査生成・CMT等とreset責任を記録します。

`src/video-time.fs`は固定MAME `upd3301::recompute_parameters`のgeometry式、`pc8801.cpp`のoscillatorとXTAL→u32整数化を仕様事実として参照した独自MITの整数時刻APIです。原本コード・コメントの転載や逐語翻訳はありません。128bit積の商・剰余からframe/scanline/Hblank/Vblank時刻を算出し、反復丸めを避けます。MAMEのHRTC timerとvisareaの差やQUASI88固定周期との差は[走査時刻](docs/VIDEO_TIME.md)に記録し、実機測定済みとはしません。

`src/video-clock.fs`は独自MITのcaller-ownedイベント時計です。固定MAME `upd3301::vrtc_update`のVRTC/VE/Estatus・点滅counter条件を仕様上の事実として照合し、単一next event、数学的VRTC query、phase更新、MAIN IRQ/IN40接続とframe sinkを構成しました。原本コードやコメントの転載・逐語翻訳はありません。[帰線時計](docs/VIDEO_CLOCK.md)に発生時刻と適用時刻、失敗状態、未接続の時刻付き設定変更・描画DMAを記録します。

## Intel 8257 DMAの仕様参照

`src/dma.fs`はIntel Peripheral Design Handbook（February 1979、8257/8257-5項、印刷1-78〜1-80）のレジスタ・F/L・TC/autoload仕様から独自に構成したcaller-owned Forth状態機械です。固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`src/devices/machine/i8257.{cpp,h}`（BSD-3-Clause、cpp: Curt Coder / Carl、h: Curt Coder）と固定QUASI88 `b74475c0ad245b2f45cbd1737f9223f175dc3152`の`src/pc88/crtcdmac.c`は差異の照合用です。原本コード・コメントの転載や逐語翻訳をせず、新規状態配置/parser/APIはMIT。mode書込時F/L reset、UPDATEの保留・解除は一次資料に基づく採用仕様で、実機測定済みとはしません。[DMA](docs/DMA.md)に出典URLと差異を記録します。

`src/text-dma.fs`のraw行転送はCRTC/8257状態APIを接続する独自Forthコードです。固定MAME `pc8801.cpp`の`dma_mem_r/dackv/verify_cb<2>`接続と`upd3301.cpp`のDACK受信、固定QUASI88 `crtcdmac.c`の物理テキスト読出しを参照しました。VERIFYでもCRTCへ実byteを渡す挙動はMAME由来のPC-88互換方針であり、8257単体仕様の変更・実機測定結果とはしません。新規接続/APIはMITで、参照ソースの転載・逐語翻訳はありません。物理Text領域と行単位underflowの範囲は [TEXT_DMA](docs/TEXT_DMA.md) に記録します。

## MAME由来のuPD1990Aシリアル状態

`src/rtc.fs`は固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`src/devices/machine/upd1990a.cpp/.h`のシリアル状態処理をForthへ移したBSD-3-Clause派生物です。copyright-holders: Curt Coder, hap。条件全文を`LICENSES/BSD-3-Clause-RTC.txt`に保持。caller-ownedな1990-onlyの40bit状態、診断用raw seedと独立year、引数検証を追加しました。[RTC](docs/RTC.md)に採用仕様・差異・確認範囲を記録します。

`src/rtc-clock.fs`の正常秒進行とTIME_SET後のdivider再開方針、DOUT/TP波形、OE=1 TEST raw40bit加算も、同固定MAME `upd1990a.cpp`に基づくBSD-3-Clause派生物です。copyright-holders: Curt Coder, hap、条件全文は`LICENSES/BSD-3-Clause-RTC.txt`に保持。caller-ownedな時間context、独立Gregorian normalカレンダー、整数ns/source tick変換、時刻付きpin wrapperと事前検証を追加しました。[RTC時間進行](docs/RTC_CLOCK.md)に参照実装との差異と範囲を記録します。

DOUT/TPの解析的な半周期波形は32768Hz source tickと正確なns原点から累積toggleを計算します。TEST raw代入とREAD pulseは半ns精度の解析式で合成し、event cacheと位相を保つTEST離脱を追加しました。zero-delay timerをcommand直後に処理し、TEST代入とpulseが同時なら代入を先にする採用順序です。実機やMAMEの全同時刻orderingの保証とはしません。

TESTにはraw40bit一括carry・wrap、独立normal保持と元expiryへのcatch-up再開を追加しました。timer enable/expiryの意味は固定MAME `schedule.cpp`（BSD-3-Clause、Aaron Giles）を参照しましたが、そのスケジューラコードは取り込んでいません。独立逐次oracle・巨大時刻・分割/一括実行を試験しました。

`src/rtc-io.fs`は固定MAME `pc8001.cpp::port10_w`と`pc8801.cpp::port40_r/w`のbit割当て・STB先CLK後という接続の事実を参照し、既存Forth APIへ結線した独自MITコードです。原本コード・コメントの転載や逐語翻訳はありません。MAINのport-cycle時刻・借用clock・設定可能な静的入力とhookを接続し、本体600Hz sourceとの独立性を人工試験しました。[RTCポート接続](docs/RTC_IO.md)に未接続peripheralとcallback例外の契約を記録します。

`src/system.fs`は固定MAME `pc8801.cpp`のmk2sr DSW/CTRL bit定義・非mode既定値と、固定QUASI88 `pc88main.c/.h`のboot mode tupleを仕様上の事実として照合した独自MITコードです。外部コード・コメントの転載や逐語翻訳はせず、raw DIPのmode bit除外、boot/reset専用API、MAIN専用I/O登録、引数・状態検査を構成しました。[本体設定](docs/SYSTEM.md)にMAME既定とQUASI正規化方針を分けて記録します。入力値の提供をもってserial/printer/CMT/wait/画面周期の実装済みとはしません。

## ANK文字パターンの形式参照

`src/characters.fs`は固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`pc8801.cpp`（BSD-3-Clause、Angelo Salese）のmk2sr cgrom領域定義・8×8 layoutと、`pc8001.cpp`（BSD-3-Clause、Curt Coder / Angelo Salese）の行・bit順を参照した独自Forth実装です。原本コード・コメントの転載や逐語翻訳はせず、caller-owned借用source/APIと0/1 byte展開は新規MITコードです。ANK領域はkanji1 offset1000H/800Hを参照し、ROMデータを同梱・複製しません。16×16漢字I/Oとは分けて扱います。[ANK文字パターン](docs/CHARACTERS.md)に形式と検証を記録します。

`src/text.fs`のcaller-owned framebufferとraw DMA/ANK APIの接続、独自state/API/事前検査はMIT。40桁のraw偶数slot、横2倍、24KHz相当の縦2倍、標準20/25行の配置を採用しています。[テキスト描画](docs/TEXT.md)にencoded geometryと部分frameの契約を記録します。

`src/text.fs`のdot生成・装飾優先順位・半図形maskと属性FIFO上限は、同固定MAME `pc8001.cpp::draw_text`と`upd3301.cpp`のcommand処理をForthへ移植したBSD-3-Clause派生部分です。copyright-holders: Curt Coder, Angelo Salese、条件・免責全文はソース先頭と`LICENSES/BSD-3-Clause-MAME.txt`に保持。QUASI88は仕様照合のみです。palette0〜7とは別に埋込1bit不透明maskを追加し、黒のforegroundと透明backgroundを区別します。maskの状態/API/bitsetは独自MIT。MAME `palette.h`のalpha255と透明0は意味の確認に使い、そのコードは移植していません。cursor/blink・走査timingは後続です。

cursorと文字blink・RVVの優先順位も固定MAME `draw_text`由来のBSD-3-Clause部分です。mode2を非点滅block、mode3を明示phaseで点滅する選択はQUASI88のbit仕様を照合して採用しました。caller-owned phase APIはMIT。実機cursor形状や点滅周期を確認済みとはしません。

underline mode0/1は利用者選択に従い、指定ローカルQUASI88（waitingmoon/quasi88、Git `19898729564def241def40c663c4d78759dad203`）で確認したLOWER toggle・縦倍化の仕様事実を独自Forthとして実装しました。QUASI88原本はBSD-3-Clause、Copyright 1998–2018 Showzoh Fukunaga / Raphaël Zumer。Cコード・コメントの転載や逐語翻訳はなく、当該独自部分はMITです。対象cellだけ200行1走査線・400行2走査線とし、他cellの装飾は既存MAME由来を維持する混成互換方針です。[採用範囲と資料](docs/CURSOR_REFERENCES.md)に実機未確認の点を記録します。

`src/sub-memory.fs`は固定MAME `pc80s31k.cpp`内の標準`pc80s31_device`のmap・port・固定ACKという事実を参照し、既存Z80 APIへ結線した独自MITコードです。MAME原本はBSD-3-Clause、Angelo Salese / Olivier Galibert。原本コード・コメントの転載や逐語翻訳はしていません。QUASI88はmirror/alias差異の照合用で、標準mapへは採用していません。[SUBメモリ](docs/SUB_MEMORY.md)にROM paddingとprogram未割当値の根拠・K型との差異を記録します。ROM自体の変更・同梱は行いません。

`src/ppi.fs`はIntel 8255A/8255A-5のmode/BSR/方向・latch定義から独自に構成したcaller-owned状態/APIで、新規MITです。固定MAME `i8255.cpp`（BSD-3-Clause、Curt Coder）はread/write/resetの照合用で、原本コードやコメントの転載・逐語翻訳はありません。制御語readbackと入力中A/B write無視は参照互換方針、非接続pin/未駆動highは明示した初期値方針です。[PPI](docs/PPI.md)に未対応modeとcallback契約を記録します。

## MAME由来の第1水準漢字ROM I/O

`src/kanji.fs`は固定MAME `922fe7634458e210f17941c021cf597fa391323e`の`src/mame/nec/pc8801.cpp`にある`kanji_r/kanji_w`からForthへ移したBSD-3-Clause派生物です。copyright-holder: Angelo Salese。全文は`LICENSES/BSD-3-Clause-MAME.txt`に保持。第1水準限定のcaller-owned借用ROM view、ready/size検査、独立16bit latchとMAIN専用I/O登録を追加しました。EA/EBのFF/no-opは参照実装由来の未解明register方針です。第2水準、漢字描画、ANK抽出とは分けて扱います。[漢字ROM I/O](docs/KANJI.md)に範囲を記録します。

ROM・フォントROM・ゲーム・市販ディスクイメージは本プロジェクトのライセンス対象ではなく、リポジトリと配布物に含めません。

`src/audio/ssg-tone.fs`のtone counter、period decode、gateと32段振幅表は固定ymfm `7c14828549bcfc0fde5347aa32518eb25386d68b` の `ymfm_ssg.cpp/.h` をForthへ移したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles。条件・免責全文をソース先頭と `vendor/ymfm/LICENSE` に保持します。独自caller-owned配置と借用APIはMIT。native C++は検証専用で実行版へリンクしません。[SSG tone](docs/audio/SSG_TONE.md)に未対応機能と検証範囲を記録します。

`src/audio/ssg-noise.fs`の17bit LFSRとnoise周期counterも同固定ymfm由来のBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文をソース先頭と `vendor/ymfm/LICENSE` に保持します。caller-owned配置/APIはMIT。[SSG noise](docs/audio/SSG_NOISE.md)に検証と限界を記録します。

FMのdirty maskとprepare counter、dirty優先とclean4097tick cadence、warm resetのcounter保持は同固定ymfm `ymfm_fm.ipp` のengine prepare/reset規則をForthへ翻訳したBSD-3-Clause部分です。Copyright (c) 2021, Aaron Giles、既存の条件・免責通知を維持します。独自header/APIと専用検証器はMIT、原本engineへのアクセスは検証専用です。

`src/audio/ssg-envelope.fs`の周期counter、16形状のvolumeとhold clamp、`ssg-tone.fs`のEG/固定音量選択は同固定ymfm由来のBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、条件・免責全文を各ソース先頭と `vendor/ymfm/LICENSE` に保持します。借用API・明示retrigger接続は独自MIT。[SSG envelope](docs/audio/SSG_ENVELOPE.md)に副作用と検証範囲を記録します。

CSMのTimerA通知・dirty更新とnormal KEYとの合成、prepare後のCSM source消費も固定ymfm `ymfm_fm.ipp::engine_timer_expired` / `prepare` から `fm-state.fs` / `fm-envelope.fs` へ移したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles、既存ソース先頭の全文通知を維持します。CSM API/配置・検証wrapperは独自MIT、Timer期限生成は別モジュールです。

`src/audio/beep.fs`は固定MAME `pc8801.cpp`（BSD-3-Clause、Angelo Salese）の分周値と `beep.cpp`（BSD-3-Clause、Kevin Thacker）のgate再開規則という仕様事実を参照した独自MIT実装です。原本コード・コメントの転載や逐語翻訳はありません。整数ns analytic波形はMAME resamplerの移植ではなく、正規化振幅として扱います。[BEEP](docs/audio/BEEP.md)にbit7未解明と検証範囲を記録します。

`src/disk-ppi-link.fs`は固定MAME `pc80s31k.cpp` のA/B交差・C上位→相手下位というmailbox接続事実を参照した独自MITコードです。原本はBSD-3-Clause、Angelo Salese / Olivier Galibert。原本コード・コメントの転載や逐語翻訳はありません。immutable payload、時刻配送、caller-owned APIは新規実装。[接続仕様](docs/DISK_PPI_LINK.md)にmode0互換範囲と未接続APIを記録します。

FM SSG-EGの反転減衰、hold/alternate境界、位相reset/restart要求と4倍線形減衰の内部部品も固定ymfm `ymfm_fm.ipp` の `clock_ssg_eg_state` / `clock_envelope` / `envelope_attenuation` から `fm-envelope.fs` へ移したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles。既存全文通知を保持。API/配置・部品oracleは独自MIT、完全clock接続は次工程です。[SSG-EG](docs/audio/FM_SSGEG.md)に比較範囲を記録します。

`src/audio/opn-timer.fs`のtimer lifecycle、status/IRQstate、mode書込・満了・resetは固定ymfm `ymfm_fm.ipp` の `update_timer` / `engine_timer_expired` / `engine_check_interrupts` / `engine_mode_write` / resetからForthへ移したBSD-3-Clause派生です。Copyright (c) 2021, Aaron Giles。全文通知を先頭に保持。caller-owned配置/APIと原本検証wrapperは独自MIT。[OPN timer](docs/audio/OPN_TIMER.md)にIRQ observer・CPU bus未接続の範囲を記録します。

FM SSG-EGの実行時接続では、同固定ymfmの `start_attack` / `start_release` / operator `clock` に従う通常KEYとSSG再attackの区別、KEY OFFの反転補正、毎tickのSSG状態更新とdivider後のEG更新順、反転後TL加算を `fm-envelope.fs` / `fm-operator.fs` へ移しました。BSD-3-Clause、Copyright (c) 2021, Aaron Giles、各ファイルの全文通知を保持。独自Forth API/テストと新比較器はMIT。

`src/gvram.fs`は固定MAME `pc8801.cpp`（BSD-3-Clause、Angelo Salese）のplane stride/行80byte/bit順という仕様事実を参照した独自MITコードです。原本コード・コメントの転載や逐語翻訳はなく、borrowed memory APIと引数検証は新規実装。[GVRAM](docs/GVRAM.md)に範囲と人工CPU bank共有の検証を記録します。
