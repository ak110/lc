using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class LauncherAutoHideTests
{
    public enum Opened
    {
        DeleteConfirm,
        Edit,
        SaveFailure,
        ErrorReport,
        Notification,
        ConfigOwnedByMemo,
        ConfigOwnedByTopMostButton,
    }

    [WindowsUiTheory]
    [InlineData(Opened.DeleteConfirm, true)]
    [InlineData(Opened.DeleteConfirm, false)]
    [InlineData(Opened.Edit, true)]
    [InlineData(Opened.Edit, false)]
    [InlineData(Opened.SaveFailure, true)]
    [InlineData(Opened.ErrorReport, true)]
    [InlineData(Opened.Notification, true)]
    public void ボタン型は開いた画面を閉じた後も表示しほかのウィンドウへ移ると隠れる(Opened opened, bool accept) =>
        Verify(button: true, opened, accept);

    [WindowsUiTheory]
    [InlineData(Opened.DeleteConfirm, true)]
    [InlineData(Opened.DeleteConfirm, false)]
    [InlineData(Opened.Edit, true)]
    [InlineData(Opened.Edit, false)]
    [InlineData(Opened.ErrorReport, true)]
    [InlineData(Opened.ConfigOwnedByMemo, true)]
    [InlineData(Opened.ConfigOwnedByMemo, false)]
    [InlineData(Opened.ConfigOwnedByTopMostButton, false)]
    public void コマンド型は開いた画面を閉じた後も表示しほかのウィンドウへ移ると隠れる(Opened opened, bool accept) =>
        Verify(button: false, opened, accept);

    static void Verify(bool button, Opened opened, bool accept) => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            WindowHideNoActive = true,
            ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight,
        });
        using var host = new ApplicationHostForm(data.BaseName);
        using var other = new Form();
        try
        {
            var command = new Command { Name = "登録済み", FileName = "a.exe" };
            Form launcher;
            Control target;
            if (button)
            {
                host.ButtonLauncherData.IsLocked = false;
                host.ButtonLauncherData.Tabs[0].SetButton(0, 0, ButtonEntry.FromCommand(command, 0, 0));
                var form = host.OwnedForms.OfType<ButtonLauncherForm>().Single();
                form.ShowLauncher();
                launcher = form;
                target = form.Controls.OfType<TabControl>().Single().SelectedTab!
                    .Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Button>().First();
            }
            else
            {
                if (opened == Opened.ConfigOwnedByMemo) host.ShowHideMemo();
                if (opened == Opened.ConfigOwnedByTopMostButton)
                {
                    host.ButtonLauncherData.IsLocked = true;
                    host.OwnedForms.OfType<ButtonLauncherForm>().Single().ShowLauncher();
                }
                host.CommandList.Add(command);
                host.RefreshCommandLauncherFormCommandList();
                var form = host.OwnedForms.OfType<CommandLauncherForm>().Single();
                form.ShowWindow();
                launcher = form;
                var list = (ListView)form.Controls.Find("listView1", true).Single();
                list.Items.Cast<ListViewItem>().Single(item => ReferenceEquals(item.Tag, command)).Selected = true;
                target = list;
            }
            launcher.Visible.Should().BeTrue();

            switch (opened)
            {
                case Opened.DeleteConfirm:
                    UiAcceptance.AnswerConfirm(accept, () => ClickMenu(target, "削除"));
                    break;
                case Opened.Edit:
                    UiAcceptance.OperateChild<EditCommandForm>(() => ClickMenu(target, button ? "編集" : "設定"),
                        form => Close(form, accept));
                    break;
                case Opened.SaveFailure:
                    UiAcceptance.CloseMessageBox(() => host.ReportSaveFailure(
                        new ConfigSaveFailure("btn", ConfigSaveFailureKind.Write)));
                    break;
                case Opened.ErrorReport:
                    UiAcceptance.OperateChild<ErrorReporterForm>(
                        () => ErrorReporter.Instance.OnException(new InvalidOperationException("想定外の失敗")),
                        form => CloseTopMost(form, DialogResult.Ignore));
                    break;
                case Opened.Notification:
                    using (var notification = new NotificationForm("予定", "通知の本文"))
                    {
                        UiAcceptance.OperateChild<NotificationForm>(() => notification.ShowDialogOver(launcher),
                            form => CloseTopMost(form, DialogResult.OK));
                    }
                    break;
                case Opened.ConfigOwnedByMemo:
                case Opened.ConfigOwnedByTopMostButton:
                    UiAcceptance.OperateChild<ConfigForm>(host.ShowConfigDialog, form =>
                    {
                        form.Owner.Should().NotBeNull().And.NotBeSameAs(launcher);
                        Close(form, accept);
                    });
                    break;
            }

            launcher.Visible.Should().BeTrue("開いた画面を閉じたら続けて操作できる");
            other.Show();
            other.Activate();
            launcher.Visible.Should().BeFalse("ほかのウィンドウへ移ったら隠れる");
        }
        finally
        {
            host.Close();
        }
    });

    static void Close(Form form, bool accept) => (accept ? form.AcceptButton : form.CancelButton)!.PerformClick();

    static void CloseTopMost(Form form, DialogResult result)
    {
        bool topMost = form.TopMost;
        form.Controls.OfType<Button>().Single(button => button.DialogResult == result).PerformClick();
        topMost.Should().BeTrue();
    }

    static void ClickMenu(Control target, string text)
    {
        var menu = target.ContextMenuStrip!;
        menu.Show(target, Point.Empty);
        menu.Items.Cast<ToolStripItem>().Single(item => item.Text!.StartsWith(text, StringComparison.Ordinal)).PerformClick();
    }

    [WindowsUiFact]
    public void 参照ボタンの読み上げ名から参照先の欄が分かる() => UiAcceptance.Run(() =>
    {
        using var edit = new EditCommandForm(new Command(), "登録", new DraftNode());
        using var task = new SchedulerTaskForm(new SchedulerTask(), "登録", new DraftNode());

        BrowseButtonNames(edit).Should().BeEquivalentTo("リンク先の参照", "作業フォルダの参照");
        BrowseButtonNames(task).Should().BeEquivalentTo("ファイル名の参照");
    });

    static IEnumerable<string?> BrowseButtonNames(Form form) =>
        form.Controls.OfType<Button>().Where(button => button.Text == "...").Select(button => button.AccessibleName);
}
