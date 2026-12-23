namespace Launcher.UI;

public static class ConfirmDialog
{
    public static bool Show(
        IWin32Window? owner, string text, string caption, string acceptText, MessageBoxIcon icon,
        bool defaultCancel = false)
    {
        return Show(owner, CreatePage(text, caption, acceptText, icon, defaultCancel));
    }

    public static bool ShowDelete(IWin32Window? owner, string target) =>
        Show(owner, $"{target}を削除しますか？", "確認", "削除", MessageBoxIcon.Warning);

    public static bool Show(IWin32Window? owner, TaskDialogPage page)
    {
        var result = owner is null ? TaskDialog.ShowDialog(page) : TaskDialog.ShowDialog(owner, page);
        return result == page.Buttons[0];
    }

    public static TaskDialogPage CreatePage(
        string text, string caption, string acceptText, MessageBoxIcon icon, bool defaultCancel)
    {
        var accept = new TaskDialogButton(acceptText);
        var cancel = TaskDialogButton.Cancel;
        return new TaskDialogPage
        {
            Caption = caption,
            Text = text,
            Icon = ToTaskDialogIcon(icon),
            Buttons = { accept, cancel },
            DefaultButton = defaultCancel ? cancel : accept,
            AllowCancel = true,
        };
    }

    static TaskDialogIcon ToTaskDialogIcon(MessageBoxIcon icon) => icon switch
    {
        MessageBoxIcon.Question => new TaskDialogIcon(SystemIcons.Question),
        MessageBoxIcon.Warning => TaskDialogIcon.Warning,
        MessageBoxIcon.Information => TaskDialogIcon.Information,
        _ => throw new ArgumentOutOfRangeException(nameof(icon), icon, null),
    };
}
