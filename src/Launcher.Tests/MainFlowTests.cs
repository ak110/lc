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
    [Fact]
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

    [InteractiveInputFact]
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

    [InteractiveInputFact]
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

    [InteractiveInputFact]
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

    [InteractiveInputFact]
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

    [Fact]
    public void 予定の時刻にプログラムを起動し確認した時刻を残す()
    {
        using var probe = new LaunchProbe();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
        var now = clock.GetLocalNow().DateTime;
        var scheduled = now.AddMinutes(-1);
        Run(new Config(), async (_, baseName) =>
        {
            await WaitUntil(() => probe.ReadRuns().Length > 0, "プログラムが起動する");
            await WaitUntil(() => Data.Load(baseName).Value.SchedulerLastCheckTime == now, "再起動しても同じ予定を繰り返さないよう時刻を残す");
            probe.ReadRuns().Should().Equal("scheduled");
        }, clock, data =>
        {
            data.Write(".dat", new Data { SchedulerLastCheckTime = now.AddMinutes(-2) });
            data.Write(".sch.cfg", new SchedulerData
            {
                Items = [new SchedulerItem
                {
                    Id = "起動の予定",
                    SleepTimeMs = 0,
                    Schedules = [new Schedule { Times = [new HourMinute(scheduled.Hour, scheduled.Minute)] }],
                    Tasks = [new SchedulerTask { FileName = probe.FileName, Param = "scheduled", Show = WindowStyle.Hidden }],
                }],
            });
        });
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
