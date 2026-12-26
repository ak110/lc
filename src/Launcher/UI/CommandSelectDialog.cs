using Launcher.Core;

namespace Launcher.UI;

internal sealed class CommandSelectDialog : Form
{
    public Command? SelectedCommand { get; private set; }

    public CommandSelectDialog(CommandList commandList)
    {
        Text = "コマンドの選択";
        ClientSize = new Size(600, 350);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        var listView = new ListView
        {
            AccessibleName = "コマンド一覧",
            Dock = DockStyle.Top,
            Height = 300,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
        };
        listView.Columns.Add("名前", 150);
        listView.Columns.Add("ファイル名", 420);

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

        var ok = new Button
        {
            Text = "割り当て",
            Enabled = false,
            Location = new Point(ClientSize.Width - 170, 315),
            Width = 75,
        };
        listView.SelectedIndexChanged += (_, _) => ok.Enabled = listView.SelectedItems.Count == 1;
        listView.DoubleClick += (_, _) => ok.PerformClick();
        ok.Click += (_, _) =>
        {
            SelectedCommand = (Command)listView.SelectedItems[0].Tag!;
            DialogResult = DialogResult.OK;
        };
        var cancel = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            Location = new Point(ClientSize.Width - 90, 315),
            Width = 75,
        };

        Controls.Add(listView);
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
