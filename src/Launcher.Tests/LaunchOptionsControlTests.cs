using System.Xml.Serialization;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class LaunchOptionsControlTests
{
    [WindowsUiFact]
    public void コマンド編集で全表示形式と優先度を保存して再編集できる() => UiAcceptance.Run(() =>
    {
        foreach (var style in Enum.GetValues<WindowStyle>())
            foreach (var priority in Enum.GetValues<ProcessPriorityLevel>())
            {
                var command = new Command();
                using (var form = new EditCommandForm(command, "登録", new DraftNode()))
                {
                    UiAcceptance.InspectDialog(form, () =>
                    {
                        var options = form.Controls.OfType<LaunchOptionsControl>().Single();
                        options.WindowStyle = style;
                        options.Priority = priority;
                        form.AcceptButton!.PerformClick();
                    });
                }
                command.Show.Should().Be(style);
                command.Priority.Should().Be(priority);
                var restored = SaveAndLoad(command);
                using var reopened = new EditCommandForm(restored, "保存", new DraftNode());
                UiAcceptance.InspectDialog(reopened, () =>
                {
                    var options = reopened.Controls.OfType<LaunchOptionsControl>().Single();
                    options.WindowStyle.Should().Be(style);
                    options.Priority.Should().Be(priority);
                });
            }
    });

    [WindowsUiFact]
    public void 予定タスク編集で全表示形式と優先度を保存して再編集できる() => UiAcceptance.Run(() =>
    {
        foreach (var style in Enum.GetValues<WindowStyle>())
            foreach (var priority in Enum.GetValues<ProcessPriorityLevel>())
            {
                var task = new SchedulerTask { Type = SchedulerTaskType.Execute };
                using (var form = new SchedulerTaskForm(task, "登録", new DraftNode()))
                {
                    UiAcceptance.InspectDialog(form, () =>
                    {
                        var options = form.Controls.OfType<LaunchOptionsControl>().Single();
                        options.WindowStyle = style;
                        options.Priority = priority;
                        form.AcceptButton!.PerformClick();
                    });
                }
                task.Show.Should().Be(style);
                task.Priority.Should().Be(priority);
                var restored = SaveAndLoad(task);
                using var reopened = new SchedulerTaskForm(restored, "変更", new DraftNode());
                UiAcceptance.InspectDialog(reopened, () =>
                {
                    var options = reopened.Controls.OfType<LaunchOptionsControl>().Single();
                    options.WindowStyle.Should().Be(style);
                    options.Priority.Should().Be(priority);
                });
            }
    });

    [WindowsUiFact]
    public void 予定のメッセージを読み戻して再編集しても行が分かれる() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config());
        var task = new SchedulerTask { Type = SchedulerTaskType.MessageBox, Message = "前\r\n後" };
        var schedule = new SchedulerData { Items = [new() { Tasks = [task] }] };
        schedule.Save(_ => Assert.Fail(), data.BaseName).Should().BeTrue();
        var restored = SchedulerData.Load(data.BaseName).Value.Items.Single().Tasks.Single();
        using var form = new SchedulerTaskForm(restored, "変更", new DraftNode());
        UiAcceptance.InspectDialog(form, () =>
        {
            var box = form.Controls.OfType<TextBox>().Single(b => b.Multiline);
            box.Text.Should().Be("前\r\n後");
            box.GetLineFromCharIndex(box.TextLength - 1).Should().Be(1);
            UiAcceptance.PreProcessShortcut(form, Keys.Escape);
        });
    });

    static T SaveAndLoad<T>(T value)
    {
        string path = Path.GetTempFileName();
        try
        {
            var serializer = new XmlSerializer(typeof(T));
            using (var output = File.Create(path)) serializer.Serialize(output, value);
            using var input = File.OpenRead(path);
            return (T)serializer.Deserialize(input)!;
        }
        finally
        {
            File.Delete(path);
        }
    }
}
