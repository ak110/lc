using System.ComponentModel;
using Launcher.Core;

namespace Launcher.UI;

public sealed class LaunchOptionsControl : UserControl
{
    readonly RadioButtonList windowStyles;
    readonly RadioButtonList priorities;

    public LaunchOptionsControl()
    {
        SuspendLayout();
        AccessibleName = "起動時の表示と優先度";
        AutoScaleDimensions = new SizeF(6F, 12F);
        AutoScaleMode = AutoScaleMode.Font;
        Size = new Size(280, 152);
        var showGroup = new GroupBox { Text = "表示(&S)", Location = Point.Empty, Size = new Size(280, 72) };
        var priorityGroup = new GroupBox { Text = "優先度(&P)", Location = new Point(0, 80), Size = new Size(240, 72), TabIndex = 1 };
        windowStyles = new RadioButtonList
        {
            Name = "windowStyles",
            Location = new Point(12, 24),
            ColumnCount = 3,
            StringItems = ["通常", "最小化", "最大化", "非ｱｸﾃｨﾌﾞ", "最小化非ｱｸﾃｨﾌﾞ", "非表示"],
        };
        priorities = new RadioButtonList
        {
            Name = "priorities",
            Location = new Point(12, 24),
            ColumnCount = 3,
            StringItems = ["最高", "高", "通常以上", "通常", "通常以下", "低"],
        };
        showGroup.Controls.Add(windowStyles);
        priorityGroup.Controls.Add(priorities);
        Controls.Add(showGroup);
        Controls.Add(priorityGroup);
        ResumeLayout(false);
        PerformLayout();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WindowStyle WindowStyle
    {
        get => (WindowStyle)windowStyles.SelectedIndex;
        set => windowStyles.SelectedIndex = (int)value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ProcessPriorityLevel Priority
    {
        get => (ProcessPriorityLevel)priorities.SelectedIndex;
        set => priorities.SelectedIndex = (int)value;
    }
}
