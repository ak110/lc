using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

public sealed class TestDesktopIsolationTests
{
    static readonly string[] InteractiveInputTokens =
    [
        "keybd_event(",
        "mouse_event(",
        "SendInput(",
        "SetCursorPos(",
        "Cursor.Position =",
    ];

    static readonly string[] NonUiThreadTestFiles =
    [
        "SingleInstanceTests.cs",
        "StaThreadRunnerTests.cs",
        "TestDesktopIsolationTests.cs",
        "UiAcceptance.cs",
    ];

    [Theory]
    [InlineData(null, null, null, true)]
    [InlineData("false", "false", null, true)]
    [InlineData("true", null, null, false)]
    [InlineData("1", null, null, false)]
    [InlineData(null, "true", null, false)]
    [InlineData("true", "true", "1", true)]
    [InlineData("true", "true", "true", true)]
    public void ShouldIsolate_ローカル実行では隔離しCIでは隔離せず強制指定を優先する(
        string? ci, string? githubActions, string? forceIsolate, bool expected)
    {
        TestDesktopIsolation.ShouldIsolate(ci, githubActions, forceIsolate).Should().Be(expected);
    }

    [Fact]
    public void 隔離モードでは対話型ウィンドウステーションを使わない()
    {
        if (!TestDesktopIsolation.IsIsolated) return;
        TestDesktopIsolation.GetCurrentWindowStationName().Should().NotBeEquivalentTo("WinSta0");
    }

    [Fact]
    public void 実入力を使う試験メソッドは全てInteractiveInputFactで保護する()
    {
        string testsDir = FindTestsDirectory();
        var violations = new List<string>();

        foreach (string file in Directory.GetFiles(testsDir, "*.cs"))
        {
            string fileName = Path.GetFileName(file);
            if (fileName is "TestDesktopIsolation.cs" or "TestDesktopIsolationTests.cs") continue;
            string source = File.ReadAllText(file);
            if (!InteractiveInputTokens.Any(token => source.Contains(token, StringComparison.Ordinal))) continue;

            var helperNames = FindHelpersUsingInteractiveInput(source);
            var testMethods = ParseTestMethods(source);
            foreach (var method in testMethods)
            {
                bool usesDirectly = InteractiveInputTokens.Any(token => method.Body.Contains(token, StringComparison.Ordinal));
                bool usesViaHelper = helperNames.Any(helper => Regex.IsMatch(method.Body, $@"\b{Regex.Escape(helper)}\s*\("));
                if ((usesDirectly || usesViaHelper) && !method.HasInteractiveInputFact)
                {
                    violations.Add($"{fileName}:{method.Name}");
                }
            }
        }

        violations.Should().BeEmpty("実マウス・実キー入力を使う試験はローカル実行でスキップできるよう[InteractiveInputFact]を付ける");
    }

    [Fact]
    public void UIを扱う独自スレッドは隔離デスクトップへ接続する()
    {
        string testsDir = FindTestsDirectory();
        var violations = new List<string>();

        foreach (string file in Directory.GetFiles(testsDir, "*.cs"))
        {
            string fileName = Path.GetFileName(file);
            if (NonUiThreadTestFiles.Contains(fileName, StringComparer.OrdinalIgnoreCase)) continue;
            string source = File.ReadAllText(file);
            bool createsThread = source.Contains("new Thread(", StringComparison.Ordinal)
                || source.Contains("StaThreadRunner.Start(", StringComparison.Ordinal);
            if (createsThread && !source.Contains("TestDesktopIsolation.AttachCurrentThread()", StringComparison.Ordinal))
            {
                violations.Add(fileName);
            }
        }

        violations.Should().BeEmpty("UI試験で独自スレッドを作る場合はUiAcceptance.Runを使うかTestDesktopIsolation.AttachCurrentThreadを呼ぶ");
    }

    static HashSet<string> FindHelpersUsingInteractiveInput(string source)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var matches = Regex.Matches(source, @"(?m)^\s*(?:private\s+|internal\s+)?static\s+[\w<>?\[\],\s]+\s+(\w+)\s*\([^)]*\)");
        for (int i = 0; i < matches.Count; i++)
        {
            int start = matches[i].Index;
            int end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length;
            string segment = source[start..end];
            if (InteractiveInputTokens.Any(token => segment.Contains(token, StringComparison.Ordinal)))
            {
                result.Add(matches[i].Groups[1].Value);
            }
        }
        return result;
    }

    static List<(string Name, bool HasInteractiveInputFact, string Body)> ParseTestMethods(string source)
    {
        var list = new List<(string, bool, string)>();
        var matches = Regex.Matches(
            source,
            @"(?ms)((?:\s*\[[^\]]+\]\s*)+)\s*public\s+(?:async\s+)?(?:void|Task)\s+(\w+)\s*\(");
        for (int i = 0; i < matches.Count; i++)
        {
            string attrs = matches[i].Groups[1].Value;
            string name = matches[i].Groups[2].Value;
            int start = matches[i].Index;
            int end = i + 1 < matches.Count ? matches[i + 1].Index : source.Length;
            bool isTest = attrs.Contains("[Fact", StringComparison.Ordinal)
                || attrs.Contains("[Theory", StringComparison.Ordinal)
                || attrs.Contains("[InteractiveInputFact", StringComparison.Ordinal);
            if (!isTest) continue;
            bool isProtected = attrs.Contains("[InteractiveInputFact", StringComparison.Ordinal);
            list.Add((name, isProtected, source[start..end]));
        }
        return list;
    }

    static string FindTestsDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Launcher.Tests");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("src/Launcher.Tests が見つからない");
    }
}
