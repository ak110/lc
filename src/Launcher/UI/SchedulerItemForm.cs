using Launcher.Core;

namespace Launcher.UI;

public partial class SchedulerItemForm : Form
{
    const string NewSchedule = "新規のスケジュール";
    const string NewTask = "新規のタスク";

    SchedulerItem v;
    readonly DraftNode draft;
    readonly Action<string, string>? showBalloonTip;
    readonly Action<string, string>? showMessageBox;

    public SchedulerItemForm(
        SchedulerItem item,
        string acceptText,
        DraftNode draft,
        Action<string, string>? showBalloonTip = null,
        Action<string, string>? showMessageBox = null,
        Rectangle? workingArea = null)
    {
        InitializeComponent();
        this.ScaleWithInitialFont();
        this.SetScheduleFont(listBoxSchedules, listBoxTasks);
        this.FitToWorkingArea(panelContents, workingArea);
        buttonOk.Text = acceptText;
        v = item;
        this.draft = draft;
        this.showBalloonTip = showBalloonTip;
        this.showMessageBox = showMessageBox;
        DialogDraft.Attach(this, draft, buttonCancel, v, ShowValue, () =>
        {
            var value = new SchedulerItem();
            WriteTo(value);
            return value;
        });
    }

    private void ShowValue(SchedulerItem v)
    {
        checkBoxEnable.Checked = v.Enable;
        textBoxName.Text = v.Name;
        numSleepTime.Value = v.SleepTimeMs;
        FormsHelper.SetArray(listBoxSchedules, v.Schedules);
        FormsHelper.SetArray(listBoxTasks, v.Tasks);
    }

    private void buttonOk_Click(object? sender, EventArgs e)
    {
        WriteTo(v);
    }

    private void WriteTo(SchedulerItem v)
    {
        v.Enable = checkBoxEnable.Checked;
        v.Name = textBoxName.Text;
        v.SleepTimeMs = (int)numSleepTime.Value;
        v.Schedules = FormsHelper.GetArray<Schedule>(listBoxSchedules);
        v.Tasks = FormsHelper.GetArray<SchedulerTask>(listBoxTasks);
    }

    private void buttonScheduleAdd_Click(object? sender, EventArgs e)
    {
        var schedule = new Schedule();
        using var form = new ScheduleEditForm(schedule, "登録", draft.Child(NewSchedule));
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            FormsHelper.Insert(listBoxSchedules, schedule);
        }
    }

    private void buttonScheduleClone_Click(object? sender, EventArgs e)
    {
        if (listBoxSchedules.SelectedItem is Schedule selected)
        {
            if (!ConfirmDialog.Show(this, "選択中のスケジュールを複製しますか？", Text,
                "複製", MessageBoxIcon.Question)) return;
            FormsHelper.Insert(listBoxSchedules, selected.CloneAsNew());
        }
    }

    private void buttonScheduleEdit_Click(object? sender, EventArgs e)
    {
        EditSelectedSchedule();
    }

    private void buttonScheduleDelete_Click(object? sender, EventArgs e)
    {
        if (listBoxSchedules.SelectedItem is not null)
        {
            if (!ConfirmDialog.ShowDelete(this, "選択中のスケジュール")) return;
        }
        FormsHelper.RemoveSelected(listBoxSchedules);
    }

    private void listBoxSchedules_DoubleClick(object? sender, EventArgs e)
    {
        EditSelectedSchedule();
    }

    private void EditSelectedSchedule()
    {
        if (listBoxSchedules.SelectedItem is Schedule selected)
        {
            using var form = new ScheduleEditForm(selected, "変更", draft.Child(selected.EditKey));
            if (form.ShowDialogOver(this) == DialogResult.OK)
            {
                int index = listBoxSchedules.SelectedIndex;
                listBoxSchedules.Items[index] = selected;
            }
        }
    }

    private void buttonTaskAdd_Click(object? sender, EventArgs e)
    {
        var task = new SchedulerTask();
        using var form = new SchedulerTaskForm(task, "登録", draft.Child(NewTask));
        if (form.ShowDialogOver(this) == DialogResult.OK)
        {
            FormsHelper.Insert(listBoxTasks, task);
        }
    }

    private void buttonTaskClone_Click(object? sender, EventArgs e)
    {
        if (listBoxTasks.SelectedItem is SchedulerTask selected)
        {
            if (!ConfirmDialog.Show(this, "選択中のタスクを複製しますか？", Text,
                "複製", MessageBoxIcon.Question)) return;
            FormsHelper.Insert(listBoxTasks, selected.CloneAsNew());
        }
    }

    private void buttonTaskEdit_Click(object? sender, EventArgs e)
    {
        EditSelectedTask();
    }

    private void buttonTaskUp_Click(object? sender, EventArgs e)
    {
        FormsHelper.UpSelected(listBoxTasks);
    }

    private void buttonTaskDown_Click(object? sender, EventArgs e)
    {
        FormsHelper.DownSelected(listBoxTasks);
    }

    private void buttonTaskDelete_Click(object? sender, EventArgs e)
    {
        if (listBoxTasks.SelectedItem is not null)
        {
            if (!ConfirmDialog.ShowDelete(this, "選択中のタスク")) return;
        }
        FormsHelper.RemoveSelected(listBoxTasks);
    }

    private void buttonTaskTest_Click(object? sender, EventArgs e)
    {
        var item = new SchedulerItem
        {
            Enable = true,
            SleepTimeMs = (int)numSleepTime.Value,
            Tasks = FormsHelper.GetArray<SchedulerTask>(listBoxTasks),
        };
        SchedulerTaskRunner.ExecuteItemTasks(this, item, showBalloonTip, showMessageBox);
    }

    private void listBoxTasks_DoubleClick(object? sender, EventArgs e)
    {
        EditSelectedTask();
    }

    private void EditSelectedTask()
    {
        if (listBoxTasks.SelectedItem is SchedulerTask selected)
        {
            using var form = new SchedulerTaskForm(selected, "変更", draft.Child(selected.EditKey));
            if (form.ShowDialogOver(this) == DialogResult.OK)
            {
                int index = listBoxTasks.SelectedIndex;
                listBoxTasks.Items[index] = selected;
            }
        }
    }
}
