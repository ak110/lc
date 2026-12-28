using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class SendToDraftsTests : IDisposable
{
    readonly string directory = Path.Combine(Path.GetTempPath(), "lc_drafts_" + Guid.NewGuid().ToString("N"));

    string BaseName => Path.Combine(directory, "data");

    public SendToDraftsTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, true);

    void Keep(string file, string name) =>
        SendToDrafts.Keep(file, new Command { Name = name }, BaseName).Should().BeTrue();

    [Fact]
    public void 書きかけはファイルごとに戻り捨てた分だけ消える()
    {
        Keep("a.exe", "古いa");
        Keep("b.exe", "b");
        Keep("A.EXE", "新しいa");
        var kept = SendToDrafts.Find("a.exe", BaseName);
        kept!.Command.Name.Should().Be("新しいa");

        SendToDrafts.Discard(kept, BaseName).Should().BeTrue();
        SendToDrafts.Find("a.exe", BaseName).Should().BeNull();
        SendToDrafts.Find("b.exe", BaseName)!.Command.Name.Should().Be("b");
    }

    [Fact]
    public void 書きかけは新しい20件だけ残る()
    {
        for (int i = 0; i <= 20; i++) Keep($"{i}.exe", $"{i}");
        SendToDrafts.Find("0.exe", BaseName).Should().BeNull();
        SendToDrafts.Find("1.exe", BaseName).Should().NotBeNull();
        SendToDrafts.Find("20.exe", BaseName).Should().NotBeNull();
    }

    [Fact]
    public void 壊れたファイルは無いものとして扱い次の書きかけで作り直す()
    {
        File.WriteAllText(SendToDrafts.Store.FileName(BaseName), "<SendToDrafts>");
        SendToDrafts.Find("a.exe", BaseName).Should().BeNull();
        Keep("a.exe", "a");
        SendToDrafts.Find("a.exe", BaseName)!.Command.Name.Should().Be("a");
    }

    [Fact]
    public void 一時的に読めないファイルはほかの書きかけを消さずに失敗を知らせる()
    {
        Keep("a.exe", "a");
        var kept = SendToDrafts.Find("a.exe", BaseName);
        using (File.Open(SendToDrafts.Store.FileName(BaseName), FileMode.Open, FileAccess.Read, FileShare.Delete))
        {
            SendToDrafts.Find("a.exe", BaseName).Should().BeNull();
            SendToDrafts.Keep("b.exe", new Command(), BaseName).Should().BeFalse();
            SendToDrafts.Discard(kept, BaseName).Should().BeFalse();
        }
        SendToDrafts.Find("a.exe", BaseName)!.Command.Name.Should().Be("a");
    }
}
