# Linux・macOSのCodexへの依頼と結果の形式

この文書は、Windows側メインタスクからLinux・macOS側のCodexへ作業を分担するときの依頼・報告の形式を定める。[作業ルール](../AGENTS.md)、[計画](PLAN.md)、[決定事項](DECISIONS.md)に従う。

`scripts/remote-codex.py` は、この形式でCodexをSSH起動し、結果を回収する補助ツールである。ソース配置とDropbox同期は行わない。ツールのmock試験と、実際のSSH/Codex・GUI・音声の検証結果は区別する。

## 作業先と役割

| 対象 | SSH接続先 | 作業ルート |
| --- | --- | --- |
| Linux実機 | `fuk@192.168.12.12` | `~/source/forth/PC8801emu` |
| macOS | `fuk@192.168.12.16` | `~/source/forth/PC8801emu` |

私有データの受け渡しは、Windowsの `C:\Users\n_fuk\Dropbox\.agent` と相手側の `~/Dropbox/.agent` を使う。作業リポジトリと共有フォルダは別の場所である。依頼時に対象マシンでホームを展開した絶対パスを確認し、Codexの作業ルートと共有フォルダの両方をアクセス許可対象に含める。共有フォルダの読み書きは利用者が許可済みである。

メインは作業の割り当て、対象リビジョンの指定、変更の統合、Gitのステージ・コミット・プッシュ、tqueの更新を行う。Linux・macOS側Codexと全サブタスクはtqueを参照するだけとし、直接更新しない。分担先はコミット・プッシュせず、担当した変更と検証結果をメインへ返す。

## 依頼の内容

依頼ごとに一意な `request_id` を付け、結果にも同じ値を使用する。tque番号は変わり得るため、作業名を必ず渡す。番号を添える場合は、メインが最新のタイトルと親を照合した参照情報として扱う。

| フィールド | 内容 |
| --- | --- |
| `protocol_version` | この形式の版。初版は `1` |
| `request_id` | 依頼と結果を対応付ける文字列 |
| `task_title` | 分担する具体的な作業名 |
| `target` | `linux` または `macos`、SSH接続先、作業ルート |
| `source_revision` | メインが指定する完全なGitコミットID |
| `permissions` | `verify` または `implement`、変更を認めるリポジトリ内のパス、共有フォルダとその用途 |
| `checks` | 検証項目のID、目的、実行するコマンドと合格条件 |
| `evidence_dir` | ログ・画像・音声などを返す共有フォルダ内の保存先 |

`verify` は指定リビジョンの検証であり、ソースを変更しない。`implement` は割り当てられたパスを変更できる。ビルド生成物や証拠の出力先も依頼に明記する。共通ファイルの変更が必要になった場合は、メインへ変更理由と対象を報告し、他の分担と調整する。

検証コマンドは作業ルートから実行する。引数配列で表せないシェル処理を依頼する場合は、使用するシェルとスクリプトを明記する。認証情報やROM内容をプロンプトへ埋め込まない。

以下は環境の読取確認を依頼するJSON例であり、ここでSSH接続や検証を実施したという記録ではない。コミットIDは例の基準であり、実際の依頼ではその時点の対象リビジョンへ置き換える。

```json
{
  "protocol_version": 1,
  "request_id": "pc88-linux-environment-001",
  "task_title": "Linux実機の環境を読み取り確認する",
  "target": {
    "os": "linux",
    "ssh": "fuk@192.168.12.12",
    "workdir": "~/source/forth/PC8801emu"
  },
  "source_revision": "65785f3e5086a41fe53b8536ef5eb078cde1b441",
  "permissions": {
    "mode": "verify",
    "write_paths": [],
    "shared_dir": "~/Dropbox/.agent",
    "shared_use": "依頼・証拠・結果の受け渡し。tque更新、コミット、プッシュはメインのみ"
  },
  "checks": [
    {
      "id": "host",
      "purpose": "実際のOSとCPUを記録する",
      "argv": ["uname", "-srm"],
      "pass_when": "終了コード0で対象ホストのOS・CPUが報告される"
    },
    {
      "id": "identity",
      "purpose": "接続ユーザーを確認する",
      "argv": ["id", "-un"],
      "pass_when": "終了コード0でfukが報告される"
    }
  ],
  "evidence_dir": "~/Dropbox/.agent/PC8801emu/pc88-linux-environment-001"
}
```

## リビジョンと実行状態の照合

分担先は実行前に、作業ルート、`git rev-parse HEAD`、Gitの変更状態を確認し、実行後にも記録する。検証だけを依頼された場合は、指定コミットと一致し、未コミットのソース変更が混在していない状態で行う。相違があれば勝手にリセット・切り替えをせず、`blocked` としてメインへ返す。

実装を依頼された場合は、指定コミットを作業の基準とし、変更したファイルと検証時のファイル状態を報告する。メインが統合・コミットした後、3 OS比較に使うコミットIDを改めて指定する。各OSで別々に変更した作業ツリーを、同一リビジョンの比較として扱わない。

結果には、Codex、Sigma、必要なツールの実際のバージョンと検証機の情報を添える。未導入・未検出ならその状態を記録する。あるツールが見つからないことを、必要な検証そのものの成功とは扱わない。

## 結果の内容

| フィールド | 内容 |
| --- | --- |
| `protocol_version` / `request_id` | 受け取った依頼と一致する値 |
| `status` | `passed`：依頼された合格条件を満たす、`failed`：実行して不一致・エラー、`blocked`：環境やリビジョン等で実行できない |
| `source` | 実際のコミットID、作業ルート、実行前後の変更ファイル |
| `environment` | OS・CPU・ツールの版など、結果の再現に必要な情報 |
| `checks` | 依頼の検証ID、実際のコマンド、終了コード、判定、証拠ファイル |
| `changes` | 分担先が変更したファイルと概要。検証だけなら空配列 |
| `unverified` | 実施していない確認とその理由 |
| `issues` | 再現条件、エラー、追加判断が必要な点 |

コマンドを起動できなかったときの終了コードは `null` とする。非ゼロの終了コード、SSH切断、時間切れ、Codexのエラー、結果JSONの欠落や解析失敗を成功に読み替えない。分担先から結果が返らない場合は、メインが取得できたログと状態を記録する。

```json
{
  "protocol_version": 1,
  "request_id": "pc88-linux-environment-001",
  "status": "blocked",
  "source": {
    "expected_revision": "65785f3e5086a41fe53b8536ef5eb078cde1b441",
    "actual_revision": null,
    "workdir": "~/source/forth/PC8801emu",
    "changed_paths_before": null,
    "changed_paths_after": null
  },
  "environment": {},
  "checks": [
    {
      "id": "host",
      "argv": ["uname", "-srm"],
      "exit_code": null,
      "status": "not_run",
      "evidence": []
    },
    {
      "id": "identity",
      "argv": ["id", "-un"],
      "exit_code": null,
      "status": "not_run",
      "evidence": []
    }
  ],
  "changes": [],
  "unverified": [
    "対象リビジョン、OS、CPU、接続ユーザーを確認していない"
  ],
  "issues": [
    "形式を示す未実行の例。実際の接続結果や確認済みの環境を表すものではない"
  ]
}
```

実際に検証できた項目は `checks` の各項目を `passed` または `failed` とし、実行したコマンド、終了コード、結果の要点と証拠の相対パスを記録する。未実施なら `not_run` と理由を残す。ルートの `status` は、依頼された合格条件全体に対する判定である。

## 証拠・私有データと回収

- 依頼IDごとの共有フォルダへ、依頼、結果、実行ログ、必要な画像・音声を分けて置く。報告から証拠ファイルを特定できるようにする。
- ROM・ゲーム・ディスク内容や認証情報をJSON、通常の実行ログ、プロンプトへ含めない。データの同一性は、必要なファイルの名前・サイズ・ハッシュで確認する。
- ROM等の受け渡しでは、Dropboxへ置いたことだけを完了とせず、相手側でファイル一覧・サイズ・ハッシュの一致を確認してから使用する。部分同期や不一致はメインへ報告する。
- 生の私有データと、その内容を含み得る画面・音声・診断資料は共有フォルダで回収する。メインはGitへ登録する文書・ログに私有データが含まれないか確認する。
- SSH接続成功、コマンド成功、ヘッドレスの画像・PCM比較、実際のGUI・入力・音声の確認を別の検証項目として記録する。GUIや実際の音を確認できない場合は `unverified` に残す。

メインは依頼ID・対象リビジョン・証拠・合格条件を照合し、必要な変更を統合して検証する。その後、関連ファイルのコミット・プッシュ、リモート照合、tqueへの結果記録と完了操作を行う。分担先の `passed` は報告であり、tqueを直接完了にする操作ではない。

## SSH起動・回収ツール

メインは [remote-codex.py](../scripts/remote-codex.py) に接続先、依頼JSON、相手側Codexの実行パス、ローカルの結果保存先を明示する。以下は実行方法の例であり、実際の依頼JSONを準備してから使用する。

```powershell
python scripts/remote-codex.py --host fuk@192.168.12.12 --request C:\Users\n_fuk\Dropbox\.agent\PC8801emu\request.json --codex /home/fuk/.local/bin/codex --output C:\Users\n_fuk\Dropbox\.agent\PC8801emu\result.json
```

- 必須指定は `--host`、`--request`、`--codex`、`--output`。macOSのCodexパスは環境確認で判明したものを指定し、Linuxのパスを自動流用しない。
- `--events` でCodexのJSONL、`--stderr` でSSH/Codexの標準エラーをローカルに保存できる。生ログは私有情報を含み得る証拠として扱う。通常はDropboxの依頼用フォルダ等へ置き、Git登録前には内容を確認する。
- SSHは非対話で実行し、既存ホスト鍵を照合する。新しいホスト鍵の受け入れ、ログイン設定変更、ソースのリセット・チェックアウト・同期を自動では行わない。
- 実行前にHEADと変更状態を確認する。指定コミットと異なる場合や未コミット変更がある場合は、Codexを起動せず `blocked` を返す。実行後にもHEADと変更状態を確認する。
- 同じ状態確認のSSH呼び出し内で、指定済みの作業ルートと共有フォルダそれぞれへ移動して `pwd -P` を取得する。Codexの `-C` と `--add-dir` には、その物理パスを渡す。macOS等で `~/Dropbox` がsymlinkでも、既に許可された `~/Dropbox/.agent` と同一のフォルダを指すためであり、別の書き込み先を追加するものではない。symlinkや設定自体は変更しない。実行前後で解決先が変わった場合は失敗とする。
- Codexは `exec --ephemeral --json` で起動し、依頼を標準入力へ渡す。作業ルートと `--add-dir` による共有フォルダを指定する。既定の `verify` は `read-only`。`implement`、空でない `write_paths`、または `permissions.shared_write: true` の指定がある場合は `workspace-write` を使う。
- `write_paths` はリポジトリ内の相対パス。ファイルは完全一致、末尾 `/` のパスはその配下を指定する。`verify` で許可できるGit上の変更は、そこに新規作成した未追跡の生成物だけとし、追跡済みソースの変更は失敗にする。`implement` でも指定外の変更は失敗にする。この事後照合はGitが表示する変更が対象であり、サンドボックスの代わりではない。
- 共有先への証拠の書き込みが必要な依頼では、追加フィールド `permissions.shared_write` を `true` にする。既定は `false` で、書き込み不要の `verify` は結果を標準出力で返し、メインがローカルへ保存する。共有先の書き込みを許可しても、ソース変更の許可範囲は広げない。
- SSHの非ゼロ終了、`turn.failed`、`error`、最終JSONや`turn.completed`の欠落、依頼IDや検証IDの不一致、失敗した検証を `passed` とする報告を成功にしない。指定したコマンドと報告されたコマンドも照合する。
- 依頼プロンプトには、対象リビジョンと確認済み作業パスを埋めた最小の結果JSONを添える。分担先は `source.expected_revision`、`source.actual_revision`、`source.workdir`、`source.changed_paths_before`、`source.changed_paths_after`、`checks[].argv`、`checks[].evidence` 等のキーをそのまま使う。`actual_argv`、`revision`、`entries`へ改名しない。実行できない場合も既知のリビジョン情報は保ち、未実施項目を `not_run` として `blocked` の理由を報告する。
- `--timeout` はCodexを起動するSSHの上限秒数で、既定600秒。実行前後の状態確認はそれぞれ最大30秒。時間切れ時に、相手側のCodexも停止したとは断定せず、その点を問題として返す。
- ローカル終了コードは `passed` が0、`failed` が1、`blocked` または入力・入出力エラーが2。結果JSONを書けない場合は標準エラーと非ゼロ終了で通知する。

mock試験は `python -B -m unittest discover -s tests -p test_remote_codex.py -v` で実行する。ライブ接続もデータ転送も行わない。
