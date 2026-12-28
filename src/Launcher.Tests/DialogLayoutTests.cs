using System.Runtime.InteropServices;
using System.Windows.Automation;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Launcher.Updater;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class DialogLayoutTests
{
    const int TaskbarHeight = 48;
    static readonly Size SmallScreen = new(1024, 768 - TaskbarHeight);
    static readonly string[] AcceptAndClose = ["buttonOk", "buttonCancel"];

    [WindowsUiFact]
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

    [WindowsUiTheory]
    [InlineData("設定")]
    [InlineData("置換環境変数の設定")]
    [InlineData("コマンドの編集")]
    [InlineData("スケジューラーの設定")]
    [InlineData("スケジュール項目の編集")]
    [InlineData("スケジュールの編集")]
    [InlineData("タスクの編集")]
    [InlineData("エラー")]
    public void 固定サイズの画面は125パーセント表示の小さい画面でも下端のボタンまで表示され全項目へ移れる(string name) => UiAcceptance.Run(() =>
    {
        var area = SmallScreenArea(125);
        using var form = Open(name, new DraftNode(), area);
        UiAcceptance.InspectDialog(form, () =>
        {
            if (form is ErrorReporterForm) ((Button)form.Controls["button4"]!).PerformClick();
            form.Width.Should().BeLessThanOrEqualTo(area.Width);
            form.Height.Should().BeLessThanOrEqualTo(area.Height);
            var footer = form.Controls["panelFooter"] ?? form;
            footer.Controls.OfType<Button>().Should().NotBeEmpty();
            foreach (var button in footer.Controls.OfType<Button>()) ShouldBeInView(button);
            if (form is SchedulerItemForm) ((Panel)form.Controls["panelContents"]!).VerticalScroll.Visible.Should().BeFalse();
            foreach (var control in Descendants(form).Where(control => control.CanSelect))
            {
                control.Select();
                ShouldBeInView(control);
            }
        });
    });

    [WindowsUiTheory]
    [InlineData("設定")]
    [InlineData("スケジュール項目の編集")]
    public void 縮めた画面は縦にだけスクロールしホイールで設定値を変えない(string name) => UiAcceptance.Run(() =>
    {
        var area = SmallScreenArea(150);
        using var form = Open(name, new DraftNode(), area);
        UiAcceptance.InspectDialog(form, () =>
        {
            area.Contains(form.Bounds).Should().BeTrue($"{form.Bounds}が{area}に収まる");
            var contents = (Panel)form.Controls["panelContents"]!;
            contents.VerticalScroll.Visible.Should().BeTrue();
            contents.HorizontalScroll.Visible.Should().BeFalse();
            var inputs = Descendants(contents).Where(control => control is ComboBox or NumericUpDown).ToList();
            inputs.Should().NotBeEmpty();
            foreach (var input in inputs)
            {
                if (input is ComboBox comboBox) comboBox.SelectedIndex = 0;
                contents.AutoScrollPosition = Point.Empty;
                string value = input.Text;
                SendMessage(input.Handle, WM_MOUSEWHEEL, -120 << 16, 0);
                input.Text.Should().Be(value, input.Name);
                contents.AutoScrollPosition.Y.Should().BeNegative(input.Name);
            }
        });
    });

    [WindowsUiFact]
    public void 縮めた設定画面の選択肢はマウスで押しても動かずキーで移ると全体が表示される() => UiAcceptance.Run(() =>
    {
        using var form = Open("設定", new DraftNode(), SmallScreenArea(125));
        UiAcceptance.InspectDialog(form, () =>
        {
            var contents = (Panel)form.Controls["panelContents"]!;
            var list = form.Controls.Find("radioButtonList2", true).Single();
            var options = list.Controls.OfType<RadioButton>().ToList();
            options.Should().HaveCount(4);
            foreach (var option in options)
            {
                ((Control)form.CancelButton!).Select();
                contents.AutoScrollPosition = Point.Empty;
                var position = option.PointToScreen(Point.Empty);
                UiAcceptance.PressMouse(option);
                option.Focused.Should().BeTrue(option.Text);
                option.PointToScreen(Point.Empty).Should().Be(position, option.Text);

                contents.AutoScrollPosition = Point.Empty;
                options.First(other => other != option).Select();
                ShouldBeInView(list);
            }
        });
    });

    const int WM_MOUSEWHEEL = 0x020A;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    static Rectangle SmallScreenArea(int percent)
    {
        using var probe = new Control();
        float scale = probe.DeviceDpi / 96f;
        int width = 1024 * 100 / percent;
        int height = 768 * 100 / percent - TaskbarHeight;
        return new Rectangle(0, 0, (int)(width * scale), (int)(height * scale));
    }

    static void ShouldBeInView(Control control)
    {
        var bounds = control.RectangleToScreen(new Rectangle(Point.Empty, control.Size));
        for (var parent = control.Parent; parent is not null; parent = parent.Parent)
        {
            parent.RectangleToScreen(parent.ClientRectangle).Contains(bounds).Should().BeTrue(
                $"{control.Name}（{control.Text}）{bounds}が{parent.Name}の表示範囲に収まる");
        }
    }

    [WindowsUiTheory]
    [InlineData("設定", false)]
    [InlineData("設定", true)]
    [InlineData("置換環境変数の設定", false)]
    [InlineData("置換環境変数の設定", true)]
    [InlineData("コマンドの編集", false)]
    [InlineData("コマンドの編集", true)]
    [InlineData("スケジュール項目の編集", false)]
    [InlineData("スケジュール項目の編集", true)]
    public void Tabキーは他の項目を通った後に確定と閉じるへ移る(string name, bool hasDraft) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        if (hasDraft)
        {
            using var edited = Open(name, draft);
            UiAcceptance.InspectDialog(edited, () => Edit(edited));
        }
        using var form = Open(name, draft);
        UiAcceptance.InspectDialog(form, () =>
        {
            string[] expectedLast = hasDraft ? ["buttonRestoreDraft", .. AcceptAndClose] : AcceptAndClose;
            var stops = new List<string>();
            for (var control = form.GetNextControl(null, true); control is not null; control = form.GetNextControl(control, true))
            {
                if (control.CanSelect && control.TabStop) stops.Add(control.Name);
            }
            stops.Should().HaveCountGreaterThan(expectedLast.Length);
            stops.TakeLast(expectedLast.Length).Should().Equal(expectedLast);
        });
    });

    static Form Open(string name, DraftNode draft, Rectangle? workingArea = null) => name switch
    {
        "設定" => new ConfigForm(new Config(), new ButtonLauncherData(), draft, workingArea),
        "置換環境変数の設定" => new EnvConfigForm(["LC_TEST_ENV"], draft),
        "コマンドの編集" => new EditCommandForm(new Command(), "保存", draft),
        "スケジューラーの設定" => new SchedulerConfigForm(new SchedulerData(), draft),
        "スケジュール項目の編集" => new SchedulerItemForm(new SchedulerItem(), "変更", draft, workingArea: workingArea),
        "スケジュールの編集" => new ScheduleEditForm(new Schedule(), "変更", draft),
        "タスクの編集" => new SchedulerTaskForm(new SchedulerTask(), "変更", draft),
        "エラー" => new ErrorReporterForm(new InvalidOperationException("想定外の失敗")),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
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
            case SchedulerItemForm:
                form.Controls.Find("textBoxName", true).Single().Text = "書きかけの名前";
                break;
            default:
                form.Controls["textBox1"]!.Text = "書きかけの名前";
                break;
        }
    }

    [WindowsUiFact]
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

    [WindowsUiFact]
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

    static readonly string[] FormsWithoutInput =
        [nameof(ApplicationHostForm), nameof(AutoHideForm), nameof(ButtonLauncherForm), nameof(NotificationForm), nameof(UpdateForm)];

    static readonly Dictionary<string, string[]> InputNames = new()
    {
        [nameof(CommandLauncherForm)] = ["コマンド入力", "コマンド一覧"],
        [nameof(CommandManagementForm)] = ["コマンド一覧"],
        ["CommandSelectDialog"] = ["コマンド一覧"],
        [nameof(ConfigForm)] = ["キー", "キー", "×ボタン", "起動方法", "列数", "行数"],
        [nameof(EditCommandForm)] = ["コマンド名", "リンク先", "パラメータ", "作業フォルダ"],
        [nameof(EnvConfigForm)] = ["追加できる環境変数", "置換する環境変数"],
        [nameof(ErrorReporterForm)] = ["詳細"],
        [nameof(FindReplaceDialog)] = ["検索文字列(N):", "置換後(P):", "検索結果の詳細"],
        [nameof(InputDialog)] = ["タブ名"],
        [nameof(MemoForm)] = ["メモの本文"],
        [nameof(ScheduleEditForm)] =
        [
            "指定時刻", "追加する時刻（時）", "追加する時刻（分）",
            "間隔の開始時刻（時）", "間隔の開始時刻（分）", "間隔の終了時刻（時）", "間隔の終了時刻（分）", "間隔（分）",
            "曜日の期間の開始月", "曜日の期間の開始日", "曜日の期間の終了月", "曜日の期間の終了日",
            "日数間隔の開始月", "日数間隔の開始日", "日数間隔の終了月", "日数間隔の終了日", "日数間隔の日数",
        ],
        [nameof(SchedulerConfigForm)] = ["アイテム一覧"],
        [nameof(SchedulerItemForm)] = ["名前", "タスク間隔", "スケジュール", "タスク"],
        [nameof(SchedulerTaskForm)] = ["種類", "ファイル名", "パラメータ", "メッセージ"],
    };

    public static TheoryData<string> FormNames => [.. typeof(ConfigForm).Assembly.GetTypes()
        .Where(type => type.IsSubclassOf(typeof(Form))).Select(type => type.Name).Except(FormsWithoutInput)];

    [WindowsUiTheory]
    [MemberData(nameof(FormNames))]
    public void 一覧と入力欄はその欄の内容を表す名前で読み上げられる(string formName) => UiAcceptance.Run(() =>
    {
        InputNames.Should().ContainKey(formName, "画面を足したら、欄の名前を決めてここへ書く");
        using var data = new UiHostData(new Config { TrayIcon = false, HideFirst = true, HotKey = "" });
        data.Write(".memo.cfg", new MemoData { Tabs = [new MemoTab()] });
        using var host = new ApplicationHostForm(data.BaseName);
        using Form form = formName switch
        {
            nameof(CommandLauncherForm) => host.OwnedForms.OfType<CommandLauncherForm>().Single(),
            nameof(CommandManagementForm) => new CommandManagementForm(host),
            "CommandSelectDialog" => (Form)Activator.CreateInstance(
                typeof(ConfigForm).Assembly.GetType("Launcher.UI.CommandSelectDialog", throwOnError: true)!, new CommandList())!,
            nameof(ConfigForm) => Open("設定", new DraftNode()),
            nameof(EditCommandForm) => Open("コマンドの編集", new DraftNode()),
            nameof(EnvConfigForm) => Open("置換環境変数の設定", new DraftNode()),
            nameof(ErrorReporterForm) => Open("エラー", new DraftNode()),
            nameof(FindReplaceDialog) => new FindReplaceDialog(),
            nameof(InputDialog) => new InputDialog("タブ名", "タブ名の変更", "", "変更"),
            nameof(MemoForm) => new MemoForm(host),
            nameof(ScheduleEditForm) => Open("スケジュールの編集", new DraftNode()),
            nameof(SchedulerConfigForm) => Open("スケジューラーの設定", new DraftNode()),
            nameof(SchedulerItemForm) => Open("スケジュール項目の編集", new DraftNode()),
            nameof(SchedulerTaskForm) => Open("タスクの編集", new DraftNode()),
            _ => throw new ArgumentOutOfRangeException(nameof(formName), formName, null),
        };
        form.Show();
        Descendants(form).Where(control => control is ListControl or ListView or TextBoxBase or UpDownBase)
            .Select(SpokenName).Should().BeEquivalentTo(InputNames[formName]);
    });

    [WindowsUiTheory]
    [InlineData("入力ダイアログ", 1.0f)]
    [InlineData("入力ダイアログ", 1.5f)]
    [InlineData("更新通知", 1.0f)]
    [InlineData("更新通知", 1.5f)]
    [InlineData("コマンドの選択", 1.0f)]
    [InlineData("コマンドの選択", 1.5f)]
    [InlineData("通知", 1.0f)]
    [InlineData("通知", 1.5f)]
    [InlineData("検索と置換", 1.0f)]
    [InlineData("検索と置換", 1.5f)]
    [InlineData("コマンドの編集", 1.0f)]
    [InlineData("コマンドの編集", 1.5f)]
    [InlineData("タスクの編集", 1.0f)]
    [InlineData("タスクの編集", 1.5f)]
    [InlineData("スケジュール項目の編集", 1.0f)]
    [InlineData("スケジュール項目の編集", 1.5f)]
    public void ダイアログは100パーセントと150パーセント相当で欠けず重ならず右端がそろう(string name, float fontScale) => UiAcceptance.Run(() =>
    {
        using var form = OpenForScaleCheck(name);
        float ratio = fontScale > 1f ? (96f * fontScale) / form.DeviceDpi : 1f;
        using var scaledFont = ratio > 1.01f ? new Font(form.Font.FontFamily, form.Font.Size * ratio) : null;
        if (scaledFont is not null) form.Font = scaledFont;

        UiAcceptance.InspectDialog(form, () =>
        {
            foreach (var control in Descendants(form).Where(c => c.Visible))
            {
                control.Parent!.ClientRectangle.Contains(control.Bounds).Should().BeTrue(
                    $"{name}({fontScale}x): {control.Name}（{control.Text}）{control.Bounds}が{control.Parent.Name}{control.Parent.ClientRectangle}に収まる");
            }
            foreach (var button in Descendants(form).OfType<Button>().Where(b => b.Visible))
            {
                TextRenderer.MeasureText(button.Text, button.Font).Width.Should().BeLessThan(button.Width,
                    $"{name}({fontScale}x): {button.Text}");
                button.Parent!.Controls.Cast<Control>()
                    .Where(other => other != button && other.Visible && other.Bounds.IntersectsWith(button.Bounds))
                    .Should().BeEmpty($"{name}({fontScale}x): {button.Text}に他の項目が重ならない");
            }

            if (form is InputDialog)
            {
                var input = Descendants(form).OfType<TextBox>().Single();
                var cancel = (Button)form.CancelButton!;
                ScreenRight(cancel).Should().Be(ScreenRight(input));
            }
            else if (form is UpdateForm)
            {
                var message = Descendants(form).OfType<Label>().Single();
                var later = (Button)form.CancelButton!;
                ScreenRight(later).Should().Be(ScreenRight(message));
            }
            else if (form is SchedulerItemForm)
            {
                var group = form.Controls.Find("groupBoxSchedules", true).Single();
                var enabled = form.Controls.Find("checkBoxEnable", true).Single();
                var label = form.Controls.Find("labelName", true).Single();
                var input = form.Controls.Find("textBoxName", true).Single();
                label.Left.Should().Be(enabled.Left).And.Be(group.Left);
                label.Right.Should().BeLessThan(input.Left);
                input.Top.Should().BeGreaterThan(enabled.Bottom);
                input.Bottom.Should().BeLessThan(group.Top);
                var cancel = (Button)form.CancelButton!;
                Math.Abs(ScreenRight(cancel) - ScreenRight(group)).Should().BeLessThanOrEqualTo(2);
            }
            else if (form is EditCommandForm)
            {
                var options = form.Controls.OfType<LaunchOptionsControl>().Single();
                var admin = form.Controls.OfType<CheckBox>().Single();
                options.Bounds.IntersectsWith(admin.Bounds).Should().BeFalse($"{name}({fontScale}x): 起動方法の群が管理者権限チェックボックスに重ならない");
                var groups = options.Controls.OfType<GroupBox>().ToList();
                groups.Select(g => g.Width).Distinct().Should().ContainSingle($"{name}({fontScale}x): 表示と優先度の枠幅をそろえる");
            }
            else if (form is SchedulerTaskForm)
            {
                var options = form.Controls.OfType<LaunchOptionsControl>().Single();
                var groups = options.Controls.OfType<GroupBox>().ToList();
                groups.Select(g => g.Width).Distinct().Should().ContainSingle($"{name}({fontScale}x): 表示と優先度の枠幅をそろえる");
                options.Parent!.Controls.Cast<Control>()
                    .Where(other => other != options && other.Visible && other.Bounds.IntersectsWith(options.Bounds))
                    .Should().BeEmpty($"{name}({fontScale}x): 起動方法の群が他の項目に重ならない");
            }
            else if (form is ScheduleEditForm)
            {
                foreach (var panel in Descendants(form).OfType<Panel>())
                {
                    foreach (var label in panel.Controls.OfType<Label>())
                    {
                        foreach (var num in panel.Controls.OfType<NumericUpDown>())
                        {
                            label.Bounds.IntersectsWith(num.Bounds)
                                .Should().BeFalse($"{name}({fontScale}x): {label.Name}と{num.Name}が重ならない");
                        }
                    }
                }
            }
            else if (form.GetType().Name == "CommandSelectDialog")
            {
                var list = Descendants(form).OfType<ListView>().Single();
                int totalColumnWidth = list.Columns.Cast<ColumnHeader>().Sum(c => c.Width);
                totalColumnWidth.Should().BeLessThanOrEqualTo(
                    list.ClientSize.Width,
                    $"{name}({fontScale}x): 縦スクロールバー表示時に横スクロールバーを出さない");
            }
        });
    });

    static int ScreenRight(Control control) =>
        control.Parent!.RectangleToScreen(control.Bounds).Right;

    static Form OpenForScaleCheck(string name) => name switch
    {
        "入力ダイアログ" => new InputDialog("タブ名を入力してください:", "新しいタブ", "メモ1", "追加"),
        "更新通知" => new UpdateForm(new GitHubRelease { TagName = "v9.9.9" }, () => { }),
        "コマンドの選択" => (Form)Activator.CreateInstance(
            typeof(ConfigForm).Assembly.GetType("Launcher.UI.CommandSelectDialog", throwOnError: true)!,
            new CommandList
            {
                Commands = Enumerable.Range(1, 50)
                    .Select(i => new Command { Name = $"cmd{i}", FileName = $@"C:\app\cmd{i}.exe" })
                    .ToList(),
            })!,
        "通知" => new NotificationForm("通知", "テストの通知本文です。"),
        "検索と置換" => new FindReplaceDialog(),
        _ => Open(name, new DraftNode()),
    };

    [WindowsUiFact]
    public void 管理と編集と設定とエラーの画面は四辺の余白がそろう() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HideFirst = true, HotKey = "" });
        using var host = new ApplicationHostForm(data.BaseName);
        using var management = new CommandManagementForm(host);
        UiAcceptance.InspectDialog(management, () => CheckMargins(management));

        string[] names = ["設定", "置換環境変数の設定", "コマンドの編集", "スケジューラーの設定", "スケジュール項目の編集", "スケジュールの編集", "タスクの編集", "エラー"];
        foreach (string name in names)
        {
            using var form = Open(name, new DraftNode());
            UiAcceptance.InspectDialog(form, () =>
            {
                CheckMargins(form);
                if (form is ErrorReporterForm)
                {
                    ((Button)form.Controls["button4"]!).PerformClick();
                    CheckMargins(form);
                }
            });
        }

        static void CheckMargins(Form form)
        {
            var bounds = Descendants(form).Where(c => c.Visible && c.Dock == DockStyle.None)
                .Select(c => form.RectangleToClient(c.Parent!.RectangleToScreen(c.Bounds))).Aggregate(Rectangle.Union);
            var scale = form.CurrentAutoScaleDimensions;
            int horizontal = (int)Math.Round(8 * scale.Width / 6);
            int vertical = (int)Math.Round(8 * scale.Height / 12);
            bounds.Left.Should().Be(horizontal, form.Name);
            bounds.Top.Should().Be(vertical, form.Name);
            (form.ClientSize.Width - bounds.Right).Should().BeInRange(horizontal - 1, horizontal + 1, form.Name);
            (form.ClientSize.Height - bounds.Bottom).Should().BeInRange(vertical - 1, vertical + 1, form.Name);
        }
    });

    [WindowsUiFact]
    public void 読み上げ名を取得した後の画面も本体と同じDPIモードで開く()
    {
        UiAcceptance.Run(() =>
        {
            using var input = new TextBox { AccessibleName = "入力欄" };
            SpokenName(input).Should().Be("入力欄");
        });
        UiAcceptance.Run(() => Application.HighDpiMode.Should().Be(HighDpiMode.SystemAware));
    }

    [WindowsUiFact]
    public void ボタン型ランチャーは大きいフォントを設定してもボタンの高さが64の倍率換算から増えない() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight,
        });
        using var host = new ApplicationHostForm(data.BaseName);
        try
        {
            var launcher = host.OwnedForms.OfType<ButtonLauncherForm>().Single();
            launcher.ApplyGridSize();
            var baseButtonSize = launcher.Controls.OfType<TabControl>().Single()
                .SelectedTab!.Controls.OfType<TableLayoutPanel>().Single()
                .Controls.OfType<Button>().First().Size;

            using var largeFont = new Font(launcher.Font.FontFamily, 24f, FontStyle.Regular);
            launcher.Font = largeFont;
            launcher.ApplyGridSize();

            var button = launcher.Controls.OfType<TabControl>().Single()
                .SelectedTab!.Controls.OfType<TableLayoutPanel>().Single()
                .Controls.OfType<Button>().First();
            button.Size.Should().Be(baseButtonSize);
            button.Height.Should().BeLessThanOrEqualTo(launcher.LogicalToDeviceUnits(64));
        }
        finally
        {
            host.Close();
        }
    });

    static string? SpokenName(Control input)
    {
        // 数値の欄でフォーカスを受けるのは、中にある入力欄である。 pyfltr: allow-comment
        nint window = (input is UpDownBase ? input.Controls.OfType<TextBox>().Single() : input).Handle;
        // メモの本文はAccessibilityObjectと違う名前を答えるため、読み上げソフトと同じ経路で読む。 pyfltr: allow-comment
        var name = Task.Run(() => AutomationElement.FromHandle(window).Current.Name);
        while (!name.IsCompleted) Application.DoEvents();
        return name.GetAwaiter().GetResult();
    }

    static IEnumerable<Control> Descendants(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(control =>
            control is NumericUpDown ? [control] : Descendants(control).Prepend(control));
}
