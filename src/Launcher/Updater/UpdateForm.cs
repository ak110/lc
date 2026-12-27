using Launcher.Infrastructure;

namespace Launcher.Updater;

public sealed class UpdateForm : Form
{
    private TableLayoutPanel layout = null!;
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
                PathTooLongException => "らんちゃを終了し、" + ManualUpdate,
                _ => RetryGuidance,
            };
            MessageBox.Show(this, $"更新に失敗しました: {ex.Message}\r\n\r\nインストール済みのアプリは変更していません。\r\n{guidance}", "エラー",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.Cancel;
            return;
        }

        // 起動した新しい実行ファイルはこのプロセスの終了を待って更新するため、ここからは失敗しても必ず終了する。 pyfltr: allow-comment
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
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;

        layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        labelMessage = new Label
        {
            AutoSize = true,
            TabIndex = 0,
        };

        buttonUpdate = new Button
        {
            Text = "更新する",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            TabIndex = 1,
        };
        buttonUpdate.Click += buttonUpdate_Click;

        buttonLater = new Button
        {
            Text = "後で",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            DialogResult = DialogResult.Cancel,
            TabIndex = 2,
        };

        var buttons = new TableLayoutPanel
        {
            ColumnCount = 3,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        buttons.Controls.Add(buttonUpdate, 1, 0);
        buttons.Controls.Add(buttonLater, 2, 0);

        layout.Controls.Add(labelMessage, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        Controls.Add(layout);

        AcceptButton = buttonUpdate;
        CancelButton = buttonLater;

        ApplyLayoutMetrics();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (layout is not null) ApplyLayoutMetrics();
    }

    private void ApplyLayoutMetrics()
    {
        int unit = Font.Height;
        int margin = unit;
        int gap = Math.Max(4, unit / 2);
        int contentWidth = unit * 26;
        int buttonHeight = unit * 2;

        layout.Padding = new Padding(margin);
        labelMessage.Margin = new Padding(0, 0, 0, margin);
        labelMessage.MinimumSize = new Size(contentWidth, unit * 4);
        labelMessage.MaximumSize = new Size(contentWidth, 0);
        buttonUpdate.MinimumSize = new Size(unit * 8, buttonHeight);
        buttonUpdate.Margin = new Padding(0, 0, gap, 0);
        buttonLater.MinimumSize = new Size(unit * 6, buttonHeight);
        buttonLater.Margin = Padding.Empty;
    }
}
