using Launcher.Core;
using Launcher.Win32;

namespace Launcher.UI;

public partial class CommandManagementForm : Form
{
    readonly ApplicationHostForm owner;
    readonly AsyncIconLoader iconLoader;
    readonly Dictionary<string, int> iconIndices = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> requestedIcons = new(StringComparer.OrdinalIgnoreCase);
    ImageList? imageList;

    public CommandManagementForm(ApplicationHostForm owner, AsyncIconLoader? iconLoader = null)
    {
        InitializeComponent();
        this.owner = owner;
        this.iconLoader = iconLoader ?? new AsyncIconLoader();
        owner.CommandsChanged += Owner_CommandsChanged;

        int iconSize = LogicalToDeviceUnits(16);
        imageList = new ImageList
        {
            ImageSize = new Size(iconSize, iconSize),
            ColorDepth = ColorDepth.Depth32Bit,
        };
        columnName.Width = LogicalToDeviceUnits(columnName.Width);
        columnFileName.Width = LogicalToDeviceUnits(columnFileName.Width);
        columnParam.Width = LogicalToDeviceUnits(columnParam.Width);
        columnWorkDir.Width = LogicalToDeviceUnits(columnWorkDir.Width);
        listView1.SmallImageList = imageList;
        this.iconLoader.IconLoaded += IconLoader_IconLoaded;

        _ = Handle;
        LoadCommands();
    }

    private void LoadCommands()
    {
        listView1.BeginUpdate();
        listView1.Items.Clear();

        foreach (var cmd in owner.CommandList.Commands)
        {
            var item = new ListViewItem(cmd.Name ?? "")
            {
                Tag = cmd,
            };
            item.SubItems.Add(cmd.FileName ?? "");
            item.SubItems.Add(cmd.Param ?? "");
            item.SubItems.Add(cmd.WorkDir ?? "");
            if (!string.IsNullOrEmpty(cmd.FileName))
            {
                if (iconIndices.TryGetValue(cmd.FileName, out int iconIndex))
                {
                    item.ImageIndex = iconIndex;
                }
                else if (requestedIcons.Add(cmd.FileName))
                {
                    iconLoader.Load(cmd.FileName, true, cmd.FileName, LogicalToDeviceUnits(16));
                }
            }
            listView1.Items.Add(item);
        }
        listView1.EndUpdate();
        UpdateButtonState();
    }

    private void Owner_CommandsChanged(object? sender, EventArgs e) => LoadCommands();

    private void IconLoader_IconLoaded(object? sender, IconLoadedEventArgs e)
    {
        IconReceiver.Receive(this, iconLoader, e, icon =>
        {
            string fileName = (string)e.Arg!;
            if (!iconIndices.TryGetValue(fileName, out int index))
            {
                index = imageList!.Images.Count;
                imageList.Images.Add(icon);
                iconIndices[fileName] = index;
            }
            foreach (ListViewItem item in listView1.Items)
            {
                if (item.Tag is Command cmd
                    && string.Equals(cmd.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    item.ImageIndex = index;
                }
            }
        }, () => requestedIcons.Remove((string)e.Arg!));
    }

    private void UpdateButtonState()
    {
        int count = listView1.SelectedIndices.Count;
        buttonEdit.Enabled = count == 1;
        buttonDelete.Enabled = count > 0;
    }

    private void listView1_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateButtonState();
    }

    private void listView1_DoubleClick(object? sender, EventArgs e)
    {
        if (listView1.SelectedItems.Count == 1)
        {
            EditSelectedCommand();
        }
    }

    private void buttonEdit_Click(object? sender, EventArgs e)
    {
        EditSelectedCommand();
    }

    private void EditSelectedCommand()
    {
        if (listView1.SelectedItems.Count != 1) return;

        var item = listView1.SelectedItems[0];
        var cmd = (Command)item.Tag!;

        using var form = new EditCommandForm(cmd, "保存", owner.Drafts.Child(cmd));
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            owner.SaveEditedCommand(cmd);
        }
    }

    private void buttonDelete_Click(object? sender, EventArgs e)
    {
        int count = listView1.SelectedItems.Count;
        if (count <= 0) return;

        string target = count == 1
            ? $"「{listView1.SelectedItems[0].Text}」"
            : $"{count}件のコマンド";

        if (!ConfirmDialog.ShowDelete(this, target))
        {
            return;
        }

        List<Command> toRemove = [];
        foreach (ListViewItem item in listView1.SelectedItems)
        {
            toRemove.Add((Command)item.Tag!);
        }
        owner.DeleteCommands(toRemove);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            owner.CommandsChanged -= Owner_CommandsChanged;
            iconLoader.Dispose();
            components?.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            // リストビューがSmallImageListとして参照するため、
            // base.Disposeが子の破棄を終えた後に解放する。
            imageList?.Dispose();
        }
    }
}
