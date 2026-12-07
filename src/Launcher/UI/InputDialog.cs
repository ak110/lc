namespace Launcher.UI;

public sealed class InputDialog : Form
{
    readonly TextBox input;

    public InputDialog(string prompt, string title, string value, string acceptText)
    {
        Text = title;
        ClientSize = new Size(300, 100);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        var label = new Label { Text = prompt, Left = 8, Top = 8, Width = 280 };
        input = new TextBox { Text = value, Left = 8, Top = 32, Width = 280, TabIndex = 1 };
        var ok = new Button { Text = acceptText, DialogResult = DialogResult.OK, Left = 120, Top = 64, Width = 75, TabIndex = 2 };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Left = 200, Top = 64, Width = 75, TabIndex = 3 };
        Controls.Add(label);
        Controls.Add(input);
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
        ActiveControl = input;
    }

    public static string? Prompt(IWin32Window owner, string prompt, string title, string value, string acceptText)
    {
        using var dialog = new InputDialog(prompt, title, value, acceptText);
        return dialog.ShowDialogOver(owner) == DialogResult.OK ? dialog.input.Text : null;
    }
}
