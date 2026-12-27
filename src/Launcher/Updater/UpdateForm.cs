using Launcher.Infrastructure;

namespace Launcher.Updater;

public sealed class UpdateForm : Form
{
    private Label labelMessage = null!;
    private Button buttonUpdate = null!;
    private Button buttonLater = null!;

    private readonly GitHubRelease _release;
    private readonly Action prepareShutdown;
    private readonly Func<GitHubRelease, IProgress<string>, Task> startUpdate;
    private readonly Action exit;

    public UpdateForm(GitHubRelease release, Action prepareShutdown,
        Func<GitHubRelease, IProgress<string>, Task>? startUpdate = null, Action? exit = null)
    {
        this.startUpdate = startUpdate ?? ((target, progress) => UpdatePerformer.PerformUpdateAsync(target, progress));
        // Application.Exit()はモーダルダイアログ内から呼ぶとハングする場合があるため、Environment.Exit()を使う。 pyfltr: allow-comment
        this.exit = exit ?? (() => Environment.Exit(0));
        _release = release;
        this.prepareShutdown = prepareShutdown;
        InitializeComponents();
        labelMessage.Text = $"新しいバージョン {release.TagName} が利用可能です。";
    }

    private async void buttonUpdate_Click(object? sender, EventArgs e)
    {
        buttonUpdate.Enabled = false;
        buttonLater.Enabled = false;
        ControlBox = false;

        try
        {
            var progress = new Progress<string>(message =>
            {
                if (!IsDisposed)
                {
                    labelMessage.Text = message;
                }
            });
            await startUpdate(_release, progress);
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            DiagnosticLog.Error("Update", ex, "画面の案内に従う");
            string guidance = ex switch
            {
                AppPathTooLongException => "らんちゃを終了し、フォルダーを移動するか名前を変えて、パスを短くしてください（例：C:\\lc）。そのフォルダーから起動し、タスクトレイの「ネットワーク更新」をやり直してください。",
                PathTooLongException => "らんちゃを終了し、" + ManualUpdate,
                _ => RetryGuidance,
            };
            MessageBox.Show(this, $"更新に失敗しました: {ex.Message}\r\n\r\nインストール済みのアプリは変更していません。\r\n{guidance}", "エラー",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.Cancel;
            return;
        }

        // 起動したバッチはこのプロセスの終了を待って更新するため、ここからは失敗しても必ず終了する。 pyfltr: allow-comment
        try
        {
            prepareShutdown();
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("Update.PrepareShutdown", ex, "対応不要（終了して更新を続けた）");
        }
#pragma warning restore CA1031
        exit();
    }

    internal const string RetryGuidance = "時間をおいてタスクトレイの「ネットワーク更新」をやり直すか、" + ManualUpdate;
    private const string ManualUpdate = "https://github.com/ak110/lc/releases から最新バージョンのZIPをダウンロードして、らんちゃのフォルダーへ上書きで展開してください。";

    private void InitializeComponents()
    {
        Text = "更新通知";
        Size = new System.Drawing.Size(400, 200);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;

        labelMessage = new Label
        {
            Location = new System.Drawing.Point(12, 12),
            Size = new System.Drawing.Size(360, 80),
            AutoSize = false,
        };

        buttonUpdate = new Button
        {
            Text = "更新する",
            Location = new System.Drawing.Point(12, 120),
            Size = new System.Drawing.Size(160, 30),
        };
        buttonUpdate.Click += buttonUpdate_Click;

        buttonLater = new Button
        {
            Text = "後で",
            Location = new System.Drawing.Point(268, 120),
            Size = new System.Drawing.Size(80, 30),
            DialogResult = DialogResult.Cancel,
        };

        Controls.AddRange(new Control[] { labelMessage, buttonUpdate, buttonLater });
        AcceptButton = buttonUpdate;
        CancelButton = buttonLater;
    }
}
