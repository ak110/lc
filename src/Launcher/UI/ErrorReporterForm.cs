namespace Launcher.UI;

public partial class ErrorReporterForm : Form
{
    Exception exception;
    bool detailsShown = true;

    public ErrorReporterForm(Exception e)
    {
        InitializeComponent();
        this.ScaleWithInitialFont();

        this.exception = e;
        label1.Text = e.Message;
        textBox2.Text = ErrorReporter.GetDetailMessage(exception);
        AddGuidance();

        button4_Click(this, EventArgs.Empty);
    }

    void AddGuidance()
    {
        var guidance = new Label
        {
            Name = "guidanceLabel",
            AutoSize = true,
            MaximumSize = new Size(ClientSize.Width - label1.Left * 2, 0),
            Location = new Point(label1.Left, button4.Bottom + 8),
            Text = ErrorReporter.ContinueGuidance + "\r\n" + ErrorReporter.ReportGuidance,
            UseMnemonic = false,
        };
        Controls.Add(guidance);
        Load += (_, _) =>
        {
            label1.AutoSize = false;
            label1.Size = new Size(guidance.Width, button4.Top - label1.Top);
            textBox2.ScrollBars = ScrollBars.Both;
            int shift = guidance.Bottom + LogicalToDeviceUnits(FormsHelper.DialogMargin) - textBox2.Top;
            textBox2.Top += shift;
            ClientSize += new Size(0, shift);
        };
    }

    private void button4_Click(object? sender, EventArgs e)
    {
        detailsShown = !detailsShown;
        button4.Text = detailsShown ? "<< 詳細(&D)" : ">> 詳細(&D)";
        textBox2.Visible = detailsShown;
        Height += detailsShown ? GetFoldingSize() : -GetFoldingSize();
        if (!IsHandleCreated) return;
        var area = Screen.FromControl(this).WorkingArea;
        Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
    }

    private int GetFoldingSize()
    {
        int gridSize = 8;
        int gap = button1.Left - button2.Right;
        System.Diagnostics.Debug.Assert(gap <= gridSize * 1);
        gap = Math.Min(gap, gridSize * 1);
        return textBox2.Height + gridSize * 3 - gap;
    }
}
