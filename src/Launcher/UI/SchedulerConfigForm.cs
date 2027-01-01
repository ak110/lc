using Launcher.Core;

namespace Launcher.UI;

public partial class SchedulerConfigForm : Form
{
    const string NewItem = "新規のアイテム";

    SchedulerData data;
    readonly DraftNode draft;
    readonly SchedulerList<SchedulerItem> items;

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
        items = new(this, listBoxItems, draft, NewItem,
            item => item.Id, item => item.CloneAsNew(), item => $"「{item.Name}」",
            (item, text, child) => new SchedulerItemForm(item, text, child, showBalloonTip, showMessageBox));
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
        items.Add(new SchedulerItem { Id = SchedulerItem.NewId(), Name = "新規アイテム" },
            item => draft.Move(NewItem, item.Id));
    }

    private void buttonClone_Click(object? sender, EventArgs e) => items.CloneSelected();

    private void buttonEdit_Click(object? sender, EventArgs e) => items.EditSelected();

    private void listBoxItems_DoubleClick(object? sender, EventArgs e) => items.EditSelected();

    private void buttonDelete_Click(object? sender, EventArgs e) => items.DeleteSelected();

    private void buttonUp_Click(object? sender, EventArgs e)
    {
        FormsHelper.UpSelected(listBoxItems);
    }

    private void buttonDown_Click(object? sender, EventArgs e)
    {
        FormsHelper.DownSelected(listBoxItems);
    }
}
