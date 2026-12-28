using FluentAssertions;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

public sealed class FindReplaceDialogTests
{
    [WindowsUiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShowOrActivate_表示中のコントロールが重ならず画面内に収まる(bool replaceMode) =>
        UiAcceptance.Run(() =>
        {
            using var owner = new Form();
            using var dialog = new FindReplaceDialog { Opacity = 0 };
            dialog.ShowOrActivate(owner, replaceMode, null);

            var visible = dialog.Controls.Cast<Control>().Where(c => c.Visible).ToList();
            visible.OfType<TextBox>().Should().HaveCount(replaceMode ? 2 : 1, "検査対象の入力欄が表示されている");
            foreach (var control in visible)
            {
                dialog.ClientRectangle.Contains(control.Bounds).Should().BeTrue(
                    $"{control.Text} ({control.Bounds}) がクライアント領域 {dialog.ClientRectangle} の外側に位置している");
            }
            for (int i = 0; i < visible.Count; i++)
            {
                for (int j = i + 1; j < visible.Count; j++)
                {
                    Rectangle.Intersect(visible[i].Bounds, visible[j].Bounds).IsEmpty.Should().BeTrue(
                        $"{visible[i].Text} {visible[i].Bounds} と {visible[j].Text} {visible[j].Bounds} が重なっている");
                }
            }
        });

    [WindowsUiFact]
    public void ShowOrActivate_置換モードでは検索文字列の次に置換後へタブ移動する() =>
        UiAcceptance.Run(() =>
        {
            using var owner = new Form();
            using var dialog = new FindReplaceDialog { Opacity = 0 };
            dialog.ShowOrActivate(owner, replaceMode: true, initialText: null);

            var order = dialog.Controls.Cast<Control>()
                .Where(c => c.Visible && c is not Label)
                .OrderBy(c => c.TabIndex)
                .Select(c => c.GetType())
                .ToList();

            order.Take(4).Should().Equal(typeof(TextBox), typeof(TextBox), typeof(CheckBox), typeof(CheckBox));
        });

    [WindowsUiFact]
    public void ShowOrActivate_検索モードでは置換関連コントロールを表示しない() =>
        UiAcceptance.Run(() =>
        {
            using var owner = new Form();
            using var dialog = new FindReplaceDialog { Opacity = 0 };
            dialog.ShowOrActivate(owner, replaceMode: true, initialText: null);
            dialog.ShowOrActivate(owner, replaceMode: false, initialText: null);

            dialog.Text.Should().Be("検索");
            dialog.Controls.Cast<Control>().Count(c => c.Visible && c is TextBox).Should().Be(1);
            dialog.Controls.Cast<Control>().Count(c => c.Visible && c is Button).Should().Be(3);
        });

    [WindowsUiTheory]
    [InlineData(false, 1.0f)]
    [InlineData(false, 1.5f)]
    [InlineData(true, 1.0f)]
    [InlineData(true, 1.5f)]
    public void 正規表現エラー時は省略せず全文を表示し他要素や下端と重ならない(bool replaceMode, float fontScale) =>
        UiAcceptance.Run(() =>
        {
            using var owner = new Form();
            using var dialog = new FindReplaceDialog { Opacity = 0 };
            float ratio = fontScale > 1f ? (96f * fontScale) / dialog.DeviceDpi : 1f;
            using var scaledFont = ratio > 1.01f ? new Font(dialog.Font.FontFamily, dialog.Font.Size * ratio) : null;
            if (scaledFont is not null) dialog.Font = scaledFont;

            dialog.ShowOrActivate(owner, replaceMode, "[a&b");
            int initialHeight = dialog.Height;

            var regexCheckBox = dialog.Controls.OfType<CheckBox>().Single(c => c.Text.Contains("正規表現", StringComparison.Ordinal));
            regexCheckBox.Checked = true;
            ((Button)dialog.AcceptButton!).PerformClick();

            var statusLabel = dialog.Controls.OfType<Label>().Single(c => c.ForeColor == Color.DarkRed);
            statusLabel.AutoEllipsis.Should().BeFalse("エラー案内を途中で省略しない");
            statusLabel.UseMnemonic.Should().BeFalse("検索文字列の&をニーモニック記号として消さない");
            statusLabel.Text.Should().StartWith("正規表現エラー:");
            statusLabel.Text.Should().Contain("[a&b");
            statusLabel.Text.Should().Contain("「正規表現」のチェックを外してください。");
            int requiredHeight = TextRenderer.MeasureText(
                statusLabel.Text,
                statusLabel.Font,
                new Size(statusLabel.Width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
            statusLabel.Height.Should().BeGreaterThanOrEqualTo(requiredHeight, "折り返した全文が収まる高さを確保する");
            dialog.Height.Should().BeGreaterThan(initialHeight, "長文エラー時だけ高さを広げる");

            var visible = dialog.Controls.Cast<Control>().Where(c => c.Visible).ToList();
            foreach (var control in visible)
            {
                dialog.ClientRectangle.Contains(control.Bounds).Should().BeTrue(
                    $"{control.Text} ({control.Bounds}) がクライアント領域 {dialog.ClientRectangle} の外側に位置している");
            }
            for (int i = 0; i < visible.Count; i++)
            {
                for (int j = i + 1; j < visible.Count; j++)
                {
                    Rectangle.Intersect(visible[i].Bounds, visible[j].Bounds).IsEmpty.Should().BeTrue(
                        $"{visible[i].Text} {visible[i].Bounds} と {visible[j].Text} {visible[j].Bounds} が重なっている");
                }
            }

            string pattern = "[" + string.Concat(Enumerable.Repeat("a ", 5000));
            dialog.ShowOrActivate(owner, replaceMode, pattern);
            ((Button)dialog.AcceptButton!).PerformClick();
            var details = dialog.Controls.OfType<TextBox>().Single(c => c.ReadOnly && c.Visible);
            dialog.ClientRectangle.Contains(details.Bounds).Should().BeTrue();
            int guidance = details.Text.IndexOf("「正規表現」のチェックを外してください。", StringComparison.Ordinal);
            guidance.Should().BeGreaterThanOrEqualTo(0);
            details.Text.IndexOf(pattern, StringComparison.Ordinal).Should().BeGreaterThan(guidance);
            details.ClientRectangle.Contains(details.GetPositionFromCharIndex(guidance)).Should().BeTrue();
            var close = (Button)dialog.CancelButton!;
            close.Select();
            UiAcceptance.PreProcessShortcut(close, Keys.Tab);
            dialog.ActiveControl.Should().BeSameAs(details);
            details.Select(details.TextLength, 0);
            details.ScrollToCaret();
            details.ClientRectangle.Contains(details.GetPositionFromCharIndex(details.TextLength - 1)).Should().BeTrue();

            dialog.SetStatus("見つかりませんでした。");
            details.Visible.Should().BeFalse();
            dialog.Height.Should().Be(initialHeight);
            dialog.MaximumSize = new Size(dialog.Width, initialHeight + dialog.Font.Height * 3);
            dialog.SetStatus(string.Concat(Enumerable.Repeat("長い案内です。", 100)));
            details.Visible.Should().BeTrue();
            dialog.ClientRectangle.Contains(details.Bounds).Should().BeTrue();
            dialog.SetStatus(string.Empty);
            dialog.Height.Should().Be(initialHeight);
        });
}
