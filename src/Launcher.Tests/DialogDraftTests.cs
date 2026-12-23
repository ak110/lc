using System.Runtime.InteropServices;
using System.Text;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class DialogDraftTests
{
    public enum CloseBy
    {
        TitleBarClose,
        Escape,
        CancelButton,
    }

    [Theory]
    [InlineData(CloseBy.TitleBarClose, true)]
    [InlineData(CloseBy.Escape, true)]
    [InlineData(CloseBy.CancelButton, false)]
    public void コマンドの書きかけは閉じるとEscで残りキャンセルで消える(CloseBy closeBy, bool kept) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var command = new Command { Name = "元の名前", FileName = "a.exe" };
        using (var form = new EditCommandForm(command, "保存", draft))
        {
            Operate(form, () =>
            {
                Find<Button>(form, "buttonResetDraft").Should().BeNull();
                Find<TextBox>(form, "textBox3")!.Text = "書きかけの引数";
                CloseForm(form, closeBy);
            }).Should().Be(DialogResult.Cancel);
        }
        command.Param.Should().BeEmpty("保存するまで登録は変わらない");

        using var reopened = new EditCommandForm(command, "保存", draft);
        Operate(reopened, () =>
        {
            Find<TextBox>(reopened, "textBox3")!.Text.Should().Be(kept ? "書きかけの引数" : "");
            (Find<Button>(reopened, "buttonResetDraft") is not null).Should().Be(kept);
            reopened.AcceptButton!.PerformClick();
        }).Should().Be(DialogResult.OK);
        command.Param.Should().Be(kept ? "書きかけの引数" : "");

        using var saved = new EditCommandForm(command, "保存", draft);
        Find<Button>(saved, "buttonResetDraft").Should().BeNull("保存した内容は書きかけとして残さない");
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 書きかけは確認してから元の内容へ戻せる(bool accept) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode { Value = new Command { Name = "書きかけ", WorkDir = "" } };
        var command = new Command { Name = "元の名前" };
        using var form = new EditCommandForm(command, "保存", draft);
        Operate(form, () =>
        {
            var button = Find<Button>(form, "buttonResetDraft")!;
            var label = Find<Label>(form, "labelDraft")!;
            label.Right.Should().BeLessThanOrEqualTo(Find<Button>(form, "buttonOk")!.Left);
            label.PreferredWidth.Should().BeLessThanOrEqualTo(label.Width);
            AnswerConfirm(accept, button.PerformClick);
            Find<TextBox>(form, "textBox1")!.Text.Should().Be(accept ? "元の名前" : "書きかけ");
            button.Visible.Should().Be(!accept);
            form.Close();
        });
        (draft.Value is null).Should().Be(accept);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 親を元に戻すと子の画面の書きかけも捨てる(bool accept) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode
        {
            Value = new SchedulerData { Items = [new SchedulerItem { Id = "a", Name = "元の名前" }, new SchedulerItem { Id = "b" }] },
        };
        draft.Child("a").Value = new SchedulerItem { Id = "a", Name = "書きかけの名前" };
        var original = new SchedulerData { Items = [new SchedulerItem { Id = "a", Name = "元の名前" }] };
        using var form = new SchedulerConfigForm(original, draft: draft);
        Operate(form, () =>
        {
            AnswerConfirm(accept, Find<Button>(form, "buttonResetDraft")!.PerformClick);
            var items = Find<ListBox>(form, "listBoxItems")!;
            items.Items.Count.Should().Be(accept ? 1 : 2);
            items.SelectedIndex = 0;
            OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonEdit")!.PerformClick, item =>
            {
                Find<TextBox>(item, "textBoxName")!.Text.Should().Be(accept ? "元の名前" : "書きかけの名前");
                (Find<Button>(item, "buttonResetDraft") is null).Should().Be(accept);
                item.Close();
            });
        });
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 次に開く機会がない登録は書きかけを閉じる前に確認する(bool accept) => UiAcceptance.Run(() =>
    {
        using var form = new EditCommandForm(new Command(), "登録");
        Operate(form, () =>
        {
            Find<TextBox>(form, "textBox1")!.Text = "書きかけ";
            AnswerConfirm(accept, form.Close);
            form.DialogResult.Should().Be(accept ? DialogResult.Cancel : DialogResult.None);
            Find<TextBox>(form, "textBox1")!.Text = "";
        });
    });

    [Fact]
    public void スケジュールの追加は最上位を閉じても残り開き直して保存できる() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var original = new SchedulerData();
        using (var form = new SchedulerConfigForm(original, draft: draft))
        {
            Operate(form, () =>
            {
                OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonAdd")!.PerformClick, item =>
                {
                    Find<TextBox>(item, "textBoxName")!.Text = "朝の予定";
                    OperateChild<ScheduleEditForm>(Find<Button>(item, "buttonScheduleAdd")!.PerformClick, schedule =>
                    {
                        Find<Button>(schedule, "buttonTimeAdd")!.PerformClick();
                        schedule.AcceptButton!.PerformClick();
                    });
                    item.AcceptButton!.PerformClick();
                });
                form.Close();
            });
        }
        original.Items.Should().BeEmpty("保存するまで予定は動かない");

        using var reopened = new SchedulerConfigForm(original, draft: draft);
        Operate(reopened, () => reopened.AcceptButton!.PerformClick());
        var saved = reopened.Value.Items.Should().ContainSingle().Which;
        saved.Name.Should().Be("朝の予定");
        saved.Schedules.Should().ContainSingle().Which.Times.Should().ContainSingle();
    });

    [Fact]
    public void 子の画面の書きかけは親を登録した後も同じ対象にだけ戻る() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        using var form = new SchedulerConfigForm(new SchedulerData(), draft: draft);
        Operate(form, () =>
        {
            var add = Find<Button>(form, "buttonAdd")!;
            OperateChild<SchedulerItemForm>(add.PerformClick, item =>
            {
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskAdd")!.PerformClick,
                    task => task.AcceptButton!.PerformClick());
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Find<TextBox>(task, "textBoxFileName")!.Text = "書きかけ.exe";
                    task.Close();
                });
                item.AcceptButton!.PerformClick();
            });

            OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonEdit")!.PerformClick, item =>
            {
                AnswerConfirm(true, Find<Button>(item, "buttonTaskClone")!.PerformClick);
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Find<TextBox>(task, "textBoxFileName")!.Text.Should().BeEmpty("複製したタスクは別の対象である");
                    task.Close();
                });
                Find<ListBox>(item, "listBoxTasks")!.SelectedIndex = 0;
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Find<TextBox>(task, "textBoxFileName")!.Text.Should().Be("書きかけ.exe");
                    task.Close();
                });
                Find<Button>(item, "buttonCancel")!.PerformClick();
            });

            OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonEdit")!.PerformClick, item =>
            {
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Find<TextBox>(task, "textBoxFileName")!.Text.Should().BeEmpty("親のキャンセルで子の書きかけも捨てる");
                    task.Close();
                });
                item.Close();
            });
        });
    });

    [Fact]
    public void 設定と置換環境変数の書きかけも残る() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var config = new Config { ReplaceEnv = ["LC_TEST_ENV"] };
        using (var form = new ConfigForm(config, new ButtonLauncherData(), draft))
        {
            Operate(form, () =>
            {
                Find<NumericUpDown>(form, "numericUpDown1")!.Value = 5;
                OperateChild<EnvConfigForm>(((Button)form.Controls["groupBox4"]!.Controls["button1"]!).PerformClick, env =>
                {
                    Find<Button>(env, "button2")!.PerformClick();
                    env.Close();
                });
                form.Close();
            });
        }

        using var reopened = new ConfigForm(config, new ButtonLauncherData(), draft);
        Operate(reopened, () =>
        {
            Find<NumericUpDown>(reopened, "numericUpDown1")!.Value.Should().Be(5);
            OperateChild<EnvConfigForm>(((Button)reopened.Controls["groupBox4"]!.Controls["button1"]!).PerformClick, env =>
            {
                Find<ListBox>(env, "listBox2")!.Items.Cast<string>().Should().BeEmpty();
                env.AcceptButton!.PerformClick();
            });
            reopened.AcceptButton!.PerformClick();
        });
        reopened.ButtonColumns.Should().Be(5);
        reopened.Config.ReplaceEnv.Should().BeEmpty();
        config.ReplaceEnv.Should().Equal("LC_TEST_ENV");
    });

    [Fact]
    public void ボタンの削除は確認してから実行する() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            WindowHideNoActive = false,
            ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight,
        });
        using var host = new ApplicationHostForm(data.BaseName);
        try
        {
            host.ButtonLauncherData.IsLocked = true;
            var launcher = host.OwnedForms.OfType<ButtonLauncherForm>().Single();
            launcher.ShowLauncher();
            var tab = host.ButtonLauncherData.Tabs.First();
            tab.SetButton(0, 0, new ButtonEntry { Name = "登録済み", FileName = "a.exe", Param = "引数" });
            var grid = launcher.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
            var button = grid.Controls.OfType<Button>().First();
            for (int round = 0; round < 2; round++)
            {
                bool accept = round == 1;
                var menu = button.ContextMenuStrip!;
                menu.Show(button, Point.Empty);
                var delete = menu.Items.Cast<ToolStripItem>().Single(item => item.Text!.StartsWith("削除", StringComparison.Ordinal));
                AnswerConfirm(accept, delete.PerformClick);
                (tab.GetButton(0, 0) is null).Should().Be(accept);
            }
        }
        finally
        {
            host.Close();
        }
    });

    static T? Find<T>(Form form, string name) where T : Control => form.Controls.Find(name, true).OfType<T>().SingleOrDefault();

    static void CloseForm(Form form, CloseBy closeBy)
    {
        switch (closeBy)
        {
            case CloseBy.TitleBarClose:
                form.Close();
                break;
            case CloseBy.Escape:
                UiAcceptance.PreProcessShortcut(Find<TextBox>(form, "textBox3")!, Keys.Escape);
                break;
            case CloseBy.CancelButton:
                Find<Button>(form, "buttonCancel")!.PerformClick();
                break;
        }
    }

    static DialogResult Operate(Form form, Action operate)
    {
        UiAcceptance.InspectDialog(form, operate);
        return form.DialogResult;
    }

    static void OperateChild<TForm>(Action open, Action<TForm> operate) where TForm : Form
    {
        Exception? failure = null;
        bool operated = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        timer.Tick += (_, _) =>
        {
            var child = Application.OpenForms.OfType<TForm>().SingleOrDefault(form => form.Visible);
            if (child is null) return;
            timer.Stop();
            operated = true;
            try
            {
                operate(child);
            }
            catch (Exception ex) when ((failure = ex) is not null)
            {
                child.Controls.Find("buttonCancel", true).OfType<Button>().Single().PerformClick();
            }
        };
        timer.Start();
        open();
        if (failure is not null) throw new InvalidOperationException($"{typeof(TForm).Name}の操作に失敗した", failure);
        operated.Should().BeTrue($"{typeof(TForm).Name}が開く");
    }

    static void AnswerConfirm(bool accept, Action open)
    {
        bool answered = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        timer.Tick += (_, _) => EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var text = new StringBuilder(256);
            if (GetClassName(window, text, text.Capacity) == 0 || text.ToString() != "#32770") return true;
            timer.Stop();
            answered = true;
            // WinFormsの独自ボタンのIDは100から始まり、キャンセルはIDCANCELのままである。 pyfltr: allow-comment
            PostMessage(window, TDM_CLICK_BUTTON, accept ? 100 : 2, 0);
            return false;
        }, 0);
        timer.Start();
        open();
        answered.Should().BeTrue("確認が開く");
    }

    const int TDM_CLICK_BUTTON = 0x0400 + 102;

    delegate bool EnumThreadWindowsCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool EnumThreadWindows(uint thread, EnumThreadWindowsCallback callback, nint parameter);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(nint window, StringBuilder name, int capacity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);
}
