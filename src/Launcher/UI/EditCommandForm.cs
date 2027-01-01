using Launcher.Core;
using Launcher.Win32;

namespace Launcher.UI;

public partial class EditCommandForm : Form
{
    Command v;

    internal static DialogResult EditRegistered(Form owner, ApplicationHostForm host, Command command)
    {
        using var form = new EditCommandForm(command, "保存", host.Drafts.Child(command));
        var result = form.ShowDialogOver(owner);
        if (result == DialogResult.OK) host.SaveEditedCommand(command);
        return result;
    }

    public EditCommandForm(Command vv, string acceptText, DraftNode draft)
    {
        InitializeComponent();
        this.ScaleWithInitialFont();
        buttonOk.Text = acceptText;

        v = vv;
        DialogDraft.Attach(this, draft, buttonCancel, v.Clone(), ShowValue, () =>
        {
            var value = new Command();
            WriteTo(value);
            return value;
        });
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (launchOptions is null || checkBox1 is null) return;
        int pad = LogicalToDeviceUnits(8);
        int minLeft = launchOptions.Right + pad;
        if (checkBox1.Left < minLeft)
        {
            checkBox1.Left = minLeft;
            int minWidth = checkBox1.Right + pad;
            if (ClientSize.Width < minWidth)
            {
                ClientSize = new Size(minWidth, ClientSize.Height);
            }
        }
    }

    private void ShowValue(Command v)
    {
        textBox1.Text = v.Name;
        textBox2.Text = v.FileName;
        textBox3.Text = v.Param;
        textBox4.Text = v.WorkDir ?? "";
        launchOptions.WindowStyle = v.Show;
        launchOptions.Priority = v.Priority;
        checkBox1.Checked = v.RunAsAdmin;
    }

    private void buttonOk_Click(object? sender, EventArgs e)
    {
        WriteTo(v);
    }

    private void WriteTo(Command v)
    {
        v.Name = textBox1.Text;
        v.FileName = textBox2.Text;
        v.Param = textBox3.Text;
        v.WorkDir = textBox4.Text;
        v.Show = launchOptions.WindowStyle;
        v.Priority = launchOptions.Priority;
        v.RunAsAdmin = checkBox1.Checked;
    }

    private void button1_Click(object? sender, EventArgs e)
    {
        CommandFileBrowser.Browse(this, textBox2, openFileDialog1);
    }

    private void button2_Click(object? sender, EventArgs e)
    {
        string resolved = FileHelper.ResolveCommandPath(textBox4.Text);
        if (Directory.Exists(resolved))
        {
            folderBrowserDialog1.SelectedPath = resolved;
        }
        if (folderBrowserDialog1.ShowDialog(this) == DialogResult.OK)
        {
            textBox4.Text = folderBrowserDialog1.SelectedPath;
        }
    }
}
