using Launcher.Core;

namespace Launcher.UI;

public partial class SchedulerConfigForm : Form
{
    SchedulerData data;
    readonly Action<string, string>? showBalloonTip;
    readonly Action<string, string>? showMessageBox;

    public SchedulerData Value => data;

    public SchedulerConfigForm(
        SchedulerData original,
        Action<string, string>? showBalloonTip = null,
        Action<string, string>? showMessageBox = null)
    {
        InitializeComponent();
        this.showBalloonTip = showBalloonTip;
        this.showMessageBox = showMessageBox;
        data = new SchedulerData
        {
            Items = original.Items.Select(i => i.Clone()).ToList(),
        };
        FormsHelper.SetArray(listBoxItems, data.Items);
    }

    private void buttonOk_Click(object? sender, EventArgs e)
    {
        data.Items = FormsHelper.GetArray<SchedulerItem>(listBoxItems);
    }

    private void buttonAdd_Click(object? sender, EventArgs e)
    {
        var item = new SchedulerItem { Id = SchedulerItem.NewId(), Name = "新規アイテム" };
        using var form = new SchedulerItemForm(item, "登録", showBalloonTip, showMessageBox);
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            FormsHelper.Insert(listBoxItems, item);
        }
    }

    private void buttonClone_Click(object? sender, EventArgs e)
    {
        if (listBoxItems.SelectedItem is SchedulerItem selected)
        {
            if (!ConfirmDialog.Show(this, $"「{selected.Name}」を複製しますか？", Text,
                "複製", MessageBoxIcon.Question)) return;
            FormsHelper.Insert(listBoxItems, selected.CloneAsNew());
        }
    }

    private void buttonEdit_Click(object? sender, EventArgs e)
    {
        EditSelectedItem();
    }

    private void buttonUp_Click(object? sender, EventArgs e)
    {
        FormsHelper.UpSelected(listBoxItems);
    }

    private void buttonDown_Click(object? sender, EventArgs e)
    {
        FormsHelper.DownSelected(listBoxItems);
    }

    private void buttonDelete_Click(object? sender, EventArgs e)
    {
        if (listBoxItems.SelectedItem is SchedulerItem selected)
        {
            if (!ConfirmDialog.Show(this, $"「{selected.Name}」を削除しますか？", Text,
                "削除", MessageBoxIcon.Warning)) return;
        }
        FormsHelper.RemoveSelected(listBoxItems);
    }

    private void listBoxItems_DoubleClick(object? sender, EventArgs e)
    {
        EditSelectedItem();
    }

    private void EditSelectedItem()
    {
        if (listBoxItems.SelectedItem is SchedulerItem selected)
        {
            using var form = new SchedulerItemForm(selected, "変更", showBalloonTip, showMessageBox);
            if (form.ShowDialogOver(this) == DialogResult.OK)
            {
                int index = listBoxItems.SelectedIndex;
                listBoxItems.Items[index] = selected;
            }
        }
    }
}
