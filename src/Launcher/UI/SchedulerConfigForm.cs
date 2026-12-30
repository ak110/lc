using Launcher.Core;

namespace Launcher.UI;

public partial class SchedulerConfigForm : Form
{
    const string NewItem = "新規のアイテム";

    SchedulerData data;
    readonly DraftNode draft;
    readonly Action<string, string>? showBalloonTip;
    readonly Action<string, string>? showMessageBox;

    public SchedulerData Value => data;

    public SchedulerConfigForm(
        SchedulerData original,
        DraftNode draft,
        Action<string, string>? showBalloonTip = null,
        Action<string, string>? showMessageBox = null)
    {
        InitializeComponent();
        this.ScaleWithInitialFont();
        this.SetScheduleFont(listBoxItems);
        this.showBalloonTip = showBalloonTip;
        this.showMessageBox = showMessageBox;
        this.draft = draft;
        data = original;
        DialogDraft.Attach(this, draft, buttonCancel, original,
            value => FormsHelper.SetArray(listBoxItems, value.Items), ReadValue);
    }

    private SchedulerData ReadValue() => new() { Items = FormsHelper.GetArray<SchedulerItem>(listBoxItems) };

    private void buttonOk_Click(object? sender, EventArgs e)
    {
        data = ReadValue();
    }

    private void buttonAdd_Click(object? sender, EventArgs e)
    {
        var item = new SchedulerItem { Id = SchedulerItem.NewId(), Name = "新規アイテム" };
        using var form = new SchedulerItemForm(item, "登録", draft.Child(NewItem), showBalloonTip, showMessageBox);
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            draft.Move(NewItem, item.Id);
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
            if (!ConfirmDialog.ShowDelete(this, $"「{selected.Name}」")) return;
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
            using var form = new SchedulerItemForm(selected, "変更", draft.Child(selected.Id),
                showBalloonTip, showMessageBox);
            if (form.ShowDialogOver(this) == DialogResult.OK)
            {
                int index = listBoxItems.SelectedIndex;
                listBoxItems.Items[index] = selected;
            }
        }
    }
}
