using System.Text.Json;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;
using static Launcher.Tests.UiAcceptance;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class DialogDraftTests
{
    public enum CloseBy
    {
        TitleBarClose,
        Escape,
        CloseButton,
    }

    [WindowsUiTheory]
    [InlineData(CloseBy.TitleBarClose)]
    [InlineData(CloseBy.Escape)]
    [InlineData(CloseBy.CloseButton)]
    public void 編集画面はどの閉じ方でも確認せずに閉じて書きかけを残す(CloseBy closeBy) => UiAcceptance.Run(() =>
    {
        var item = new SchedulerItem { Id = "a", Name = "元の名前" };
        (Func<DraftNode, Form> Open, Action<Form> Edit)[] dialogs =
        [
            (draft => new ConfigForm(new Config(), new ButtonLauncherData(), draft), form => Find<NumericUpDown>(form, "numericUpDown1")!.Value = 5),
            (draft => new EnvConfigForm(["LC_TEST_ENV"], draft), form => Find<Button>(form, "button2")!.PerformClick()),
            (draft => new EditCommandForm(new Command(), "保存", draft), form => Find<TextBox>(form, "textBox1")!.Text = "書きかけ"),
            (draft => new SchedulerConfigForm(new SchedulerData { Items = [item, new SchedulerItem { Id = "b" }] }, draft),
                form => Find<Button>(form, "buttonDown")!.PerformClick()),
            (draft => new SchedulerItemForm(item, "変更", draft), form => Find<TextBox>(form, "textBoxName")!.Text = "書きかけ"),
            (draft => new ScheduleEditForm(new Schedule(), "変更", draft), form => Find<Button>(form, "buttonTimeAdd")!.PerformClick()),
            (draft => new SchedulerTaskForm(new SchedulerTask(), "変更", draft), form => Find<TextBox>(form, "textBoxFileName")!.Text = "書きかけ"),
        ];
        foreach (var (open, edit) in dialogs)
        {
            var draft = new DraftNode();
            using var form = open(draft);
            Operate(form, () =>
            {
                Find<Button>(form, "buttonCancel")!.Text.Should().Be("閉じる");
                edit(form);
                CloseForm(form, closeBy);
                form.DialogResult.Should().Be(DialogResult.Cancel);
            });
            draft.Value.Should().NotBeNull(form.Text);
            string kept = JsonSerializer.Serialize(draft.Value);

            using var untouched = open(draft);
            Operate(untouched, () =>
            {
                var button = Find<Button>(untouched, RestoreButton)!;
                button.Visible.Should().BeTrue(untouched.Text);
                button.Right.Should().BeLessThanOrEqualTo(Find<Button>(untouched, "buttonOk")!.Left, untouched.Text);
                button.PreferredSize.Width.Should().BeLessThanOrEqualTo(button.Width, untouched.Text);
                CloseForm(untouched, closeBy);
            });
            JsonSerializer.Serialize(draft.Value).Should().Be(kept, "戻さずに閉じても書きかけは残る");

            using var rewritten = open(new DraftNode { Value = draft.Value });
            Operate(rewritten, () =>
            {
                edit(rewritten);
                Find<Button>(rewritten, RestoreButton)!.Visible.Should().BeFalse($"{rewritten.Text}で書き始めた");
            });

            using var restored = open(draft);
            Operate(restored, () =>
            {
                Restore(restored);
                CloseForm(restored, closeBy);
            });
            JsonSerializer.Serialize(draft.Value).Should().Be(kept, "戻した内容は閉じる前と同じである");
        }
    });

    [WindowsUiFact]
    public void コマンドの書きかけは開き直してボタンで戻せ登録すると消える() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var command = new Command { Name = "元の名前", FileName = "a.exe" };
        using (var form = new EditCommandForm(command, "保存", draft))
        {
            Operate(form, () =>
            {
                Find<Button>(form, RestoreButton).Should().BeNull();
                Find<TextBox>(form, "textBox3")!.Text = "書きかけの引数";
                form.Close();
            }).Should().Be(DialogResult.Cancel);
        }
        command.Param.Should().BeEmpty("保存するまで登録は変わらない");

        using var reopened = new EditCommandForm(command, "保存", draft);
        Operate(reopened, () =>
        {
            Find<TextBox>(reopened, "textBox3")!.Text.Should().BeEmpty("開いた時は保存済みの内容で始まる");
            Restore(reopened);
            Find<TextBox>(reopened, "textBox3")!.Text.Should().Be("書きかけの引数");
            reopened.AcceptButton!.PerformClick();
        }).Should().Be(DialogResult.OK);
        command.Param.Should().Be("書きかけの引数");

        using var saved = new EditCommandForm(command, "保存", draft);
        Find<Button>(saved, RestoreButton).Should().BeNull("保存した内容は書きかけとして残さない");
    });

    [WindowsUiFact]
    public void 戻さずに新しく書くと前の書きかけは新しい入力に置き換わる() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode { Value = new Command { Name = "前の書きかけ", WorkDir = "" } };
        using var form = new EditCommandForm(new Command { Name = "元の名前" }, "保存", draft);
        Operate(form, () =>
        {
            var name = Find<TextBox>(form, "textBox1")!;
            name.Text.Should().Be("元の名前");
            name.Text = "新しい入力";
            form.Close();
        });
        ((Command)draft.Value!).Name.Should().Be("新しい入力");
    });

    [WindowsUiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void 書いた内容を自分で元へ直して閉じると戻していない書きかけだけが残る(bool restore) => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode { Value = new Command { Name = "書きかけ", WorkDir = "" } };
        using var form = new EditCommandForm(new Command { Name = "元の名前" }, "保存", draft);
        Operate(form, () =>
        {
            var name = Find<TextBox>(form, "textBox1")!;
            if (restore) Restore(form);
            else name.Text = "書いてすぐ消す文";
            name.Text = "元の名前";
            form.Close();
        });
        (draft.Value as Command)?.Name.Should().Be("書きかけ");
        (draft.Value is null).Should().Be(restore);
    });

    [WindowsUiFact]
    public void 子の画面の書きかけは親の画面で戻さなくても子の画面で戻せる() => UiAcceptance.Run(() =>
    {
        var original = new SchedulerData { Items = [new SchedulerItem { Id = "a", Name = "元の名前" }] };
        var draft = new DraftNode
        {
            Value = new SchedulerData { Items = [.. original.Items, new SchedulerItem { Id = "b" }] },
        };
        draft.Child("a").Value = new SchedulerItem { Id = "a", Name = "書きかけの名前" };
        using var form = new SchedulerConfigForm(original, draft);
        Operate(form, () =>
        {
            Find<ListBox>(form, "listBoxItems")!.Items.Count.Should().Be(1);
            OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonEdit")!.PerformClick, item =>
            {
                var name = Find<TextBox>(item, "textBoxName")!;
                name.Text.Should().Be("元の名前");
                Restore(item);
                name.Text.Should().Be("書きかけの名前");
                item.Close();
            });
            Find<Button>(form, RestoreButton)!.Visible.Should().BeTrue("子の画面を閉じただけでは親の内容は変わらない");
        });
    });

    [WindowsUiFact]
    public void スケジュールの追加は最上位を閉じても残り開き直して保存できる() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var original = new SchedulerData();
        using (var form = new SchedulerConfigForm(original, draft))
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

        using var reopened = new SchedulerConfigForm(original, draft);
        Operate(reopened, () =>
        {
            Find<ListBox>(reopened, "listBoxItems")!.Items.Count.Should().Be(0);
            Restore(reopened);
            reopened.AcceptButton!.PerformClick();
        });
        var saved = reopened.Value.Items.Should().ContainSingle().Which;
        saved.Name.Should().Be("朝の予定");
        saved.Schedules.Should().ContainSingle().Which.Times.Should().ContainSingle();
    });

    [WindowsUiFact]
    public void 子の画面の書きかけは親を登録した後も同じ対象にだけ戻る() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        using var form = new SchedulerConfigForm(new SchedulerData(), draft);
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
                    Find<Button>(task, RestoreButton).Should().BeNull("複製したタスクは別の対象である");
                    task.Close();
                });
                Find<ListBox>(item, "listBoxTasks")!.SelectedIndex = 0;
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Restore(task);
                    Find<TextBox>(task, "textBoxFileName")!.Text.Should().Be("書きかけ.exe");
                    task.Close();
                });
                Find<Button>(item, "buttonCancel")!.PerformClick();
            });

            OperateChild<SchedulerItemForm>(Find<Button>(form, "buttonEdit")!.PerformClick, item =>
            {
                OperateChild<SchedulerTaskForm>(Find<Button>(item, "buttonTaskEdit")!.PerformClick, task =>
                {
                    Restore(task);
                    Find<TextBox>(task, "textBoxFileName")!.Text.Should().Be("書きかけ.exe", "親を「閉じる」で閉じても子の書きかけは残る");
                    task.Close();
                });
                item.Close();
            });
        });
    });

    [WindowsUiFact]
    public void 設定と置換環境変数の書きかけも残る() => UiAcceptance.Run(() =>
    {
        var draft = new DraftNode();
        var config = new Config { ReplaceEnv = ["LC_TEST_ENV"] };
        using (var form = new ConfigForm(config, new ButtonLauncherData(), draft))
        {
            Operate(form, () =>
            {
                Find<NumericUpDown>(form, "numericUpDown1")!.Value = 5;
                OperateChild<EnvConfigForm>(((Button)Find<GroupBox>(form, "groupBox4")!.Controls["button1"]!).PerformClick, env =>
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
            Find<NumericUpDown>(reopened, "numericUpDown1")!.Value.Should().NotBe(5);
            Restore(reopened);
            Find<NumericUpDown>(reopened, "numericUpDown1")!.Value.Should().Be(5);
            OperateChild<EnvConfigForm>(((Button)Find<GroupBox>(reopened, "groupBox4")!.Controls["button1"]!).PerformClick, env =>
            {
                Find<ListBox>(env, "listBox2")!.Items.Cast<string>().Should().Equal("LC_TEST_ENV");
                Restore(env);
                Find<ListBox>(env, "listBox2")!.Items.Cast<string>().Should().BeEmpty();
                env.AcceptButton!.PerformClick();
            });
            reopened.AcceptButton!.PerformClick();
        });
        reopened.ButtonColumns.Should().Be(5);
        reopened.Config.ReplaceEnv.Should().BeEmpty();
        config.ReplaceEnv.Should().Equal("LC_TEST_ENV");
    });

    [WindowsUiFact]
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

    const string RestoreButton = "buttonRestoreDraft";

    static void Restore(Form form)
    {
        var button = Find<Button>(form, RestoreButton)!;
        button.PerformClick();
        button.Visible.Should().BeFalse("戻した後は押す必要がない");
    }

    static T? Find<T>(Form form, string name) where T : Control => form.Controls.Find(name, true).OfType<T>().SingleOrDefault();

    static void CloseForm(Form form, CloseBy closeBy)
    {
        switch (closeBy)
        {
            case CloseBy.TitleBarClose:
                form.Close();
                break;
            case CloseBy.Escape:
                UiAcceptance.PreProcessShortcut(Find<Button>(form, "buttonCancel")!, Keys.Escape);
                break;
            case CloseBy.CloseButton:
                Find<Button>(form, "buttonCancel")!.PerformClick();
                break;
        }
    }

    static DialogResult Operate(Form form, Action operate)
    {
        UiAcceptance.InspectDialog(form, operate);
        return form.DialogResult;
    }
}
