using System.Text.Json;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.UI;
using Launcher.Updater;
using Launcher.Win32;

namespace Launcher;

static class Program
{
    const string ResidentNotReachedNextAction =
        "らんちゃが起動しているか（タスクマネージャーのらんちゃ.exe）を確認し、起動していなければ起動してから同じコマンドを再実行してください。";

    [STAThread]
    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            var message = e.ExceptionObject is Exception ex
                ? $"未処理の例外が発生しました:\n{ex.Message}\n\n{ex.StackTrace}"
                : $"未処理の例外が発生しました:\n{e.ExceptionObject}";
            const string logNextAction = "画面の案内に従い、らんちゃを起動し直す";
            if (e.ExceptionObject is Exception exForLog)
            {
                DiagnosticLog.Error("App.HandleException", exForLog, logNextAction);
            }
            else
            {
                DiagnosticLog.Error("App.HandleException", "未処理の例外が発生しました", logNextAction);
            }
            MessageBox.Show(message + "\n\nらんちゃは終了します。もう一度起動してください。\n" + ErrorReporter.ReportGuidance,
                "致命的なエラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        // 引数で開く登録の画面もConfirmDialogを使うため、画面を作る前に有効にする。 pyfltr: allow-comment
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (UpdatePerformer.TryHandleCommandLine(args, out int updateExitCode)) return updateExitCode;

        DiagnosticLog.Info("App.Start",
            $"pid={Environment.ProcessId} version={Application.ProductVersion}");

        using var app = new AppBase.Initializer();

        // WinExe でもコマンドプロンプトから実行した際に結果を表示するため、親コンソールへアタッチする。
        if (args.Length > 0)
            NativeMethods.AttachConsole(NativeMethods.ATTACH_PARENT_PROCESS);

        bool exit = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "/close")
            {
                ResidentMessages.TryPostMessageToResident(
                    WM.WM_CLOSE, IntPtr.Zero, IntPtr.Zero,
                    "/close",
                    "終了メッセージを送信しました。",
                    "メッセージの送信に失敗しました。",
                    ResidentNotReachedNextAction);
                return 0;
            }
            else if (args[i] == "/restart")
            {
                ResidentMessages.TryPostMessageToResident(
                    ResidentMessages.WM_APPMSG, ResidentMessages.WM_APPMSG_WPARAM, ResidentMessages.WM_APPMSG_RESTART,
                    "/restart",
                    "再起動メッセージを送信しました。",
                    "メッセージの送信に失敗しました。",
                    ResidentNotReachedNextAction);
                return 0;
            }
            else if (args[i].StartsWith(UpdatePerformer.CleanupUpdateArg, StringComparison.Ordinal))
            {
                UpdatePerformer.StartCleanupTemp(args[i][UpdatePerformer.CleanupUpdateArg.Length..]);
            }
            else if (File.Exists(args[i]) || Directory.Exists(args[i]))
            {
                Register(args[i]);
                exit = true;
            }
            else
            {
            }
        }

        if (exit) return 0;

        // 登録の画面だけを開くプロセスが常駐の印を持つと、その間に起動したらんちゃが常駐せずに終わる。 pyfltr: allow-comment
        using var singleInstance = new SingleInstance();
        if (!singleInstance.FirstRun)
        {
            SingleInstance.SetActive(Environment.ProcessPath!);
            return 0;
        }

        UpdatePerformer.StartCleanupStaleTempUpdates();

        using var applicationHostForm = new ApplicationHostForm();
        Application.Run(applicationHostForm);
        return 0;
    }

    static void Register(string argument)
    {
        Command command = CommandFactory.FromFile(argument);
        new ReplaceEnvList(Config.Load().Value.ReplaceEnv).Replace(command);
        string file = Path.GetFullPath(argument);
        var kept = SendToDrafts.Find(file);
        var draft = new DraftNode { Value = kept };
        string? failureMessage = null;
        using var form = new EditCommandForm(command, "登録", draft);
        form.FormClosing += (_, e) =>
        {
            bool canAsk = e.CloseReason is not (CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing);
            if (form.DialogResult == DialogResult.OK)
            {
                if (AddCommand()) return;
                e.Cancel = true;
                // 案内を閉じる前にプロセスが終わっても入力が残るよう、先に書きかけを残す。 pyfltr: allow-comment
                if (SendToDrafts.Keep(file, command)) kept = command.Clone();
                MessageBox.Show(form, failureMessage, AppVersion.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            // 変えていない書きかけは書き直さず、同じファイルを開いた別の画面が残した内容を守る。 pyfltr: allow-comment
            else if (!SameContent(draft.Value, kept))
            {
                if (draft.Value is not Command edited)
                {
                    if (!SendToDrafts.Discard(file) && canAsk) NotifyDiscardFailure(form, "");
                }
                else if (!SendToDrafts.Keep(file, edited) && canAsk)
                {
                    e.Cancel = !ConfirmDialog.Show(form,
                        "らんちゃのフォルダーへ書き込めないため、書きかけを残せません。\r\n閉じると、入力した内容は失われます。",
                        "確認", "閉じる", MessageBoxIcon.Warning, defaultCancel: true);
                }
            }
        };
        if (form.ShowDialog() != DialogResult.OK) return;

        ResidentMessages.TryPostMessageToResident(
            ResidentMessages.WM_APPMSG, ResidentMessages.WM_APPMSG_WPARAM, ResidentMessages.WM_APPMSG_RELOAD,
            "コマンド登録",
            "リロードメッセージを送信しました。",
            "リロードメッセージの送信に失敗しました。",
            "コマンドは保存済みです。常駐中のらんちゃへ反映するには、らんちゃ.exe /restart を実行して再起動してください。"
                + "らんちゃが起動していない場合は、次の起動時に反映されます。");
        // 常駐側が登録前の一覧で上書きする時間を延ばさないよう、再読込を先に知らせる。 pyfltr: allow-comment
        if (!SendToDrafts.Discard(file)) NotifyDiscardFailure(null, "コマンドは登録しました。\r\n");

        // 同じ失敗は初回だけ通知されるため、2回目以降は前回の文を使う。 pyfltr: allow-comment
        bool AddCommand() => CommandList.AddAndSave(command,
            failure => failureMessage = failure.Message,
            result => failureMessage =
                $"コマンド一覧({result.Kind})を読み込めないため、コマンドを追加しませんでした。\r\n原因: {result.Error?.Message}\r\n\r\n"
                    + "らんちゃを起動すると、読込失敗の通知からバックアップを使って復元できます。");
    }

    static bool SameContent(object? left, object? right) =>
        JsonSerializer.Serialize(left) == JsonSerializer.Serialize(right);

    static void NotifyDiscardFailure(IWin32Window? owner, string result) => MessageBox.Show(owner,
        result + "前の書きかけは消せませんでした。\r\n"
            + "次に同じファイルを「送る」で開いた時に「前回の書きかけを戻す」が出ても、押さなくてかまいません。",
        AppVersion.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
