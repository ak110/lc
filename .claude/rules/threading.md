---
paths:
  - "src/**/*.cs"
---

# スレッディング・STA関連のルール

本書はlc固有の規約を定める。C#を含む共通の品質基準は`agent-basics:coding-standards`（`references/csharp.md`など）が定め、本書はそれに加えて適用する。

## スレッディングモデル

| スレッド                         | 用途                                      | 備考                                                      |
| -------------------------------- | ----------------------------------------- | --------------------------------------------------------- |
| UIスレッド (STA)                 | WinFormsメッセージループ、全UI操作        | `Application.Run(ApplicationHostForm)`                    |
| コマンド実行スレッド (STA)       | 起動要求の生成とShell実行                 | `ShellLaunchService.Start`                                |
| ディレクトリ展開スレッド (STA)   | 親フォルダーの起動要求の生成とShell実行   | `ShellLaunchService.OpenDirectory`                        |
| アイコン読込スレッド (STA)       | `AsyncIconLoader`による非同期アイコン取得 | 用途別STAワーカー + リトライ（最大2回）                   |
| 環境変数置換スレッド             | 文字列の存在確認・置換値の計算            | `ApplicationHostForm.RequestEnvironmentReplacement`で生成 |
| スケジューラー実行スレッド (STA) | `SchedulerTaskRunner.ExecuteItemTasks`    | `StaThreadRunner`                                         |
| フックスレッド (STA)             | キーボード/マウスフックの登録・受信・解除 | `HookManager`が専用に作る。フォーム操作はUIスレッドへ配送 |

スケジューラーの予定実行は`SchedulerRunCoordinator`経由で開始し、同じアイテムの実行スレッドは同時に1本までとする。
タスク列の完了通知は`UiThreadDispatcher.SafeBeginInvoke`でUIスレッドへ配送して実行状態を解放し、配送できなければ`Release`で解放する。

環境変数の置換は、起動・再読込・環境変更・設定反映から`RequestEnvironmentReplacement`へ集約する。
UIスレッドで文字列のスナップショットを取得し、背景スレッドでは存在確認と置換値の計算だけを行う。
結果はUIへ戻し、共有コレクションへの所属と元の値の一致を確認してから適用する。

## STAスレッド制約

Shell API（`ShellExecuteEx`・`SHGetFileInfo`等）はCOMのSTA（Single-Threaded Apartment）を前提とするため、
専用STAスレッド経由で呼ぶ。
`Task.Run`（ThreadPool/MTA）からの呼び出しは禁止する。
`ConfigureAwait(false)`を付けた`await`の後もThreadPoolで続くことがあるため、そこからShell APIを呼ばない。
新規`Thread`を生成する場合は、生成直後に`SetApartmentState(ApartmentState.STA)`を呼ぶ。
コマンド実行・ディレクトリ展開・アイコン読込・スケジューラータスク実行はすべて専用STAスレッドで動かす。
起動要求は`LaunchRequestBuilder`で作成し、`ShellLaunchService`から`ProcessLauncher`へ渡す。
スケジューラーは専用STA上の`ExecuteOnSta`で起動処理の完了を待ち、次のタスクへ進む。
表示範囲が限定される用途に限り「Shell APIのUIスレッド同期呼び出し例外」節でUIスレッド同期呼び出しを許容する。

## Shell APIのUIスレッド同期呼び出し例外

前節「STAスレッド制約」の例外として、Shellコンテキストメニュー呼び出しに限り、
UIスレッド上での同期呼び出しを許容する。
対象は`ShellContextMenuInvoker`である。
UIスレッドはSTAアパートメントのためShell APIを呼び出せる。
本例外の適用範囲は単一メニュー1回の表示処理に限定し、それ以外は専用STAスレッド経由とする。
`AsyncIconLoader`が担うグリッド全体・フォルダポップアップメニューのアイコン取得は
引き続き専用STAワーカー経由で行う。

## UIスレッドでの待機

画面の応答停止とデッドロックを防ぐため、UIスレッドではほかのスレッドや非同期処理の完了を同期で待たない（`Wait`・`.Result`・`GetAwaiter().GetResult()`・`WaitOne`・`Thread.Join`など）。
完了後の処理は`await`か`SafeBeginInvoke`で受け取る。
相手がUIスレッドを待たずに短時間で終わる、設定ファイルの排他と`HookManager`のフックの登録・解除だけを例外とする。

## UIスレッドBeginInvoke内例外の回送

`Control.BeginInvoke`でUIスレッドへポストした`MethodInvoker`内で発生した例外は、
`Application.ThreadException`まで届かない場合がある（.NET/OSバージョン依存）。
ポスト先の`MethodInvoker`内では`catch (Exception)`を必ず設けて
`ErrorReporter.Instance.OnException(ex)`へ回送する。
共通処理は`Launcher.UI.UiThreadDispatcher.SafeBeginInvoke`にまとめ、
既存の呼び出しを含め、UIへの非同期配送は`SafeBeginInvoke`を使う。
直接の`Control.BeginInvoke`は同ヘルパー内部だけで使う。
予定のメッセージ表示タスクはダイアログが閉じるまで待つ契約のため、同期の`Control.Invoke`を使う。
`SafeBeginInvoke`は`Control.IsHandleCreated`・`Control.IsDisposed`をガードする。
破棄済み・ハンドル未作成の場合は`action`を実行しない。
`SafeBeginInvoke`は第3引数`onSkipped`（`Action?`型、既定値null）を受け取る。
`onSkipped`が指定されている場合、ガード発火時に同期呼び出しする。
リソース解放を伴う`action`を渡す場合はガード時に安全に実行できる解放処理を`onSkipped`へ登録する。
`ContextMenuStrip.Closed`イベント配下での`menu.Dispose()`のように同期実行が不適切な処理は`onSkipped`から除外する。
`onSkipped`は配送時の`InvalidOperationException`と、配送後・実行前のハンドル破棄でも呼び出される。
処理の実行と`onSkipped`の呼び出しは、合わせて1回だけ行う。
`onSkipped`未指定時は何もしない。
フック内のハンドル取得失敗を報告するときは、ホストのハンドルに依存しない
`SafeBeginInvoke(WindowsFormsSynchronizationContext, Control, Action)`を使う。
UIスレッドでControl作成後の同期コンテキストを保持し、WinFormsの配送用HWNDへポストする。
このオーバーロードはフォームのハンドル有無を条件にせず、破棄後と終了開始後は報告処理を実行しない。
UIスレッド終了時の配送失敗はログへ残し、フック内で同期の報告画面を表示しない。
アイコン受信には`IconReceiver.Receive`を使う。
同処理が配送前後の世代確認、ハンドルの確認、受信した`Icon`の解放を担う。
適用側は必要な画像をコピーし、受け取った`Icon`を保持しない。

## アイコンローダーの並行度

`AsyncIconLoader`のワーカー数は用途別に固定値を指定する。
`SHGetFileInfo`は高並行度で不安定になるため、`Environment.ProcessorCount`等の動的値は使わない。
`ButtonLauncherForm`のグリッド、`CommandLauncherForm`の一覧、`CommandManagementForm`の管理一覧は各8本固定とする。
`CommandLauncherForm`のワーカー優先度は`BelowNormal`とする。
フォルダポップアップメニュー用にメニューごとに生成するインスタンスは4本とする。
`ButtonLauncherForm.Handle`の作成は`iconLoader.Load`より前に行う。
Handle未作成時に`IconLoaded`が届くと、`BeginInvoke`が失敗してアイコンが破棄される。
完了時の再描画は`btn.Parent?.Invalidate(true)`を使う。
`btn.Invalidate()`では非選択タブのボタンが再描画されない。
リトライ上限は2回とする。
