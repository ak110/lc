using System.Diagnostics;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class SchedulerNotificationTests
{
    [WindowsUiFact]
    public void 予定の通知は閉じるまで次へ進まず表示中のホットキーでランチャーを隠さない() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            WindowTopMost = true,
            WindowHideNoActive = true,
        });
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
        var start = clock.GetLocalNow().DateTime;
        var scheduledTime = start.AddMinutes(-1);
        data.Write(".dat", new Data { SchedulerLastCheckTime = start.AddMinutes(-2) });
        data.Write(".sch.cfg", new SchedulerData
        {
            Items = [new SchedulerItem
            {
                Id = "同期通知受入",
                SleepTimeMs = 0,
                Schedules = [new Schedule
                {
                    TimeType = ScheduleTimeType.SpecificTimes,
                    Times = [new HourMinute(scheduledTime.Hour, scheduledTime.Minute)],
                }],
                Tasks = [
                    new SchedulerTask { Type = SchedulerTaskType.MessageBox, Message = "先の通知" },
                    new SchedulerTask { Type = SchedulerTaskType.MessageBox, Message = "後の通知" },
                ],
            }],
        });
        using var host = new ApplicationHostForm(data.BaseName, schedulerCheckIntervalMilliseconds: 50,
            schedulerTimeProvider: clock);
        using var context = new ApplicationContext();
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        var elapsed = Stopwatch.StartNew();
        var observed = new List<string>();
        var handled = new HashSet<NotificationForm>();
        bool overlapping = false;
        bool ownerMatches = true;
        bool topMost = true;
        bool tracking = true;
        bool launcherVisible = true;
        try
        {
            host.Show();
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();
            launcher.ShowWindow();
            timer.Tick += (_, _) =>
            {
                var notifications = Application.OpenForms.OfType<NotificationForm>().Where(form => form.Visible).ToArray();
                overlapping |= notifications.Length > 1;
                foreach (var notification in notifications)
                {
                    if (!handled.Add(notification)) continue;
                    tracking &= host.HasActiveNotifications;
                    ownerMatches &= ReferenceEquals(notification.Owner, launcher);
                    topMost &= notification.TopMost;
                    host.ShowHide();
                    launcherVisible &= launcher.Visible;
                    observed.Add(notification.Controls.Find("labelMessage", true).Single().Text);
                    notification.AcceptButton!.PerformClick();
                }
                if (observed.Count >= 2 && !host.HasActiveNotifications)
                    context.ExitThread();
                if (elapsed.Elapsed > TimeSpan.FromSeconds(30))
                    context.ExitThread();
            };
            timer.Start();
            Application.Run(context);
            observed.Should().Equal("先の通知", "後の通知");
            overlapping.Should().BeFalse();
            ownerMatches.Should().BeTrue();
            topMost.Should().BeTrue();
            tracking.Should().BeTrue();
            launcherVisible.Should().BeTrue();
            host.HasActiveNotifications.Should().BeFalse();
        }
        finally
        {
            host.Close();
        }
    });

    [WindowsUiFact]
    public void 実行状態ファイルがなければ起動した時刻から予定を確認する() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HotKey = "", HideFirst = true });
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
        using var host = new ApplicationHostForm(data.BaseName, schedulerTimeProvider: clock);
        try
        {
            Data.Load(data.BaseName).Value.SchedulerLastCheckTime.Should().Be(clock.GetLocalNow().DateTime);
        }
        finally
        {
            host.Close();
        }
    });

    [WindowsUiFact]
    public void 曜日が7個に足りない予定も編集画面で開き足りない曜日は選ばない() => UiAcceptance.Run(() =>
    {
        using var form = new ScheduleEditForm(new Schedule { Weekdays = [false, true] }, "変更", new DraftNode());

        string[] names = ["checkMon", "checkTue", "checkWed", "checkThu", "checkFri", "checkSat", "checkSun"];
        names.Where(name => ((CheckBox)form.Controls.Find(name, true).Single()).Checked).Should().Equal("checkTue");
    });
}
