using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

public sealed class TestDesktopIsolationTests
{
    static readonly string[] UiOrInteractiveTokens =
    [
        "UiAcceptance.Run",
        "new Form",
        ".Show(",
        ".ShowDialog(",
        "Application.Run(",
        "keybd_event(",
        "mouse_event(",
        "SendInput(",
        "SetCursorPos(",
        "Cursor.Position",
        "Clipboard.",
        "OpenClipboard(",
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
    public void 隔離モードではDefaultデスクトップを使わない()
    {
        if (!TestDesktopIsolation.IsIsolated) return;
        UiAcceptance.Run(() =>
        {
            string desktopName = TestDesktopIsolation.GetCurrentDesktopName();
            desktopName.Should().NotBeEquivalentTo("Default");
            desktopName.Should().Be(TestDesktopIsolation.IsolatedDesktopName);
        });
    }

    [Fact]
    public void UIや実入力やクリップボードを使う試験メソッドは全てWindowsUi属性で保護する()
    {
        string testsDir = FindTestsDirectory();
        var violations = new List<string>();

        foreach (string file in Directory.GetFiles(testsDir, "*Tests.cs"))
        {
            string fileName = Path.GetFileName(file);
            if (fileName is "TestDesktopIsolationTests.cs") continue;
            string source = File.ReadAllText(file);
            if (!UiOrInteractiveTokens.Any(token => source.Contains(token, StringComparison.Ordinal))) continue;

            var helperNames = FindHelpersUsingUiOrInteractive(source);
            var testMethods = ParseTestMethods(source);
            foreach (var method in testMethods)
            {
                bool usesDirectly = UiOrInteractiveTokens.Any(token => method.Body.Contains(token, StringComparison.Ordinal));
                bool usesViaHelper = helperNames.Any(helper => Regex.IsMatch(method.Body, $@"\b{Regex.Escape(helper)}\s*\("));
                if ((usesDirectly || usesViaHelper) && !method.HasWindowsUiAttribute)
                {
                    violations.Add($"{fileName}:{method.Name}");
                }
            }
        }

        violations.Should().BeEmpty("UI・実入力・クリップボードを使う試験はローカル実行でスキップできるよう[WindowsUiFact]または[WindowsUiTheory]を付ける");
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

    static HashSet<string> FindHelpersUsingUiOrInteractive(string source)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var matches = Regex.Matches(source, @"(?m)^\s*(?:private\s+|internal\s+)?(?:static\s+)?(?!extern\b)[\w<>?\[\],\s]+\s+(\w+)\s*\([^)]*\)");
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (Match match in matches)
            {
                string name = match.Groups[1].Value;
                if (result.Contains(name) || name is "if" or "for" or "foreach" or "while" or "switch" or "using" or "catch") continue;
                string segment = ExtractMemberBody(source, match.Index + match.Length);
                if (UiOrInteractiveTokens.Any(token => segment.Contains(token, StringComparison.Ordinal))
                    || result.Any(helper => Regex.IsMatch(segment, $@"\b{Regex.Escape(helper)}\s*\(")))
                {
                    result.Add(name);
                    changed = true;
                }
            }
        }
        return result;
    }

    static List<(string Name, bool HasWindowsUiAttribute, string Body)> ParseTestMethods(string source)
    {
        var list = new List<(string, bool, string)>();
        var matches = Regex.Matches(
            source,
            @"(?ms)((?:\s*\[[^\]]+\]\s*)+)\s*public\s+(?:async\s+)?(?:void|Task)\s+(\w+)\s*\([^)]*\)");
        foreach (Match match in matches)
        {
            string attrs = match.Groups[1].Value;
            string name = match.Groups[2].Value;
            bool isTest = attrs.Contains("[Fact", StringComparison.Ordinal)
                || attrs.Contains("[Theory", StringComparison.Ordinal)
                || attrs.Contains("[WindowsUiFact", StringComparison.Ordinal)
                || attrs.Contains("[WindowsUiTheory", StringComparison.Ordinal);
            if (!isTest) continue;
            bool isProtected = attrs.Contains("[WindowsUiFact", StringComparison.Ordinal)
                || attrs.Contains("[WindowsUiTheory", StringComparison.Ordinal);
            string body = ExtractMemberBody(source, match.Index + match.Length);
            list.Add((name, isProtected, body));
        }
        return list;
    }

    static string ExtractMemberBody(string source, int afterSignature)
    {
        int i = afterSignature;
        while (i < source.Length && char.IsWhiteSpace(source[i])) i++;
        if (i >= source.Length) return string.Empty;

        int start = i;
        if (source[i] == '{')
        {
            int depth = 0;
            for (; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}' && --depth == 0) return source[start..(i + 1)];
            }
            return source[start..];
        }

        if (i + 1 < source.Length && source[i] == '=' && source[i + 1] == '>')
        {
            int braceDepth = 0;
            int parenDepth = 0;
            for (i += 2; i < source.Length; i++)
            {
                char ch = source[i];
                if (ch == '{') braceDepth++;
                else if (ch == '}') braceDepth--;
                else if (ch == '(') parenDepth++;
                else if (ch == ')') parenDepth--;
                else if (ch == ';' && braceDepth == 0 && parenDepth == 0) return source[start..(i + 1)];
            }
        }
        return string.Empty;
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
