# AGENTS.md: lc

Windows用アプリケーションランチャー（C#/.NET WinForms）。
コマンド型・ボタン型・スケジューラーを統合する単一ユーザー向けGUIアプリ。
開発知識はAGENTS.mdおよびClaude Codeが参照する規約ファイル群に集約する。
利用者・外部開発者向け情報は`docs/`配下を参照する。

## 開発手順

`dotnet`・`node`・`pnpm`などはすべてmise経由で実行する（システムにインストールされたものは使わない）。
開発コマンドの一覧は[docs/development/development.md](docs/development/development.md)を参照する。

- リリースは`releaser patch`で実行する（minor・majorも同様）
  - releaserは未コミット変更と既定ブランチを確認し、pushとCI完了待機を経てリリースする
- コミット前の検証方法: `mise run test`
  - テストコードの単体実行なども極力`uvx --exclude-newer-package pyfltr2=false --from pyfltr2 pyfltr run <path>`を使う（直接呼び出さない）
  - 修正後の再実行時は`--commands=dotnet-build,dotnet-test`等で限定して実行する（最終検証はCIに委ねる前提）

## アーキテクチャの参照先

モジュール構成・主要な設計パターン・フック管理・環境変数の自動リロードなどの
アーキテクチャ概要は[docs/development/architecture.md](docs/development/architecture.md)を参照する。

## 共通品質基準

コード・設計・テスト・文書の作成と修正の前に`agent-basics:writing-standards`を起動する。
レビューとレビュー指摘の採否の判断の前には`agent-basics:review-standards`を起動する。
いずれも各スキルの読込表が示すreferences（C#は`references/csharp.md`など）を読む。
本プロジェクト固有の規約（次節）と`winforms-sta-reviewer`の起動条件は、共通品質基準に加えて適用する。
agent-basicsの導入は[開発ガイドの初回セットアップ](docs/development/development.md#初回セットアップ)を参照する。

## 実装上の不変条件・コーディング規約

実装上の不変条件はトピック別に規約ファイルとして分離している。

- Coreライブラリ（`src/Launcher.Core/Launcher.Core.csproj`）はWinForms・UI・Win32を参照しない。
  テストのために本体の可視性を緩和せず、判断処理を公開の純粋な型へ分けて通常の呼び出しでテストする。
  `InternalsVisibleTo`は使わない。UI動作は公開された操作からテストする
- スレッディング（`.claude/rules/threading.md`）:
  STAスレッド制約、スレッドモデル一覧、アイコンローダー並行度。
  C#ソース（`src/**/*.cs`）編集時に自動ロードされる
- Win32相互運用（`.claude/rules/win32-interop.md`）:
  Win32フックコールバック制約、モーダルダイアログのTopMost伝播、Shell IContextMenuのメッセージ転送。
  PIDL解放規約、IUnknown生ポインタとRCWの同時保持、ShellExecuteEx失敗時のhProcess解放。
  ContextMenuStrip項目のマウスボタン別ハンドラ設計、Application.DoEvents非使用。
  Shellモーダル呼び出し時の親メニュークローズ、ClosedイベントでのDispose遅延。
  AccessViolationクラッシュの診断。
  C#ソース（`src/**/*.cs`）編集時に自動ロードされる
- 永続化（`.claude/skills/persistence/`）:
  cfg/dat分離、XMLシリアライザ制約、ReplaceEnvList非対称性。
  XMLシリアライズ・設定永続化を扱うときに呼び出す
- 通知ダイアログ（`.claude/skills/notification-dialog/`）:
  非同期通知の追跡パターン、owner選定、フォーカス復元。
  通知UI・ダイアログ実装を扱うときに呼び出す
- ログ運用（`.claude/rules/logging.md`）:
  `DiagnosticLog`のレベル別API使い分け、パス・個人情報の出力禁止、カテゴリー命名規約。
  C#ソース（`src/**/*.cs`）編集時に自動ロードされる

## サブエージェント・スキル連携

`.claude/agents/winforms-sta-reviewer.md`に、STAスレッド・Shell API・Win32フック・
ConfigStore派生クラスの変更をレビューする専用エージェントがある。
該当箇所を変更した場合は呼び出しを検討する。

## 注意点

Linux環境では`mise run setup-linux`で環境を構築し、`mise run test`（`dotnet-test`を除く全チェック）と`mise run build`を実行できる。
テスト実行（`dotnet-test`）はWindows CIで行う。

`src/Launcher.Tests`にあるWindowsの通常テストは`Form.Show()`で可視のWinFormsフォームを表示するテストと`Application.Run(...)`でメッセージループを動かすテストを含む。
これらを対話中の端末で反復すると、ユーザーの画面でフォームの開閉が起きて作業を妨げる。

- 対話中のユーザー端末では、通常の検証に必要な回数だけ実行する
- 再現率の測定などの反復実行は、一時branchをpushしてWindows CIで行う
- 可視フォーム、モーダルダイアログ、Shell UIなど対話デスクトップへUIを表示するテストを追加した場合も同じ扱いとする
- Linuxの`mise run test`は`dotnet-test`を除くため、この制約の対象外である
