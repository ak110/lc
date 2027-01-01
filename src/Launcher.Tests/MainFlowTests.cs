using System.Diagnostics;
using System.Runtime.InteropServices;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

// 偽の部品に替えると、つなぎの不具合を見逃す。実際の入力から実際のプログラムやファイルまで通す。 pyfltr: allow-comment
[Collection("UI受入")]
public sealed class MainFlowTests
{
    [WindowsUiFact]
    public void コマンド型で入力した引数は登録済みの引数に続けてプログラムへ届く() => Run(new Config(), async (host, _) =>
    {
        using var probe = new LaunchProbe();
        host.CommandList.Add(ProbeCommand(probe, "registered"));
        host.RefreshCommandLauncherFormCommandList();
        var launcher = CommandLauncher(host);
        launcher.ShowWindow();
        Find<TextBox>(launcher, "textBox1").Text = $"{LaunchProbe.Name} typed";
        Find<Button>(launcher, "button1").PerformClick();

        await WaitUntil(() => probe.ReadRuns().Length > 0, "プログラムが起動する");
        probe.ReadRuns().Should().Equal("registered typed");
    });

    [WindowsUiFact]
    public void 最後のコマンドを削除しても空欄で設定を開けて入力すると登録画面を開ける() => Run(new Config(), async (host, _) =>
    {
        var launcher = CommandLauncher(host);
        launcher.ShowWindow();
        var input = Find<TextBox>(launcher, "textBox1");
        await WaitUntil(() => launcher.ActiveControl == input, "入力欄にフォーカスが移る");
        var list = Find<ListView>(launcher, "listView1");
        var accept = Find<Button>(launcher, "button1");
        var cancel = Find<Button>(launcher, "button2");

        var command = new Command { Name = "sample", FileName = "sample.exe" };
        host.AddCommand(command).Should().BeTrue();
        list.Items.Count.Should().Be(1);
        var window = new Launcher.Win32.WindowHelper(input.Handle);
        const int WM_CHAR = 0x0102;
        window.SendMessage(WM_CHAR, 's', 1);
        host.RefreshCommandLauncherFormCommandList();
        input.SelectedText.Should().Be("ample");
        host.DeleteCommands([command]).Should().BeTrue();
        list.Items.Count.Should().Be(0);
        input.Text.Should().Be("s");
        accept.Text.Should().Be("追加");
        UiAcceptance.OperateChild<EditCommandForm>(() => UiAcceptance.PreProcessShortcut(input, Keys.Enter),
            form =>
            {
                Find<TextBox>(form, "textBox1").Text.Should().Be("s");
                form.CancelButton!.PerformClick();
            });
        window.SendMessage(WM_CHAR, '\b', 1);
        input.Text.Should().BeEmpty();

        host.AddCommand(command).Should().BeTrue();
        list.Items.Count.Should().Be(1);
        host.DeleteCommands([command]).Should().BeTrue();
        list.Items.Count.Should().Be(0);
        accept.Text.Should().Be("設定");
        cancel.Text.Should().Be("隠す");
        UiAcceptance.OperateChild<ConfigForm>(() => UiAcceptance.PreProcessShortcut(input, Keys.Enter),
            form => form.CancelButton!.PerformClick());

        input.Text = "new";
        input.Select(2, 1);
        host.RefreshCommandLauncherFormCommandList();
        input.SelectedText.Should().Be("w");
        accept.Text.Should().Be("追加");
        cancel.Text.Should().Be("消去");
        UiAcceptance.OperateChild<EditCommandForm>(() => UiAcceptance.PreProcessShortcut(input, Keys.Enter),
            form =>
            {
                Find<TextBox>(form, "textBox1").Text.Should().Be("new");
                form.CancelButton!.PerformClick();
            });

        UiAcceptance.PreProcessShortcut(input, Keys.Escape);
        input.Text.Should().BeEmpty();
        launcher.Visible.Should().BeTrue();
        UiAcceptance.PreProcessShortcut(input, Keys.Escape);
        launcher.Visible.Should().BeFalse();
    });

    [WindowsUiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Backspaceで手動選択した部分だけを消し全選択なら空欄の操作に戻る(bool registered) => Run(new Config(), async (host, _) =>
    {
        var launcher = CommandLauncher(host);
        launcher.ShowWindow();
        var input = Find<TextBox>(launcher, "textBox1");
        await WaitUntil(() => launcher.ActiveControl == input, "入力欄にフォーカスが移る");
        var window = new Launcher.Win32.WindowHelper(input.Handle);
        const int WM_CHAR = 0x0102;
        if (registered)
        {
            host.CommandList.Add(new Command { Name = "sample", FileName = "sample.exe" });
            host.RefreshCommandLauncherFormCommandList();
            window.SendMessage(WM_CHAR, 's', 1);
            input.SelectedText.Should().Be("ample");
            window.SendMessage(WM_CHAR, '\b', 1);
            input.Text.Should().BeEmpty();

            window.SendMessage(WM_CHAR, 's', 1);
            const int WM_KEYDOWN = 0x0100;
            window.SendMessage(WM_KEYDOWN, (int)Keys.End, 1);
            input.SelectionLength.Should().Be(0);
            input.Select(1, 5);
            window.SendMessage(WM_CHAR, '\b', 1);
            input.Text.Should().Be("sample");
            input.SelectedText.Should().Be("ample");
        }

        input.Text = "abcdef";
        input.Select(1, 5);
        window.SendMessage(WM_CHAR, '\b', 1);
        input.Text.Should().Be("a");
        var list = Find<ListView>(launcher, "listView1");
        list.Items.Count.Should().Be(registered ? 1 : 0);
        if (registered) list.Items[0].Text.Should().Be("sample");
        Find<Button>(launcher, "button1").Text.Should().Be(registered ? "実行" : "追加");
        Find<Button>(launcher, "button2").Text.Should().Be("消去");

        input.Text = "amp";
        input.SelectAll();
        window.SendMessage(WM_CHAR, '\b', 1);
        input.Text.Should().BeEmpty();
        list.Items.Count.Should().Be(registered ? 1 : 0);
        Find<Button>(launcher, "button1").Text.Should().Be("設定");
        Find<Button>(launcher, "button2").Text.Should().Be("隠す");
        UiAcceptance.OperateChild<ConfigForm>(() => UiAcceptance.PreProcessShortcut(input, Keys.Enter),
            form => form.CancelButton!.PerformClick());
        UiAcceptance.PreProcessShortcut(input, Keys.Escape);
        launcher.Visible.Should().BeFalse();
    });

    [WindowsUiFact]
    public void 空欄で一覧と入力欄を移ると実行と設定が切り替わる() => Run(new Config(), async (host, _) =>
    {
        using var probe = new LaunchProbe();
        var launcher = CommandLauncher(host);
        launcher.ShowWindow();
        var input = Find<TextBox>(launcher, "textBox1");
        var list = Find<ListView>(launcher, "listView1");
        var accept = Find<Button>(launcher, "button1");
        list.Select();
        accept.Text.Should().Be("追加");
        input.Select();
        accept.Text.Should().Be("設定");

        host.CommandList.Add(ProbeCommand(probe, "selected"));
        host.RefreshCommandLauncherFormCommandList();
        list.Select();
        list.Items[0].Selected = true;
        accept.Text.Should().Be("実行");
        input.Select();
        accept.Text.Should().Be("設定");
        UiAcceptance.OperateChild<ConfigForm>(() => UiAcceptance.PreProcessShortcut(input, Keys.Enter),
            form => form.CancelButton!.PerformClick());
        list.Select();
        list.Items[0].Selected = true;
        accept.Text.Should().Be("実行");
        UiAcceptance.PreProcessShortcut(list, Keys.Enter);
        await WaitUntil(() => probe.ReadRuns().Length > 0, "選択したコマンドが起動する");
        probe.ReadRuns().Should().Equal("selected");
    });

    [WindowsUiFact]
    public void 修飾キーを押したままホットキーを続けて押すとコマンド型の表示と非表示が切り替わる() =>
        Run(new Config { HotKey = "Ctrl+Shift+F11" }, async (host, _) =>
        {
            var launcher = CommandLauncher(host);
            await WithControlShift(async () =>
            {
                Tap(Keys.F11);
                await WaitUntil(() => launcher.Visible, "1回目で表示する");
                Tap(Keys.F11);
                await WaitUntil(() => !launcher.Visible, "2回目で隠す");
            });
        });

    [WindowsUiFact]
    public void メモのホットキーで開いて書いた本文は閉じなくてもファイルへ残る() =>
        Run(new Config { MemoHotKey = "Ctrl+Shift+F12" }, async (host, baseName) =>
        {
            await WithControlShift(async () =>
            {
                Tap(Keys.F12);
                await WaitUntil(() => host.OwnedForms.OfType<MemoForm>().Any(form => form.Visible), "メモが開く");
            });
            var memo = host.OwnedForms.OfType<MemoForm>().Single();
            memo.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<RichTextBox>().Single().Text = "残したい本文";

            string file = MemoData.Store.FileName(baseName);
            await WaitUntil(() => File.Exists(file) && File.ReadAllText(file).Contains("残したい本文", StringComparison.Ordinal), "自動で保存する");
        });

    [WindowsUiFact]
    public void 左を押したまま右を押すとボタン型が開き押したボタンのプログラムが起動する() =>
        Run(new Config { ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight }, async (host, _) =>
        {
            using var probe = new LaunchProbe();
            host.ButtonLauncherData.Tabs[0].SetButton(0, 1, ButtonEntry.FromCommand(ProbeCommand(probe, "button"), 0, 1));
            var launcher = host.OwnedForms.OfType<ButtonLauncherForm>().Single();

            // 押下がほかのアプリへ届かないよう、カーソルの下に試験の画面を置く。 pyfltr: allow-comment
            var original = Cursor.Position;
            using var cover = new Form { TopMost = true, StartPosition = FormStartPosition.CenterScreen, Size = new Size(200, 200) };
            cover.Show();
            try
            {
                Cursor.Position = cover.PointToScreen(new Point(cover.ClientSize.Width / 2, cover.ClientSize.Height / 2));
                mouse_event(LeftDown, 0, 0, 0, 0);
                mouse_event(RightDown, 0, 0, 0, 0);
                mouse_event(RightUp, 0, 0, 0, 0);
                mouse_event(LeftUp, 0, 0, 0, 0);
                await WaitUntil(() => launcher.Visible, "ボタン型が開く");
            }
            finally
            {
                Cursor.Position = original;
            }

            var grid = launcher.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
            ((Button)grid.GetControlFromPosition(column: 1, row: 0)!).PerformClick();
            await WaitUntil(() => probe.ReadRuns().Length > 0, "プログラムが起動する");
            probe.ReadRuns().Should().Equal("button");
        });

    [WindowsUiFact]
    public void 設定画面で変えたホットキーはファイルへ残り再起動しなくても使える() => Run(new Config(), async (host, baseName) =>
    {
        UiAcceptance.OperateChild<ConfigForm>(host.ShowConfigDialog, form =>
        {
            Find<CheckBox>(form, "checkBox1").Checked = true;
            Find<CheckBox>(form, "checkBox3").Checked = true;
            Find<ComboBox>(form, "comboBox1").SelectedItem = "F11";
            form.AcceptButton!.PerformClick();
        });

        Config.Load(baseName).Value.HotKey.Should().Be("Ctrl+Shift+F11");
        await WithControlShift(async () =>
        {
            Tap(Keys.F11);
            await WaitUntil(() => CommandLauncher(host).Visible, "変えたホットキーで表示する");
        });
    });

    [WindowsUiFact]
    public void スケジューラーのテスト実行中に編集しても各回が押した時の通知を使う() =>
        Run(new Config(), async (_, _) =>
        {
            var item = new SchedulerItem
            {
                SleepTimeMs = 0,
                Tasks = [
                    new SchedulerTask { Type = SchedulerTaskType.BalloonTip, Message = "開始" },
                    new SchedulerTask { Type = SchedulerTaskType.MessageBox, Message = "編集前" },
                ],
            };
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var resume = new ManualResetEventSlim();
            var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();
            using var form = new SchedulerItemForm(item, "変更", new DraftNode(),
                showBalloonTip: (_, _) =>
                {
                    if (started.TrySetResult() && !resume.Wait(TimeSpan.FromSeconds(40)))
                        messages.Enqueue("再開待ちが時間切れ");
                },
                showMessageBox: (_, message) => messages.Enqueue(message));
            form.Show();
            var run = Find<Button>(form, "buttonTaskTest");
            run.PerformClick();
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                Find<ListBox>(form, "listBoxTasks").SelectedIndex = 1;
                UiAcceptance.OperateChild<SchedulerTaskForm>(Find<Button>(form, "buttonTaskEdit").PerformClick, editor =>
                {
                    Find<TextBox>(editor, "textBoxMessage").Text = "編集後";
                    editor.AcceptButton!.PerformClick();
                });
                run.PerformClick();
                await WaitUntil(() => !messages.IsEmpty, "先の実行を待たずに次の通知が届く");
            }
            finally
            {
                resume.Set();
            }
            await WaitUntil(() => messages.Count >= 2, "先の実行の通知も届く");
            messages.Should().Equal("編集後", "編集前");
        });

    [WindowsUiTheory]
    [InlineData(ScheduleTimeType.SpecificTimes)]
    [InlineData(ScheduleTimeType.Interval)]
    public void 時計を戻しても同じ予定は一度だけ起動し翌日も実行する(ScheduleTimeType timeType)
    {
        using var probe = new LaunchProbe();
        var start = new DateTimeOffset(2026, 1, 10, 9, 0, 0, TimeSpan.Zero);
        var clock = new SchedulerClock(start);
        var now = start.DateTime;
        Run(new Config(), async (_, baseName) =>
        {
            await WaitUntil(() => probe.ReadRuns().Length > 0, "プログラムが起動する");
            await WaitUntil(() => Data.Load(baseName).Value.SchedulerLastCheckTime == now, "再起動しても同じ予定を繰り返さないよう時刻を残す");
            probe.ReadRuns().Should().Equal("scheduled");

            clock.Set(start.AddHours(-1));
            await WaitUntil(() => clock.WasRead, "戻した時刻で予定を確認する");
            Data.Load(baseName).Value.SchedulerLastCheckTime.Should().Be(now);

            clock.Set(start.AddSeconds(10));
            await WaitUntil(() => Data.Load(baseName).Value.SchedulerLastCheckTime == now.AddSeconds(10), "同じ予定の時刻を再び通過する");
            probe.ReadRuns().Should().Equal("scheduled");

            clock.Set(start.AddDays(1));
            await WaitUntil(() => probe.ReadRuns().Length >= 2, "翌日の予定を実行する");
            probe.ReadRuns().Should().Equal("scheduled", "scheduled");
        }, clock, data =>
        {
            data.Write(".dat", new Data { SchedulerLastCheckTime = now.AddMinutes(-2) });
            data.Write(".sch.cfg", new SchedulerData
            {
                Items = [new SchedulerItem
                {
                    Id = "起動の予定",
                    SleepTimeMs = 0,
                    Schedules = [new Schedule
                    {
                        TimeType = timeType,
                        Times = [new HourMinute(9, 0)],
                        TimeIntervalStart = new(8, 0),
                        TimeIntervalEnd = new(9, 0),
                        TimeIntervalMinutes = 60,
                    }],
                    Tasks = [new SchedulerTask { FileName = probe.FileName, Param = "scheduled", Show = WindowStyle.Hidden }],
                }],
            });
        });
    }

    sealed class SchedulerClock(DateTimeOffset now) : TimeProvider
    {
        public bool WasRead { get; private set; }
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public void Set(DateTimeOffset value)
        {
            now = value;
            WasRead = false;
        }

        public override DateTimeOffset GetUtcNow()
        {
            WasRead = true;
            return now;
        }
    }

    static Command ProbeCommand(LaunchProbe probe, string param) =>
        new() { Name = LaunchProbe.Name, FileName = probe.FileName, Param = param, Show = WindowStyle.Hidden };

    static CommandLauncherForm CommandLauncher(ApplicationHostForm host) => host.OwnedForms.OfType<CommandLauncherForm>().Single();

    static T Find<T>(Form form, string name) where T : Control => form.Controls.Find(name, true).OfType<T>().Single();

    static void Run(Config config, Func<ApplicationHostForm, string, Task> operate,
        TimeProvider? clock = null, Action<UiHostData>? prepare = null) => UiAcceptance.Run(() =>
    {
        config.TrayIcon = false;
        config.HideFirst = true;
        config.WindowHideNoActive = false;
        if (config.HotKey == new Config().HotKey) config.HotKey = "";
        using var data = new UiHostData(config);
        prepare?.Invoke(data);
        using var host = new ApplicationHostForm(data.BaseName, schedulerCheckIntervalMilliseconds: 50, schedulerTimeProvider: clock);
        using var context = new ApplicationContext();
        Task? operation = null;
        using var timer = new System.Windows.Forms.Timer { Interval = 1 };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            operation = operate(host, data.BaseName);
            await operation.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            context.ExitThread();
        };
        try
        {
            host.Show();
            timer.Start();
            Application.Run(context);
            operation!.GetAwaiter().GetResult();
        }
        finally
        {
            host.Close();
        }
    });

    static async Task WaitUntil(Func<bool> condition, string because)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            elapsed.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20), because);
            await Task.Delay(10);
        }
    }

    static async Task WithControlShift(Func<Task> press)
    {
        try
        {
            keybd_event(LeftControl, 0, 0, 0);
            keybd_event(LeftShift, 0, 0, 0);
            await press();
        }
        finally
        {
            keybd_event(LeftShift, 0, KeyUp, 0);
            keybd_event(LeftControl, 0, KeyUp, 0);
        }
    }

    static void Tap(Keys key)
    {
        keybd_event((byte)key, 0, 0, 0);
        keybd_event((byte)key, 0, KeyUp, 0);
    }

    const byte LeftShift = 0xA0;
    const byte LeftControl = 0xA2;
    const uint KeyUp = 0x0002;
    const uint LeftDown = 0x0002;
    const uint LeftUp = 0x0004;
    const uint RightDown = 0x0008;
    const uint RightUp = 0x0010;

    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, uint flags, nint extraInfo);

    [DllImport("user32.dll")]
    static extern void mouse_event(uint flags, uint x, uint y, uint data, nint extraInfo);
}
