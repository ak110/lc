# 開発ガイド

## 開発環境の構築手順

### 必要環境

- Windows 10/11、またはLinux
- mise
- Visual Studio Code

Windowsで`mise run test`を実行するには、`ReleaseWorkflowTests`が呼び出すPowerShell 7の`pwsh`が必要である。
`pwsh --version`で7系のバージョンが表示されることを確認する。

Linuxでは、.NETの実行に要るOSのライブラリ（ICU、OpenSSLなど）を事前に導入する。
必要なライブラリはディストリビューションごとに異なるため、[.NETのLinux依存ライブラリの公式一覧](https://learn.microsoft.com/dotnet/core/install/linux-debian#dependencies)を参照する。

### 初回セットアップ

通常のセットアップではGitフックを登録し、コミットテンプレートを設定する。
Codex用など、既存のフックや共有のGit設定を保つLinuxの専用作業ツリーでは、通常のセットアップを行わず、次の手順で依存だけを導入する。

#### Linuxの専用作業ツリー

1. 上記の.NET用ライブラリを用意し、チェックアウトした内容を信頼できる場合に限り、リポジトリのルートで次を実行する。

   ```bash
   mise trust
   mise install
   mise exec -- pnpm install --frozen-lockfile
   ```

2. .NET SDKの一覧とMarkdown用リンターのバージョンを確認する。

   ```bash
   mise exec -- dotnet --list-sdks
   mise exec -- pnpm exec markdownlint-cli2 --version
   ```

3. Gitフックを登録せずにファイルをチェックするには、`prek run --files`で対象を指定する。
   たとえば、`mise.toml`だけをチェックする場合は次を実行する。

   ```bash
   mise exec -- prek run --files mise.toml
   ```

4. 個別にチェックした場合も、コミット前には`mise run test`を実行する

#### WindowsとLinuxの通常のセットアップ

Windowsでは次を実行する。

```cmd
mise install && mise run setup
```

Linuxでは次を実行する。
miseが管理するツールの導入に続けて、`mise run setup`と同じ工程を実行する。

```bash
mise run setup-linux
```

#### コーディングエージェントの準備

コーディングエージェントで開発する場合は、共通品質基準のプラグイン`agent-basics`（マーケットプレイス`ak110-dotfiles`）を導入する。
Claude Codeでは、`.claude/settings.json`がマーケットプレイスの登録とプラグインの有効化をプロジェクトで共有する。
未導入の端末ではプロジェクトを開いたときに導入を案内されるため、それに従うか次のコマンドで導入する。

```cmd
claude plugin marketplace add ak110/dotfiles
claude plugin install agent-basics@ak110-dotfiles
```

Codexでは、`.codex/config.toml`がプラグインを有効にするだけで、マーケットプレイスの登録とプラグインの導入は行わない。
各端末で次のコマンドを1回実行する。

```cmd
codex plugin marketplace add ak110/dotfiles
codex plugin add agent-basics@ak110-dotfiles
```

agent-toolkitは任意であり、lcの開発に必須ではない。

## 開発コマンド

| コマンド               | 説明                                                        |
| ---------------------- | ----------------------------------------------------------- |
| `mise run setup`       | 通常の開発環境のセットアップ（Gitフックの登録を含む）       |
| `mise run setup-linux` | Linuxの通常の開発環境へのツール導入と`setup`の実行          |
| `mise run format`      | フォーマット + 軽量lint（開発時の手動実行用。自動修正あり） |
| `mise run test`        | 全チェック実行（これを通過すればコミット可能）              |
| `mise run build`       | リリースビルド                                              |
| `mise run clean`       | ビルド成果物の削除                                          |
| `mise run update`      | 依存パッケージの更新                                        |
| `mise run docs`        | ドキュメントのローカルプレビュー                            |

Linux環境の`mise run test`は`dotnet-test`を除く全チェック（ビルド、整形、Analyzer、文書lintなど）を実行し、`mise run build`で配布用exeを作成できる。
テストはwin-x64のself-containedで出力され、そのtesthostをLinuxで起動できないため、テスト実行（`dotnet-test`）はWindowsとWindows CIで行う。

## サプライチェーン攻撃対策

ロック尊重・公開待機・ピン留め運用・脆弱性検知の4点を基本方針とする。

- ロック尊重: 文書・開発用のNode依存は`pnpm-lock.yaml`に従って復元する。miseが導入する開発ツールのバージョンは`mise.lock`で固定し、`mise run update`の`mise lock --bump`で更新する
- 公開待機: Node依存の新しいバージョンは`pnpm-workspace.yaml`の公開待機設定に従って採用する
- ピン留め運用: GitHub Actionsを`pinact`でコミットのハッシュへ固定し、`mise run update`で更新する
- 脆弱性検知: Dependabot alertsと定期監査を併用する

lcは実行可能なアプリとして配布され、依存の問題がエンドユーザーの実行環境へ波及するため、脆弱性を検知する仕組みを設ける。
`master` 宛てのPRでは、追加・更新される依存の既知の脆弱性をGitHub ActionsのDependency Reviewで確認する。
マージ可否のルールは変更しない。`Directory.Packages.props` で中央管理するNuGet依存は依存グラフで一部しか認識できないため、直接・推移依存の監査は既存の定期監査で行う。

Dependabot alertsはGitHubの依存関係情報に基づく通知を担う。
依存を更新しない期間にもアドバイザリが追加・変更されるため、`Audit`ワークフローを定期実行する。
手動実行にも対応し、結果は[ActionsのAudit](https://github.com/ak110/lc/actions/workflows/audit.yaml)とSecurityのDependabot alertsで確認する。

監査は`Launcher.sln`を復元し、NuGetパッケージの直接・推移依存を対象にする。
アプリ用だけでなくAnalyzerとテスト用の依存も含む。
文書・開発用のNode依存は`pnpm audit`で確認する。
NuGet Auditはパッケージ依存の監査であり、配布exeへ同梱する.NETランタイム全体の脆弱性を網羅しない。

NuGetの`NU1901`〜`NU1904`は脆弱性の検出、`NU1900`と`NU1905`は監査情報の取得に関する問題を示す。
いずれも監査を失敗させるので、Actionsの診断コードとメッセージから原因を確認する。
pnpmも脆弱性の一覧とレジストリへの接続エラーを区別して確認し、監査の失敗を「脆弱性なし」と扱わない。
仕様は[NuGet Audit](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)と[pnpm audit](https://pnpm.io/cli/audit)を参照。

検出後は影響と修正済みバージョンを確認し、依存を更新して検証する。
Dependabot security updatesによる自動修正PRの作成は無効にし、検出への対応をその機能へ委ねない。
`.github/dependabot.yaml`の週次のversion updatesは、NuGet・GitHub Actions・npmの新しいバージョンを提案する別の機能として維持する。

## ドキュメントサイト運用

ドキュメントはGitHub Pagesでホストしている。

- ローカルプレビュー: `mise run docs`
- 自動デプロイ: masterブランチへのpush時に`Docs`ワークフローが自動実行される（`docs/`配下または`package.json`の変更時のみ）
  - ビルド後に全HTMLのリンク先（内部ページ・見出し・外部URL）を確かめ、リンク切れが無い場合だけ公開する。外部URLの429・5xx応答とタイムアウトは一時的な障害として失敗に数えない

## Analyzerルールの導入

新しいAnalyzerルールを導入する際は、まず`.editorconfig`で`none`に抑制し、
修正完了後に`warning`へ昇格する。
`TreatWarningsAsErrors=true`環境では`suggestion`もビルドに表れないため、
`dotnet format --diagnostics`で対象箇所を列挙する。

`pyfltr`の`dotnet-format`は空白とusingの順序だけを自動修正する。
styleとAnalyzerのルールのうち、ビルドで実行され`.editorconfig`で`warning`以上にした診断は`dotnet-build`のエラーとして表れるため、診断に従って手で直す。
`suggestion`以下の診断は`dotnet-build`にも`dotnet-format`にも表れない。

## 環境制限

- WinForms Designer.csのマルチバイト文字を含むテーブル等ではmarkdownlint MD060が発生する場合がある

## リリース手順

`releaser`でリリースする。これは作者の[dotfiles](https://github.com/ak110/dotfiles)が提供するコマンドであり、
lcの`mise install`と`mise run setup`には含まれない。
GitとGitHub CLI（`gh`）をPATHへ追加し、`gh auth login`で公開先へ書き込めるアカウントに認証する。
GitのpushとActionsのworkflow起動ができる権限を用意する。
GitHub CLIは[公式の導入案内](https://cli.github.com/)から導入する。

未導入の環境では、lcと同じ親フォルダーへdotfilesを取得する。
以下はlcのルートで実行するWindowsのコマンド例である。
`uv run --project`はdotfilesの依存とコマンドを解決し、リリース対象の作業フォルダーはlcのまま保つ。

```cmd
git clone https://github.com/ak110/dotfiles.git ..\dotfiles
uv run --project "..\dotfiles" --frozen --no-dev releaser --help
```

dotfilesが既に別の場所にある場合は`..\dotfiles`をそのパスに置き換え、空白を含む場合も引用符で囲む。
Pythonの必要バージョンと依存はdotfilesの`pyproject.toml`と`uv.lock`に従う。
`--frozen`を付け、導入のためにロックファイルを更新しない。

既定ブランチで未コミット変更がないことを確認し、更新種別を1つ選ぶ。
未pushのcommitがあれば`releaser`がpushし、CI完了を待ってからリリースする。
majorはユーザーが明示的に指定した場合だけ実行する。

```cmd
uv run --project "..\dotfiles" --frozen --no-dev releaser patch
uv run --project "..\dotfiles" --frozen --no-dev releaser minor
uv run --project "..\dotfiles" --frozen --no-dev releaser major
```

dotfilesのコマンドが既にPATH上にあれば、同じ処理を`releaser patch`などで実行できる。
`releaser`はCI完了を待ち、リリースworkflowを起動・監視してローカルを同期する。
結果の確認: <https://github.com/ak110/lc/actions>
