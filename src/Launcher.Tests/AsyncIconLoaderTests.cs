using FluentAssertions;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

public sealed class AsyncIconLoaderTests
{
    [Theory]
    [InlineData("購読なし")]
    [InlineData("取得中に解除")]
    [InlineData("購読継続")]
    public void アイコンは受け取り先があるときだけ受信側に解放を任せる(string scenario)
    {
        using var icon = (Icon)SystemIcons.Application.Clone();
        using var started = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        using var nextStarted = new ManualResetEventSlim();
        using var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (name, _) =>
        {
            if (name == "next.exe")
            {
                nextStarted.Set();
                return null;
            }
            started.Set();
            return resume.Wait(TimeSpan.FromSeconds(10)) ? icon : null;
        });
        Icon? received = null;
        void Receive(object? sender, IconLoadedEventArgs e)
        {
            if (e.FileName == "test.exe") received = e.Icon;
        }

        if (scenario != "購読なし") loader.IconLoaded += Receive;
        loader.Load("test.exe", true, null);
        started.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        if (scenario == "取得中に解除") loader.IconLoaded -= Receive;
        resume.Set();
        loader.Load("next.exe", true, null);
        nextStarted.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();

        if (scenario == "購読継続")
        {
            received.Should().BeSameAs(icon);
            using var bitmap = icon.ToBitmap();
            bitmap.Size.Should().Be(icon.Size);
        }
        else
        {
            received.Should().BeNull();
            Assert.Throws<ObjectDisposedException>(() => icon.Handle);
        }
    }

    [Fact]
    public void Clear後にLoad可能()
    {
        using var loader = new AsyncIconLoader(workerCount: 1);
        List<IconLoadedEventArgs> receivedEvents = [];
        loader.IconLoaded += (s, e) => receivedEvents.Add(e);

        loader.Load("dummy.exe", true, "arg1");
        loader.Clear();
        loader.Load("dummy2.exe", false, "arg2");
        loader.Clear();
    }

    [Fact]
    public void Clearで世代番号がインクリメントされる()
    {
        using var loader = new AsyncIconLoader(workerCount: 1);

        int gen0 = loader.Generation;
        loader.Clear();
        int gen1 = loader.Generation;
        loader.Clear();
        int gen2 = loader.Generation;

        gen1.Should().Be(gen0 + 1);
        gen2.Should().Be(gen1 + 1);
    }

    [Fact]
    public void 複数回Clearしても例外が発生しない()
    {
        using var loader = new AsyncIconLoader(workerCount: 1);

        loader.Clear();
        loader.Clear();
        loader.Clear();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 取得中に終了すると通知も再試行もせずワーカーが終了する(bool fail)
    {
        using var started = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        Thread? worker = null;
        int attempts = 0;
        int notifications = 0;
        using var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (_, _) =>
        {
            worker = Thread.CurrentThread;
            attempts++;
            started.Set();
            if (!resume.Wait(TimeSpan.FromSeconds(10)) || fail) throw new FileLoadException();
            return null;
        });
        loader.IconLoaded += (_, _) => notifications++;
        loader.Load("first.exe", true, null);
        started.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        loader.Load("pending.exe", true, null);
        loader.Dispose();
        resume.Set();
        worker!.Join(TimeSpan.FromSeconds(5)).Should().BeTrue();
        attempts.Should().Be(1);
        notifications.Should().Be(0);
    }

    [Fact]
    public void Dispose後のLoadは無視される()
    {
        var loader = new AsyncIconLoader(workerCount: 1);
        loader.Dispose();

        loader.Load("test.exe", true, null);
    }

    [Fact]
    public void 複数回Disposeしても例外が発生しない()
    {
        var loader = new AsyncIconLoader(workerCount: 1);
        loader.Dispose();
        loader.Dispose();
    }

    [Fact]
    public void IconLoadedイベントに世代番号が含まれる()
    {
        using var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (_, _) => null);
        using var done = new ManualResetEventSlim();
        List<IconLoadedEventArgs> events = [];
        loader.IconLoaded += (s, e) =>
        {
            events.Add(e);
            done.Set();
        };

        int gen = loader.Generation;
        loader.Load("test.exe", true, "test");

        done.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue("イベントが発火されるべき");

        events.Should().ContainSingle();
        events[0].Generation.Should().Be(gen);
    }

    [Fact]
    public void Clear後の古い世代のリクエストは新しい世代と一致しない()
    {
        using var loader = new AsyncIconLoader(workerCount: 1);

        int gen0 = loader.Generation;
        loader.Load("dummy.exe", true, "arg1");
        loader.Clear();
        int gen1 = loader.Generation;

        gen0.Should().NotBe(gen1);
    }

    [Fact]
    public void 大量のLoadとClearを繰り返しても例外が発生しない()
    {
        using var loader = new AsyncIconLoader(workerCount: 1);

        for (int i = 0; i < 100; i++)
        {
            loader.Load($"dummy{i}.exe", true, $"arg{i}");
        }
        loader.Clear();
        for (int i = 0; i < 100; i++)
        {
            loader.Load($"dummy{i}.exe", false, $"arg{i}");
        }
    }

    [Fact]
    public void 正常時はリトライなしで即座にイベント発火()
    {
        int callCount = 0;
        using var loader = new AsyncIconLoader(
            workerCount: 1,
            extractIcon: (_, _) =>
            {
                Interlocked.Increment(ref callCount);
                return null;
            });
        using var done = new ManualResetEventSlim();
        List<IconLoadedEventArgs> events = [];
        loader.IconLoaded += (s, e) =>
        {
            events.Add(e);
            done.Set();
        };

        loader.Load("test.exe", true, "arg");
        done.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue("イベントが発火されるべき");

        callCount.Should().Be(1);
        events.Should().ContainSingle();
    }

    [Fact]
    public void リトライにより最終的にアイコンが取得される()
    {
        int callCount = 0;
        using var loader = new AsyncIconLoader(
            workerCount: 1,
            extractIcon: (_, _) =>
            {
                int count = Interlocked.Increment(ref callCount);
                if (count == 1) throw new FileLoadException("1回目失敗");
                return null;
            });
        using var done = new ManualResetEventSlim();
        List<IconLoadedEventArgs> events = [];
        loader.IconLoaded += (s, e) =>
        {
            events.Add(e);
            done.Set();
        };

        loader.Load("test.exe", true, "arg");
        done.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue("イベントが発火されるべき");

        callCount.Should().Be(2);
        events.Should().ContainSingle();
    }

    [Fact]
    public void 最大リトライ回数超過でnullイベントが発火()
    {
        int callCount = 0;
        using var loader = new AsyncIconLoader(
            workerCount: 1,
            extractIcon: (_, _) =>
            {
                Interlocked.Increment(ref callCount);
                throw new FileLoadException("常に失敗");
            });
        using var done = new ManualResetEventSlim();
        List<IconLoadedEventArgs> events = [];
        loader.IconLoaded += (s, e) =>
        {
            events.Add(e);
            done.Set();
        };

        loader.Load("test.exe", true, "arg");
        done.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue("リトライ上限後にイベントが発火されるべき");

        callCount.Should().Be(3);
        events.Should().ContainSingle();
        events[0].Icon.Should().BeNull();
    }

    [Fact]
    public void 大量Load時に全件イベント発火される()
    {
        const int count = 50;
        using var loader = new AsyncIconLoader(
            workerCount: 4,
            extractIcon: (_, _) => null);
        using var allDone = new CountdownEvent(count);
        List<IconLoadedEventArgs> events = [];
        loader.IconLoaded += (s, e) =>
        {
            lock (events)
            {
                events.Add(e);
            }
            allDone.Signal();
        };

        for (int i = 0; i < count; i++)
        {
            loader.Load($"file{i}.exe", true, i);
        }

        allDone.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue("全件イベントが発火されるべき");
        events.Should().HaveCount(count);
    }

    [Fact]
    public void ワーカー数のカスタマイズ()
    {
        using var loader = new AsyncIconLoader(
            workerCount: 2,
            extractIcon: (_, _) => null);
        using var done = new ManualResetEventSlim();
        loader.IconLoaded += (s, e) => done.Set();

        loader.Load("test.exe", true, null);
        done.Wait(TimeSpan.FromSeconds(3)).Should().BeTrue("イベントが発火されるべき");
    }
}
