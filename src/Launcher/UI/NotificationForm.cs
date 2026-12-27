using System.Media;
using Launcher.Infrastructure;
using Launcher.Win32;

namespace Launcher.UI;

public partial class NotificationForm : Form
{
    public NotificationForm(string title, string message)
    {
        InitializeComponent();

        Text = title;
        labelMessage.Text = message;
        ApplyLayout();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (labelMessage is not null && buttonOk is not null) ApplyLayout();
    }

    void ApplyLayout()
    {
        int unit = Font.Height;
        int maxTextWidth = Math.Max(LogicalToDeviceUnits(480), unit * 32);
        int sideMargin = Math.Max(LogicalToDeviceUnits(16), unit);
        int bottomMargin = Math.Max(LogicalToDeviceUnits(12), unit * 3 / 4);
        int minWidth = Math.Max(LogicalToDeviceUnits(280), unit * 18);
        int verticalPadding = sideMargin + bottomMargin * 2;

        labelMessage.Location = new Point(sideMargin, sideMargin);
        labelMessage.MaximumSize = new Size(maxTextWidth, 0);
        var labelSize = labelMessage.GetPreferredSize(new Size(maxTextWidth, 0));
        labelMessage.Size = labelSize;

        int clientWidth = Math.Max(labelSize.Width + sideMargin * 2, minWidth);
        int clientHeight = labelSize.Height + buttonOk.Height + verticalPadding;
        ClientSize = new Size(clientWidth, clientHeight);
        buttonOk.Location = new Point(
            clientWidth - buttonOk.Width - sideMargin,
            clientHeight - buttonOk.Height - bottomMargin);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        WindowHelper.ActivateForce(this);
        SystemSounds.Asterisk.Play();
        DiagnosticLog.Info("Notification.Show", "");
    }
}
