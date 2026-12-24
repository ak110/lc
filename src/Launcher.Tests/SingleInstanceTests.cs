using System.ComponentModel;
using System.Diagnostics;
using FluentAssertions;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class SingleInstanceTests
{
    [Fact]
    public void 終わった常駐の後は別のプロセスが見分けの印を開いたままでも次の常駐になれる()
    {
        string name = "lc-test-" + Guid.NewGuid().ToString("N");
        SingleInstance? sender = null;
        var before = new SingleInstance(name);
        before.FirstRun.Should().BeTrue();
        // 所有はスレッドごとに決まるため、別のプロセスの代わりに別のスレッドで開く。 pyfltr: allow-comment
        OnOtherThread(() => sender = new SingleInstance(name));
        using (sender)
        {
            sender!.FirstRun.Should().BeFalse("常駐が動いている");
            before.Dispose();
            bool firstRun = false;
            OnOtherThread(() =>
            {
                using var after = new SingleInstance(name);
                firstRun = after.FirstRun;
            });
            firstRun.Should().BeTrue("再起動した側が常駐になる");
        }
    }

    [Fact]
    public void 場所を読めないプロセスがあっても二重起動した側は例外を出さない()
    {
        string executable = Path.Combine(Environment.SystemDirectory, "csrss.exe");
        var processes = Process.GetProcessesByName("csrss");
        try
        {
            processes.Should().NotBeEmpty();
            foreach (var process in processes)
            {
                process.Invoking(target => target.MainModule).Should().Throw<Win32Exception>("管理者の権限でも場所を読めない");
            }
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
        FluentActions.Invoking(() => SingleInstance.SetActive(executable)).Should().NotThrow();
    }

    static void OnOtherThread(ThreadStart action)
    {
        var thread = new Thread(action);
        thread.Start();
        thread.Join();
    }
}
