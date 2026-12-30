using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[CollectionDefinition("ApplicationState", DisableParallelization = true)]
public sealed class ApplicationStateCollection { }

[Collection("ApplicationState")]
public sealed class ApplicationStateTests
{
    [WindowsUiFact]
    public void 再読込後のボタン画面が持つタブへの編集と移動を保存できる()
    {
        RunWithHost((host, baseName) =>
        {
            host.ButtonLauncherData.Tabs.Add(new ButtonTab { Name = "移動元" });
            host.ButtonLauncherData.Tabs.Add(new ButtonTab { Name = "移動先" });
            host.ButtonLauncherData.Save(host.ReportSaveFailure, baseName).Should().BeTrue();
            using var menu = new ContextMenuStrip();
            using var form = new ButtonLauncherForm(host, menu);
            var tabs = form.Controls.OfType<TabControl>().Single();
            var source = (ButtonTab)tabs.TabPages[0].Tag!;
            var destination = (ButtonTab)tabs.TabPages[1].Tag!;
            host.Reload();

            source.SetButton(0, 0, new ButtonEntry { Name = "編集", FileName = "a.exe" });
            source.GetButton(0, 0)!.Param = "編集内容";
            ButtonLauncherPresenter.SwapButtons(source, 0, 0, destination, 0, 0, source.GetButton(0, 0)!);
            var deleted = ButtonLauncherPresenter.DeleteTab(host.ButtonLauncherData,
                host.ButtonLauncherData.Tabs.IndexOf(source));
            deleted.Success.Should().BeTrue();
            var toolbar = form.Controls.OfType<ToolStrip>().Single();
            toolbar.Items["lockButton"]!.PerformClick();

            var saved = ButtonLauncherData.Load(baseName).Value;
            saved.Tabs.Should().ContainSingle().Which.Name.Should().Be("移動先");
            saved.Tabs[0].GetButton(0, 0)!.Param.Should().Be("編集内容");
        });
    }

    [WindowsUiFact]
    public void 起動の途中で送るから登録したコマンドも一覧に入る() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HideFirst = true, HotKey = "" });
        // 一覧の後に読むメモを壊し、読込失敗の案内が開いている間に登録する。 pyfltr: allow-comment
        File.WriteAllText(data.BaseName + ".memo.cfg", "<MemoData>");
        ApplicationHostForm? host = null;
        bool added = false;
        UiAcceptance.CloseMessageBox(() => host = new ApplicationHostForm(data.BaseName), () =>
            added = CommandList.AddAndSave(new Command { Name = "追加", FileName = "a.exe" }, _ => { }, _ => { }, data.BaseName));
        using (host)
        {
            added.Should().BeTrue();
            host!.CommandList.Commands.Should().ContainSingle().Which.Name.Should().Be("追加");
            host.Close();
        }
    });

    [WindowsUiFact]
    public void 起動の途中で一覧を読めなくなったら案内し読めていた一覧を保つ() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HideFirst = true, HotKey = "" });
        data.Write(".cmd.cfg", new CommandList { Commands = [new Command { Name = "登録済み", FileName = "a.exe" }] });
        File.WriteAllText(data.BaseName + ".memo.cfg", "<MemoData>");
        ApplicationHostForm? host = null;
        FileStream? otherReader = null;
        try
        {
            UiAcceptance.AnswerConfirm(accept: false, () => UiAcceptance.CloseMessageBox(
                () => host = new ApplicationHostForm(data.BaseName),
                () => otherReader = new FileStream(data.BaseName + ".cmd.cfg", FileMode.Open, FileAccess.Read, FileShare.None)));
            host!.CommandList.Commands.Should().ContainSingle().Which.Name.Should().Be("登録済み");
        }
        finally
        {
            otherReader?.Dispose();
            host?.Close();
            host?.Dispose();
        }
    });

    [WindowsUiFact]
    public void 再読込で両コマンド画面を更新し保持した編集参照を保存できる()
    {
        RunWithHost((host, baseName) =>
        {
            var commands = host.CommandList;
            var buttons = host.ButtonLauncherData;
            var retained = new Command { Name = "保持", FileName = "a.exe" };
            commands.Add(retained);
            commands.Save(host.ReportSaveFailure, baseName).Should().BeTrue();
            host.RefreshCommandLauncherFormCommandList();
            using var management = new CommandManagementForm(host);
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();

            CommandList.AddAndSave(new Command { Name = "追加", FileName = "b.exe" },
                _ => Assert.Fail("登録の保存失敗"), _ => Assert.Fail("登録の読込失敗"), baseName)
                .Should().BeTrue();
            host.Reload();

            host.CommandList.Should().BeSameAs(commands);
            host.ButtonLauncherData.Should().BeSameAs(buttons);
            foreach (var form in new Form[] { launcher, management })
            {
                var list = form.Controls.Find("listView1", true).OfType<ListView>().Single();
                list.Items.Cast<ListViewItem>().Select(item => ((Command)item.Tag!).Name)
                    .Should().BeEquivalentTo("保持", "追加");
            }
            retained.Param = "編集後";
            host.SaveEditedCommand(retained).Should().BeTrue();
            CommandList.Load(baseName).Value.Commands.Single(command => command.Name == "保持")
                .Param.Should().Be("編集後");
        });
    }

    [WindowsUiFact]
    public void 再読込前に常駐側で保存しても送るの登録が残る()
    {
        RunWithHost((host, baseName) =>
        {
            var edited = new Command { Name = "a" };
            var removed = new Command { Name = "d" };
            host.AddCommand(edited).Should().BeTrue();
            host.AddCommand(removed).Should().BeTrue();
            Register("b");
            edited.Name = "aa";
            host.SaveEditedCommand(edited).Should().BeTrue();
            Check("aa", "b", "d");
            Register("d");
            host.DeleteCommands([removed]).Should().BeTrue();
            Check("aa", "b", "d");
            Register("c");
            host.AddCommand(new Command { Name = "e" }).Should().BeTrue();
            Check("aa", "b", "c", "d", "e");

            void Register(string name) => CommandList.AddAndSave(new Command { Name = name },
                _ => Assert.Fail(), _ => Assert.Fail(), baseName).Should().BeTrue();

            void Check(params string[] names)
            {
                CommandList.Load(baseName).Value.Commands.Select(c => c.Name).Should().Equal(names);
                host.CommandList.Commands.Select(c => c.Name).Should().Equal(names);
            }
        });
    }

    [WindowsUiFact]
    public void 終了準備でメモと設定の遅延保存を確定しウィンドウハンドルを削除する()
    {
        RunWithHost((host, baseName) =>
        {
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();
            launcher.Show();
            launcher.Location = new Point(80, 90);
            host.ShowHideMemo();
            var memo = host.OwnedForms.OfType<MemoForm>().Single();
            var tabs = memo.Controls.OfType<TabControl>().Single();
            var textBox = tabs.SelectedTab!.Controls.OfType<RichTextBox>().Single();
            textBox.Text = "終了直前の本文";

            host.PrepareShutdown();

            MemoData.Load(baseName).Value.Tabs[0].Text.Should().Be("終了直前の本文");
            Config.Load(baseName).Value.WindowPos.Should().Be(DpiScaler.ToLogical(new Point(80, 90), launcher.DeviceDpi));
            Data.Load(baseName).Value.WindowHandle.Should().Be(0);
            host.PrepareShutdown();
            Data.Load(baseName).Value.WindowHandle.Should().Be(0);
        });
    }

    [WindowsUiFact]
    public void 保存の失敗が続く間も手動の保存は毎回通知し自動の保存は一回だけ通知する() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HideFirst = true, HotKey = "", MemoHotKey = "" });
        data.Write(".sch.cfg", new SchedulerData { Items = [new SchedulerItem { Name = "識別子のない予定" }] });
        Block(".sch.cfg");
        ApplicationHostForm? created = null;
        UiAcceptance.CloseMessageBox(() => created = new ApplicationHostForm(data.BaseName));
        using var host = created!;
        try
        {
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();
            // 案内が2つ続けて開くと、2つ目は閉じられず試験が時間切れで失敗する。 pyfltr: allow-comment
            void SaveSchedule() => UiAcceptance.OperateChild<SchedulerConfigForm>(
                () => launcher.ContextMenuStrip!.Items["スケジューラー設定SToolStripMenuItem"]!.PerformClick(),
                form => form.AcceptButton!.PerformClick());
            NotifiesTwice(SaveSchedule);
            Unblock(".sch.cfg");
            SaveSchedule();
            Block(".sch.cfg");
            NotifiesTwice(SaveSchedule);
            Unblock(".sch.cfg");
            SaveSchedule();

            var command = new Command { Name = "追加", FileName = "a.exe" };
            var removed = new Command { Name = "削除", FileName = "b.exe" };
            Block(".cmd.cfg");
            UiAcceptance.CloseMessageBox(() => host.AddCommand(command).Should().BeFalse());
            UiAcceptance.CloseMessageBox(() => host.AddCommand(removed).Should().BeFalse());
            NotifiesTwice(() => host.SaveEditedCommand(command).Should().BeFalse());
            UiAcceptance.CloseMessageBox(() => host.DeleteCommands([removed]).Should().BeFalse());
            Unblock(".cmd.cfg");
            host.SaveEditedCommand(command).Should().BeTrue();
            CommandList.Load(data.BaseName).Value.Commands.Should().ContainSingle().Which.Name.Should().Be("追加");

            launcher.ShowWindow();
            launcher.FlushPendingSave();
            void Move()
            {
                launcher.Left += 10;
                launcher.FlushPendingSave();
            }
            void SaveConfig() => UiAcceptance.OperateChild<ConfigForm>(host.ShowConfigDialog,
                form => form.AcceptButton!.PerformClick());
            Block(".cfg");
            UiAcceptance.CloseMessageBox(Move);
            Move();
            NotifiesTwice(SaveConfig);
            Move();
            Unblock(".cfg");
            SaveConfig();
        }
        finally
        {
            host.Close();
        }

        void Block(string extension) => Directory.CreateDirectory(data.BaseName + extension + ".tmp");

        void Unblock(string extension) => Directory.Delete(data.BaseName + extension + ".tmp");

        static void NotifiesTwice(Action save)
        {
            UiAcceptance.CloseMessageBox(save);
            UiAcceptance.CloseMessageBox(save);
        }
    });

    static void RunWithHost(Action<ApplicationHostForm, string> action) => UiAcceptance.Run(() =>
    {
        string directory = Path.Combine(Path.GetTempPath(), "lc_host_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string baseName = Path.Combine(directory, "data");
            new Config
            {
                HideFirst = true,
                TrayIcon = false,
                HotKey = "",
                MemoHotKey = "",
                ReplaceEnv = [],
                WindowHideNoActive = false,
            }.Save(_ => Assert.Fail("初期設定の保存失敗"), baseName).Should().BeTrue();
            using var host = new ApplicationHostForm(baseName);
            try
            {
                action(host, baseName);
            }
            finally
            {
                host.PrepareShutdown();
                host.Close();
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    });
}
