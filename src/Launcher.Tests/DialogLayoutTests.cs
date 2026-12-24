using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class DialogLayoutTests
{
    const int TaskbarHeight = 48;
    static readonly Size SmallScreen = new(1024, 768 - TaskbarHeight);
    static readonly string[] AcceptAndClose = ["buttonOk", "buttonCancel"];

    [Fact]
    public void 設定画面は小さい画面に収まり全項目と登録ボタンの文字が欠けない() => UiAcceptance.Run(() =>
    {
        using var form = new ConfigForm(new Config(), new ButtonLauncherData(), new DraftNode());
        UiAcceptance.InspectDialog(form, () =>
        {
            float scale = form.DeviceDpi / 96f;
            (form.Width / scale).Should().BeLessThanOrEqualTo(SmallScreen.Width);
            (form.Height / scale).Should().BeLessThanOrEqualTo(SmallScreen.Height);
            foreach (var control in Descendants(form))
            {
                control.Parent!.ClientRectangle.Contains(control.Bounds).Should().BeTrue(
                    $"{control.Name}（{control.Text}）{control.Bounds}が{control.Parent.Name}{control.Parent.ClientRectangle}に収まる");
            }
            foreach (var button in Descendants(form).OfType<Button>())
            {
                TextRenderer.MeasureText(button.Text, button.Font).Width.Should().BeLessThan(button.Width, button.Text);
                button.Parent!.Controls.Cast<Control>().Where(other => other != button && other.Bounds.IntersectsWith(button.Bounds))
                    .Should().BeEmpty($"{button.Text}に他の項目が重ならない");
            }
        });
    });

    [Theory]
    [InlineData("設定", false)]
    [InlineData("設定", true)]
    [InlineData("置換環境変数の設定", false)]
    [InlineData("置換環境変数の設定", true)]
    [InlineData("コマンドの編集", false)]
    [InlineData("コマンドの編集", true)]
    public void Tabキーは他の項目を通った後に確定と閉じるへ移る(string name, bool restored) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        if (restored)
        {
            using var edited = Open(name, draft);
            UiAcceptance.InspectDialog(edited, () => Edit(edited));
        }
        using var form = Open(name, draft);
        UiAcceptance.InspectDialog(form, () =>
        {
            string[] expectedLast = restored ? ["buttonResetDraft", .. AcceptAndClose] : AcceptAndClose;
            var stops = new List<string>();
            for (var control = form.GetNextControl(null, true); control is not null; control = form.GetNextControl(control, true))
            {
                if (control.CanSelect && control.TabStop) stops.Add(control.Name);
            }
            stops.Should().HaveCountGreaterThan(expectedLast.Length);
            stops.TakeLast(expectedLast.Length).Should().Equal(expectedLast);
        });
    });

    static Form Open(string name, DraftNode draft) => name switch
    {
        "設定" => new ConfigForm(new Config(), new ButtonLauncherData(), draft),
        "置換環境変数の設定" => new EnvConfigForm(["LC_TEST_ENV"], draft),
        _ => new EditCommandForm(new Command(), "保存", draft),
    };

    static void Edit(Form form)
    {
        switch (form)
        {
            case ConfigForm:
                ((NumericUpDown)form.Controls.Find("numericUpDown1", true).Single()).Value = 5;
                break;
            case EnvConfigForm:
                ((Button)form.Controls["button2"]!).PerformClick();
                break;
            default:
                form.Controls["textBox1"]!.Text = "書きかけの名前";
                break;
        }
    }

    [Fact]
    public void 起動方法の群は置いた画面によらず同じ内容の名前で読み上げられる() => UiAcceptance.Run(() =>
    {
        using var command = new EditCommandForm(new Command(), "保存", new DraftNode());
        using var task = new SchedulerTaskForm(new SchedulerTask { Type = SchedulerTaskType.Execute }, "変更", new DraftNode());
        foreach (Form form in new Form[] { command, task })
        {
            UiAcceptance.InspectDialog(form, () =>
            {
                var options = form.Controls.OfType<LaunchOptionsControl>().Single();
                options.AccessibilityObject.Name.Should().Contain("表示").And.Contain("優先度");
            });
        }
    });

    [Fact]
    public void 設定画面のボタンは表示の文字を含む互いに異なる名前で読み上げられる() => UiAcceptance.Run(() =>
    {
        using var form = new ConfigForm(new Config(), new ButtonLauncherData(), new DraftNode());
        UiAcceptance.InspectDialog(form, () =>
        {
            var buttons = Descendants(form).OfType<Button>().ToList();
            buttons.Select(button => button.AccessibilityObject.Name).Should().OnlyHaveUniqueItems();
            buttons.Should().OnlyContain(button => button.AccessibilityObject.Name!.Contains(button.Text, StringComparison.Ordinal));
        });
    });

    static IEnumerable<Control> Descendants(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(control =>
            control is NumericUpDown ? [control] : Descendants(control).Prepend(control));
}
