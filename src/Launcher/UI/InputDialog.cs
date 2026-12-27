namespace Launcher.UI;

public sealed class InputDialog : Form
{
    readonly TableLayoutPanel layout;
    readonly Label label;
    readonly TextBox input;
    readonly Button ok;
    readonly Button cancel;

    public InputDialog(string prompt, string title, string value, string acceptText)
    {
        Text = title;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        label = new Label { Text = prompt, AutoSize = true, TabIndex = 0 };
        input = new TextBox { Text = value, Dock = DockStyle.Fill, TabIndex = 1 };
        ok = new Button
        {
            Text = acceptText,
            DialogResult = DialogResult.OK,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            TabIndex = 2,
        };
        cancel = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            UseVisualStyleBackColor = true,
            TabIndex = 3,
        };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(input, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        Controls.Add(layout);

        AcceptButton = ok;
        CancelButton = cancel;
        ActiveControl = input;

        ApplyLayoutMetrics();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (layout is not null) ApplyLayoutMetrics();
    }

    void ApplyLayoutMetrics()
    {
        int unit = Font.Height;
        int margin = unit;
        int gap = Math.Max(4, unit / 2);
        int buttonMinWidth = unit * 6;
        int buttonMinHeight = input.PreferredHeight + gap / 2;

        layout.Padding = new Padding(margin);
        label.Margin = new Padding(0, 0, 0, gap);
        input.Margin = new Padding(0, 0, 0, margin);
        input.MinimumSize = new Size(unit * 22, 0);
        ok.MinimumSize = new Size(buttonMinWidth, buttonMinHeight);
        ok.Margin = new Padding(0, 0, gap, 0);
        cancel.MinimumSize = new Size(buttonMinWidth, buttonMinHeight);
        cancel.Margin = Padding.Empty;
    }

    public static string? Prompt(IWin32Window owner, string prompt, string title, string value, string acceptText)
    {
        using var dialog = new InputDialog(prompt, title, value, acceptText);
        return dialog.ShowDialogOver(owner) == DialogResult.OK ? dialog.input.Text : null;
    }
}
