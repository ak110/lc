using System.ComponentModel;
using Launcher.Core;

namespace Launcher.UI;

public sealed class LaunchOptionsControl : UserControl
{
    readonly GroupBox showGroup;
    readonly GroupBox priorityGroup;
    readonly RadioButtonList windowStyles;
    readonly RadioButtonList priorities;

    public LaunchOptionsControl()
    {
        SuspendLayout();
        AccessibleName = "起動時の表示と優先度";
        // 子要素の寸法は実フォントからFitGroupsToContentsで決めるため、親の自動拡大による二重拡大を防ぐ。 pyfltr: allow-comment
        AutoScaleMode = AutoScaleMode.None;
        showGroup = new GroupBox { Text = "表示(&S)", Location = Point.Empty };
        priorityGroup = new GroupBox { Text = "優先度(&P)", TabIndex = 1 };
        windowStyles = new RadioButtonList
        {
            Name = "windowStyles",
            ColumnCount = 3,
            StringItems = ["通常", "最小化", "最大化", "非ｱｸﾃｨﾌﾞ", "最小化非ｱｸﾃｨﾌﾞ", "非表示"],
        };
        priorities = new RadioButtonList
        {
            Name = "priorities",
            ColumnCount = 3,
            StringItems = ["最高", "高", "通常以上", "通常", "通常以下", "低"],
        };
        showGroup.Controls.Add(windowStyles);
        priorityGroup.Controls.Add(priorities);
        Controls.Add(showGroup);
        Controls.Add(priorityGroup);
        ResumeLayout(false);
        FitGroupsToContents();
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified & ~BoundsSpecified.Size);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (showGroup is not null) FitGroupsToContents();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (showGroup is not null) FitGroupsToContents();
    }

    void FitGroupsToContents()
    {
        int pad = Math.Max(4, Font.Height / 3);
        int innerLeft = pad * 2;
        int innerTop = Font.Height + pad;
        windowStyles.Location = new Point(innerLeft, innerTop);
        priorities.Location = new Point(innerLeft, innerTop);

        int groupWidth = Math.Max(windowStyles.Right, priorities.Right) + pad;
        int showHeight = windowStyles.Bottom + pad;
        int priorityHeight = priorities.Bottom + pad;

        showGroup.Bounds = new Rectangle(0, 0, groupWidth, showHeight);
        priorityGroup.Bounds = new Rectangle(0, showGroup.Bottom + pad, groupWidth, priorityHeight);

        Size targetSize = new(groupWidth, priorityGroup.Bottom);
        if (Size != targetSize) Size = targetSize;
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
