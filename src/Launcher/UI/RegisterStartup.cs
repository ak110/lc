using System.ComponentModel;
using Launcher.Infrastructure;
using Launcher.Win32;

namespace Launcher.UI;

[DefaultProperty("BaseName")]
public partial class RegisterStartup : UserControl
{
    string? baseName;
    string? sendToName;

    public RegisterStartup()
    {
        InitializeComponent();
    }

    private void RegisterStartup_Load(object? sender, EventArgs e)
    {
        UpdateButtonValid();
    }

    #region IDEプロパティ

    [DefaultValue(null)]
    [Description("作成するショートカットのファイル名(拡張子を除く)")]
    public string? BaseName
    {
        get { return baseName; }
        set { baseName = value; }
    }

    [DefaultValue(true)]
    [Description("送るへの登録ボタンを使用する")]
    public bool UseSendTo
    {
        get
        {
            return button5.Visible && button6.Visible;
        }
        set
        {
            button5.Visible = value;
            button6.Visible = value;
        }
    }

    [DefaultValue(null)]
    [Description("送るに登録するファイル名(拡張子を除く＋省略可)。デフォルトならBaseNameを使用する。")]
    public string? SendToName
    {
        get { return sendToName; }
        set { sendToName = value; }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ShortcutFolders Folders { get; set; } = new(
        () => Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
        () => Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        () => Environment.GetFolderPath(Environment.SpecialFolder.SendTo));

    #endregion

    private string InnerGetBaseName()
    {
        if (string.IsNullOrEmpty(baseName))
        {
            return Path.GetFileNameWithoutExtension(
                Environment.ProcessPath)!;
        }
        return baseName;
    }

    private void button1_Click(object? sender, EventArgs e)
    {
        CreateShortcut(GetCommonStartupLinkName());
        UpdateButtonValid();
    }

    private void button2_Click(object? sender, EventArgs e)
    {
        File.Delete(GetCommonStartupLinkName());
        UpdateButtonValid();
    }

    private void button3_Click(object? sender, EventArgs e)
    {
        CreateShortcut(GetStartupLinkName());
        UpdateButtonValid();
    }

    private void button4_Click(object? sender, EventArgs e)
    {
        File.Delete(GetStartupLinkName());
        UpdateButtonValid();
    }

    private void button5_Click(object? sender, EventArgs e)
    {
        CreateShortcut(GetSendToName());
        UpdateButtonValid();
    }

    private void button6_Click(object? sender, EventArgs e)
    {
        File.Delete(GetSendToName());
        UpdateButtonValid();
    }

    private static void CreateShortcut(string file)
    {
        using var link = new ShellLink();
        link.TargetPath = Environment.ProcessPath!;
        link.Arguments = "";
        link.Description = "";
        link.Save(file);
    }

    private void UpdateButtonValid()
    {
        int common = -1, user = -1;
        bool commonWritable = false;
        try
        {
            string path = GetCommonStartupLinkName();
            common = File.Exists(path) ? 1 : 0;
        }
        catch (IOException ex)
        {
            DiagnosticLog.Error("Startup.CommonLink", ex, "設定を続けられます。全ユーザーのスタートアップの登録状態を確認してください");
        }
        try
        {
            commonWritable = IsCommonStartupWritable();
        }
        catch (IOException ex)
        {
            DiagnosticLog.Error("Startup.CommonAccess", ex, "設定を続けられます。全ユーザーのスタートアップへの書き込み権限を確認してください");
        }
        try
        {
            string path = GetStartupLinkName();
            user = File.Exists(path) ? 1 : 0;
        }
        catch (IOException ex)
        {
            DiagnosticLog.Error("Startup.UserLink", ex, "設定を続けられます。現在のユーザーのスタートアップの登録状態を確認してください");
        }
        SetEnabled(button1, commonWritable && common == 0 && user <= 0, button2, commonWritable && common == 1);
        SetEnabled(button3, common <= 0 && user == 0, button4, user == 1);
        if (UseSendTo)
        {
            int sendto = -1;
            try
            {
                sendto = File.Exists(GetSendToName()) ? 1 : 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DiagnosticLog.Error("Startup.SendTo", ex, "設定を続けられます。「送る」フォルダーへのアクセス権を確認してください");
            }
            SetEnabled(button5, sendto == 0, button6, sendto == 1);
        }
    }

    // フォーカスのあるボタンを無効にするとWinFormsが別の対象のボタンへ移すことがあるため、無効にする前に移す。 pyfltr: allow-comment
    private void SetEnabled(Button register, bool canRegister, Button remove, bool canRemove)
    {
        if (canRegister) register.Enabled = true;
        if (canRemove) remove.Enabled = true;
        if (register.Focused && !canRegister) MoveFocus(remove, canRemove);
        else if (remove.Focused && !canRemove) MoveFocus(register, canRegister);
        register.Enabled = canRegister;
        remove.Enabled = canRemove;
    }

    private void MoveFocus(Button pair, bool canUsePair)
    {
        if (canUsePair) pair.Select();
        else FindForm()?.SelectNextControl(button6, forward: true, tabStopOnly: true, nested: true, wrap: false);
    }

    private bool IsCommonStartupWritable()
    {
        return FileHelper.IsWritable(Folders.CommonStartup());
    }

    private string GetCommonStartupLinkName()
    {
        return Path.Combine(Folders.CommonStartup(), InnerGetBaseName() + ".lnk");
    }

    private string GetStartupLinkName()
    {
        return Path.Combine(Folders.Startup(), InnerGetBaseName() + ".lnk");
    }

    private string GetSendToName()
    {
        string baseName = string.IsNullOrEmpty(sendToName) ? InnerGetBaseName() : sendToName;
        return Path.Combine(Folders.SendTo(), baseName + ".lnk");
    }
}

public sealed record ShortcutFolders(Func<string> CommonStartup, Func<string> Startup, Func<string> SendTo);
