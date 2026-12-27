using System.Runtime.InteropServices;
using FluentAssertions;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class ConfirmDialogTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 確認は確定の語のボタンとキャンセルを並べ既定のボタンを指定どおりにする(bool defaultCancel)
    {
        var page = ConfirmDialog.CreatePage("削除しますか？", "確認", "削除", MessageBoxIcon.Warning, defaultCancel);

        page.Buttons.Should().HaveCount(2);
        page.Buttons[0].Text.Should().Be("削除");
        page.Buttons[1].Should().Be(TaskDialogButton.Cancel);
        page.DefaultButton.Should().BeSameAs(defaultCancel ? page.Buttons[1] : page.Buttons[0]);
        page.AllowCancel.Should().BeTrue("Escとタイトルバーの×をキャンセルとして働かせる");
        page.Icon.Should().Be(TaskDialogIcon.Warning);
    }

    public enum CloseBy
    {
        Accept,
        Cancel,
        TitleBarClose,
    }

    [WindowsUiTheory]
    [InlineData(CloseBy.Accept, true)]
    [InlineData(CloseBy.Cancel, false)]
    [InlineData(CloseBy.TitleBarClose, false)]
    public void 確定のボタンを押した時だけ真を返す(CloseBy closeBy, bool expected) => UiAcceptance.Run(() =>
    {
        using var owner = new Form();
        owner.Show();
        var page = ConfirmDialog.CreatePage("複製しますか？", "確認", "複製", MessageBoxIcon.Question, false);
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        timer.Tick += (_, _) =>
        {
            if (page.BoundDialog is null) return;
            timer.Stop();
            switch (closeBy)
            {
                case CloseBy.Accept:
                    page.Buttons[0].PerformClick();
                    break;
                case CloseBy.Cancel:
                    page.Buttons[1].PerformClick();
                    break;
                case CloseBy.TitleBarClose:
                    PostMessage(page.BoundDialog.Handle, WM_CLOSE, 0, 0).Should().BeTrue();
                    break;
            }
        };
        timer.Start();

        ConfirmDialog.Show(owner, page).Should().Be(expected);
    });

    const int WM_CLOSE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(IntPtr window, int message, nint wParam, nint lParam);
}
