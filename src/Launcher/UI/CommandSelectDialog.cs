using Launcher.Core;

namespace Launcher.UI;

internal sealed class CommandSelectDialog : Form
{
    readonly TableLayoutPanel layout;
    readonly ListView listView;
    readonly ColumnHeader nameColumn;
    readonly ColumnHeader fileColumn;
    readonly Button ok;
    readonly Button cancel;

    public Command? SelectedCommand { get; private set; }

    public CommandSelectDialog(CommandList commandList)
    {
        SuspendLayout();
        Text = "コマンドの選択";
        // 寸法はLogicalToDeviceUnitsと実フォントで決めるため、自動拡大による二重拡大を防ぐ。 pyfltr: allow-comment
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = LogicalToDeviceUnits(new Size(600, 350));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        listView = new ListView
        {
            AccessibleName = "コマンド一覧",
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            TabIndex = 0,
        };
        nameColumn = listView.Columns.Add("名前", LogicalToDeviceUnits(150));
        fileColumn = listView.Columns.Add("ファイル名", LogicalToDeviceUnits(420));
        listView.ClientSizeChanged += (_, _) => FitColumns();

        foreach (var cmd in commandList.Commands)
        {
            var item = new ListViewItem(cmd.Name ?? "") { Tag = cmd };
            string path = cmd.FileName ?? "";
            string file = Path.GetFileName(path);
            item.SubItems.Add(file.Length > 0 && path.Contains('\\')
                ? $"{file}（{path[..^file.Length]}）"
                : path);
            listView.Items.Add(item);
        }

        ok = new Button
        {
            Text = "割り当て",
            Enabled = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            TabIndex = 1,
        };
        listView.SelectedIndexChanged += (_, _) => ok.Enabled = listView.SelectedItems.Count == 1;
        listView.DoubleClick += (_, _) => ok.PerformClick();
        ok.Click += (_, _) =>
        {
            SelectedCommand = (Command)listView.SelectedItems[0].Tag!;
            DialogResult = DialogResult.OK;
        };
        cancel = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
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
        buttons.Controls.Add(ok, 1, 0);
        buttons.Controls.Add(cancel, 2, 0);

        layout.Controls.Add(listView, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        Controls.Add(layout);

        AcceptButton = ok;
        CancelButton = cancel;
        ApplyLayoutMetrics();
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (layout is not null) ApplyLayoutMetrics();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FitColumns();
    }

    void FitColumns()
    {
        int remaining = listView.ClientSize.Width - nameColumn.Width;
        if (remaining > 0) fileColumn.Width = remaining;
    }

    void ApplyLayoutMetrics()
    {
        int unit = Font.Height;
        int margin = Math.Max(LogicalToDeviceUnits(8), unit * 2 / 3);
        int gap = Math.Max(LogicalToDeviceUnits(4), unit / 2);
        int buttonMinWidth = Math.Max(LogicalToDeviceUnits(88), unit * 5);
        int buttonMinHeight = Math.Max(LogicalToDeviceUnits(25), unit * 3 / 2);

        layout.Padding = new Padding(margin);
        listView.Margin = new Padding(0, 0, 0, margin);
        ok.MinimumSize = new Size(buttonMinWidth, buttonMinHeight);
        ok.Margin = new Padding(0, 0, gap, 0);
        cancel.MinimumSize = new Size(buttonMinWidth, buttonMinHeight);
        cancel.Margin = Padding.Empty;
    }
}
