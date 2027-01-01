using System.ComponentModel;

namespace Launcher.UI;

[DefaultProperty(nameof(StringItems))]
public partial class RadioButtonList : UserControl
{
    object lockObject = new();
    int selectedIndex;
    List<RadioButton> items = [];
    int columnCount = 1;

    [DefaultValue(1)]
    public int ColumnCount
    {
        get => columnCount;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            columnCount = value;
            UpdateLayout();
        }
    }

    public RadioButtonList()
    {
        InitializeComponent();
    }

    void radioButton_CheckedChanged(object? sender, EventArgs e)
    {
        RadioButton r = (RadioButton)sender!;
        if (r.Checked)
        {
            selectedIndex = items.IndexOf(r);
        }
    }

    [DefaultValue(0)]
    public int SelectedIndex
    {
        get { return selectedIndex; }
        set
        {
            lock (lockObject)
            {
                if (selectedIndex != value)
                {
                    if (value == -1)
                    {
                        items[selectedIndex].Checked = false;
                    }
                    else
                    {
                        items[value].Checked = true;
                    }
                }
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] StringItems
    {
        get => items.Select(button => button.Text).ToArray();
        set
        {
            lock (lockObject)
            {
                foreach (var button in items) button.Dispose();
                items.Clear();
                foreach (var text in value)
                {
                    ArgumentNullException.ThrowIfNull(text);
                    var button = new RadioButton
                    {
                        Text = text,
                        Checked = items.Count == selectedIndex,
                        AutoSize = true,
                        UseVisualStyleBackColor = true,
                        TabStop = true,
                    };
                    button.CheckedChanged += radioButton_CheckedChanged;
                    items.Add(button);
                }
                UpdateLayout();
            }
        }
    }

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified & ~BoundsSpecified.Size);
        UpdateLayout();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        UpdateLayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        UpdateLayout();
    }

    void UpdateLayout()
    {
        lock (lockObject)
        {
            SuspendLayout();
            Controls.Clear();
            foreach (var r in items)
            {
                Controls.Add(r);
            }
            int gap = LogicalToDeviceUnits(4);
            int minSize = LogicalToDeviceUnits(8);
            int[] widths = new int[columnCount];
            int rowHeight = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var r = items[i];
                widths[i % columnCount] = Math.Max(widths[i % columnCount], r.PreferredSize.Width);
                rowHeight = Math.Max(rowHeight, r.PreferredSize.Height);
            }
            int x = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (i % columnCount == 0) x = 0;
                var r = items[i];
                r.TabIndex = i;
                r.Location = new Point(x, i / columnCount * rowHeight);
                x += widths[i % columnCount] + gap;
            }
            ClientSize = new Size(Math.Max(minSize, widths.Sum() + (columnCount - 1) * gap),
                Math.Max(minSize, (items.Count + columnCount - 1) / columnCount * rowHeight));
            ResumeLayout(true);
        }
    }
}
