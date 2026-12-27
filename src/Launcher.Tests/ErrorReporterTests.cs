using FluentAssertions;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

public sealed class ErrorReporterTests
{
    [Fact]
    public void GetDetailMessage_BaseExceptionがInnerExceptionと異なる場合に両方出力する()
    {
        var root = new ArgumentException("根本原因");
        var middle = new IOException("中間エラー", root);
        var outer = new InvalidOperationException("外部エラー", middle);

        string result = ErrorReporter.GetDetailMessage(outer);

        result.Should().Contain("InnerException ->");
        result.Should().Contain("IOException");
        result.Should().Contain("中間エラー");

        result.Should().Contain("BaseException ->");
        result.Should().Contain("ArgumentException");
        result.Should().Contain("根本原因");
        result.Should().Contain("<- BaseException");
    }

    [Fact]
    public void GetDetailMessage_InnerExceptionがない場合は例外の情報だけを出しBaseExceptionセクションも出ない()
    {
        var ex = new InvalidOperationException("単独エラー");

        string result = ErrorReporter.GetDetailMessage(ex);

        result.Should().Contain("InvalidOperationException");
        result.Should().Contain("単独エラー");
        result.Should().NotContain("InnerException");
        result.Should().NotContain("BaseException");
    }

    [Fact]
    public void GetDetailMessage_直接の内部例外が根本原因なら内部例外だけを出しBaseExceptionセクションを出力しない()
    {
        var inner = new ArgumentException("内部エラー");
        var ex = new InvalidOperationException("外部エラー", inner);

        string result = ErrorReporter.GetDetailMessage(ex);

        result.Should().Contain("InnerException ->");
        result.Should().Contain("ArgumentException");
        result.Should().Contain("内部エラー");
        result.Should().Contain("<- InnerException");
        result.Should().NotContain("BaseException");
    }

    [WindowsUiFact]
    public void 報告画面_Escは続行と同じ結果で閉じる() => UiAcceptance.Run(() =>
    {
        using var form = new ErrorReporterForm(new InvalidOperationException("想定外の失敗"));
        UiAcceptance.InspectDialog(form, () =>
        {
            UiAcceptance.PreProcessShortcut(form.Controls["button1"]!, Keys.Escape);
            form.DialogResult.Should().Be(DialogResult.Ignore);
        });
    });

    [WindowsUiFact]
    public void 報告画面_下端の近くで詳細を開いてもボタンが表示域に収まる() => UiAcceptance.Run(() =>
    {
        using var form = new ErrorReporterForm(new InvalidOperationException("想定外の失敗"));
        UiAcceptance.InspectDialog(form, () =>
        {
            var area = Screen.FromControl(form).WorkingArea;
            form.Top = area.Bottom - form.Height;
            int closedHeight = form.Height;
            ((Button)form.Controls["button4"]!).PerformClick();
            form.Height.Should().BeGreaterThan(closedHeight);
            form.Bottom.Should().BeLessThanOrEqualTo(area.Bottom);
            form.Top.Should().BeGreaterThanOrEqualTo(area.Top);
        });
    });

    [WindowsUiFact]
    public void 報告画面_続行してよいかと報告先を表示し詳細欄やボタンと重ならない() => UiAcceptance.Run(() =>
    {
        using var form = new ErrorReporterForm(new InvalidOperationException("想定外の失敗")) { Opacity = 0 };
        form.Show();
        try
        {
            var guidance = form.Controls.OfType<Label>().Single(label => label.Name == "guidanceLabel");
            guidance.Visible.Should().BeTrue();
            guidance.Text.Should().Contain("続行すると").And.Contain("「終了」または「再起動」")
                .And.Contain("https://github.com/ak110/lc/issues").And.Contain("logs");
            var buttons = form.Controls.OfType<Button>().Where(button => button.Visible).ToList();
            buttons.Should().NotBeEmpty();
            foreach (var button in buttons)
                guidance.Bounds.IntersectsWith(button.Bounds).Should().BeFalse($"{button.Text}と案内が重ならない");
            form.ClientRectangle.Contains(guidance.Bounds).Should().BeTrue();

            var toggle = buttons.Single(button => button.Name == "button4");
            var details = form.Controls.OfType<TextBox>().Single();
            details.Visible.Should().BeFalse();
            toggle.Text.Should().Be(">> 詳細(&D)");
            toggle.PerformClick();
            details.Visible.Should().BeTrue();
            toggle.Text.Should().Be("<< 詳細(&D)");
            form.SelectNextControl(toggle, true, true, true, true).Should().BeTrue();
            form.ActiveControl.Should().BeSameAs(details);
            details.SelectAll();
            details.SelectedText.Should().Contain("想定外の失敗");
            form.SelectNextControl(details, true, true, true, true).Should().BeTrue();
            var next = form.ActiveControl;
            next.Should().BeOfType<Button>();
            toggle.PerformClick();
            details.Visible.Should().BeFalse();
            toggle.Text.Should().Be(">> 詳細(&D)");
            form.SelectNextControl(toggle, true, true, true, true).Should().BeTrue();
            form.ActiveControl.Should().BeSameAs(next);
        }
        finally
        {
            form.Close();
        }
    });
}
