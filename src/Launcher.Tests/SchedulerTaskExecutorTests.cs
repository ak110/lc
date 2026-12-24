using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class SchedulerTaskExecutorTests
{
    [Fact]
    public void Execute_BalloonTipタスクでShowBalloonTipActionが呼ばれる()
    {
        string? capturedTitle = null;
        string? capturedMessage = null;
        var task = new SchedulerTask { Type = SchedulerTaskType.BalloonTip, Message = "テスト通知" };
        SchedulerTaskExecutor.Execute(task, (t, m) => { capturedTitle = t; capturedMessage = m; }, null);

        capturedTitle.Should().NotBeNull();
        capturedMessage.Should().Be("テスト通知");
    }

    [Fact]
    public void Execute_メッセージ内の環境変数が展開される()
    {
        string? capturedMessage = null;
        var task = new SchedulerTask { Type = SchedulerTaskType.BalloonTip, Message = "%USERNAME%" };
        SchedulerTaskExecutor.Execute(task, (_, m) => capturedMessage = m, null);

        capturedMessage.Should().NotBe("%USERNAME%");
        capturedMessage.Should().Be(Environment.GetEnvironmentVariable("USERNAME"));
    }
}
