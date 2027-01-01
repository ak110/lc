using Launcher.Core;

namespace Launcher.UI;

public partial class SchedulerItemForm : Form
{
    const string NewSchedule = "新規のスケジュール";
    const string NewTask = "新規のタスク";

    SchedulerItem v;
    readonly SchedulerList<Schedule> schedules;
    readonly SchedulerList<SchedulerTask> tasks;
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
        schedules = new(this, listBoxSchedules, draft, NewSchedule,
            schedule => schedule.EditKey, schedule => schedule.CloneAsNew(), _ => "選択中のスケジュール",
            (schedule, text, child) => new ScheduleEditForm(schedule, text, child));
        tasks = new(this, listBoxTasks, draft, NewTask,
            task => task.EditKey, task => task.CloneAsNew(), _ => "選択中のタスク",
            (task, text, child) => new SchedulerTaskForm(task, text, child));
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

    private void buttonScheduleAdd_Click(object? sender, EventArgs e) => schedules.Add(new Schedule());

    private void buttonScheduleClone_Click(object? sender, EventArgs e) => schedules.CloneSelected();

    private void buttonScheduleEdit_Click(object? sender, EventArgs e) => schedules.EditSelected();

    private void listBoxSchedules_DoubleClick(object? sender, EventArgs e) => schedules.EditSelected();

    private void buttonScheduleDelete_Click(object? sender, EventArgs e) => schedules.DeleteSelected();

    private void buttonTaskAdd_Click(object? sender, EventArgs e) => tasks.Add(new SchedulerTask());

    private void buttonTaskClone_Click(object? sender, EventArgs e) => tasks.CloneSelected();

    private void buttonTaskEdit_Click(object? sender, EventArgs e) => tasks.EditSelected();

    private void listBoxTasks_DoubleClick(object? sender, EventArgs e) => tasks.EditSelected();

    private void buttonTaskDelete_Click(object? sender, EventArgs e) => tasks.DeleteSelected();

    private void buttonTaskUp_Click(object? sender, EventArgs e)
    {
        FormsHelper.UpSelected(listBoxTasks);
    }

    private void buttonTaskDown_Click(object? sender, EventArgs e)
    {
        FormsHelper.DownSelected(listBoxTasks);
    }

    private void buttonTaskTest_Click(object? sender, EventArgs e)
    {
        var item = new SchedulerItem
        {
            Enable = true,
            SleepTimeMs = (int)numSleepTime.Value,
            Tasks = listBoxTasks.Items.Cast<SchedulerTask>().Select(task => task.Clone()).ToList(),
        };
        SchedulerTaskRunner.ExecuteItemTasks(this, item, showBalloonTip, showMessageBox);
    }
}
