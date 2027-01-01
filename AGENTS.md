# AGENTS.md: lc

lcの開発担当は、単一ユーザー向けのWindowsランチャー（C#/.NET WinForms）でコマンド型・ボタン型・スケジューラーを併用できる状態を保つ。
らんちゃは常駐を前提とし、まれな中断に備えて複雑な仕組みや専用の通知を追加しない。
目的・要件・選好・認可が不明でユーザーの判断が必要なときは確認し、その範囲内の技術手段は担当が選ぶ。

## 作業に応じた規範

変更箇所の不変条件を守るため、共通基準と該当するプロジェクト規範を併用する。

- コード・スクリプト・CI設定を書く・直す前に`agent-basics:coding-standards`を起動し、「実装の共通基準」に従う。
  言語別の資料（C#なら`agent-basics:coding-standards/references/csharp.md`）は、同スキル「適用する基準の選び方」の表に当たる時に読む
- テストコードを書く・直す前と検証方法を選ぶ前に`agent-basics:testing-standards`を起動する
- 画面・通知を書く・直す前に`agent-basics:ui-ux-standards`を起動する
- 設計案を選ぶ・比べる前に`agent-basics:design-standards`を起動する
- 文書・コメント・画面やCLIの文言を書く・直す前に`agent-basics:writing-standards`を起動する
- レビューする時は`agent-basics:review-standards`を起動する
- 受けた指摘の採否を決めて直す時は`agent-basics:reviewee-standards`を起動する
- 各スキルの読込表に従って該当資料を読む
- 通知UI・ダイアログを実装するときは`notification-dialog`（`.claude/skills/notification-dialog/SKILL.md`）で通知の追跡・owner・フォーカス復元を確認する
- XMLシリアライズ・設定永続化を扱うときは`persistence`（`.claude/skills/persistence/SKILL.md`）で保存と復元の条件を確認する
- 自己更新の退避・配置・復旧やテストの起動手順を変えるときは`update-batch-boundaries`（`.claude/skills/update-batch-boundaries/SKILL.md`）で復旧境界を検証する

`src/**/*.cs`の編集時はスレッド制約・Win32相互運用・ログへの個人情報混入防止のため、`.claude/rules/`の`threading.md`・`win32-interop.md`・`logging.md`を適用する。
自動ロードされない環境では直接読む。
`src/**/*.cs`の変更をレビューする時も、この3ファイルと「CoreとUIの境界」、差分が当たる`persistence`・`notification-dialog`を読み、差分と呼び出し元がその規約を守ることを確かめる。

## UIの選好

- ボタン型ランチャーのボタンは、短い名前の時に余白が目立たないよう64x64（表示倍率100%換算。倍率に応じた拡大は妨げない）から高さを増やさず、文字とアイコンの重なりを許容する（ユーザー指定）。

## CoreとUIの境界

判断処理をUIから独立してテストできるよう、`src/Launcher.Core/Launcher.Core.csproj`ではWinForms・UI・Win32を参照せず、UI側から公開の純粋な型を呼び出す。
実装の詳細にテストが依存するのを防ぐため、`InternalsVisibleTo`は使わず、テスト用に本体の可視性を緩めない。
判断処理は通常の呼び出しで、UI動作は公開された操作からテストする。
プロジェクト構成は[アーキテクチャ](docs/development/architecture.md)、フック管理や環境変数の自動リロードは実装とテストを参照する。

## 検証とリリース

開発環境とCIのツールのバージョンをそろえるため、`dotnet`・`node`・`pnpm`などはシステムに導入済みのものを使わず、すべてmise経由で実行する。
agent-basicsの導入と開発コマンドは[開発ガイド](docs/development/development.md#初回セットアップ)を参照する。

- コミット前は`mise run test`で検証し、修正後の再実行は`--commands=dotnet-build,dotnet-test`などで実行するチェックを限定する（この例はテストを限定しないため、Windowsではローカル実行対象のテストがすべて動く）
- 単体実行でもチェックの設定を共有するため、極力ツールを直接呼ばず`uvx --exclude-newer-package pyfltr2=false --from pyfltr2 pyfltr run <path>`を使う
- `pyfltr run`のパス指定では、実行するテストを限定できない。
  指定したファイルやディレクトリの配下に`*.cs`・`*.csproj`・`*.sln`・`Directory.Build.props`のいずれかがあると、`dotnet-test`が対象テストを実行する（ローカルのWindowsでは画面・入力・クリップボード・製品起動を伴う試験はスキップされる）。
  - Windowsで一部のテストだけを実行するには、`run`の後に`--commands=dotnet-test '--dotnet-test-args=--filter FullyQualifiedName~<テストクラス名>'`を付ける。
    `[WindowsUiFact]`・`[WindowsUiTheory]`だけのクラスは、ローカルではスキップされる
  - テストを実行しないときは、`run`の後に`--disable=dotnet-test`を付ける（Linuxの`mise run test`には指定済みだが、`pyfltr run`を直接呼ぶときは付かない）
- Linuxでは`mise run setup-linux`の後に`mise run test`（`dotnet-test`以外の全チェック）と`mise run build`を実行できる
- `dotnet-test`はWindowsだけで動く。
  ローカルのWindowsでは画面・入力・クリップボード・製品起動を伴わない試験だけを実行し、全試験の最終判定はWindows CIで行う
- リリース時は`releaser patch`（`minor`・`major`も同様）が未コミット変更と既定ブランチを確認し、プッシュとCI完了待機を経てリリースする

## 対話中の端末での検証

`Launcher.Tests`はローカルのWindowsで実行するとき、画面・実入力・クリップボード・別プロセスでの製品起動を伴う試験（`[WindowsUiFact]`・`[WindowsUiTheory]`）を理由付きでスキップする。
そのため、ユーザーの画面にウィンドウを出さずカーソルとクリップボードにも触れない。
画面・実入力・クリップボードを使う試験か、別プロセスで製品を起動する試験を追加する時は、`[WindowsUiFact]`または`[WindowsUiTheory]`を付ける。
ローカルでは環境変数`CI`や`GITHUB_ACTIONS`を`true`・`1`に設定しない（設定するとスキップが外れてユーザーの画面・カーソル・クリップボードを操作する）。
画面・実入力・クリップボード・製品起動を伴う試験の実行（再現率を測るための反復実行を含む）は、一時ブランチをプッシュしてWindows CIで行う。
Linuxの`mise run test`は`dotnet-test`を除くため、画面への影響を気にせず再実行できる。
