using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

public sealed class WindowsUiTestGuardTests
{
    static readonly Regex UiOrInteractivePattern = new(string.Join('|',
        @"\bUiAcceptance\.",
        @"\bnew\s+(?:\w+\.)*\w*(?:Form|Dialog)\b",
        @"\.Show\w*\(",
        @"\bApplication\.Run\(",
        @"\b(?:keybd_event|mouse_event|SendInput|SetCursorPos|OpenClipboard)\(",
        @"\bCursor\.Position\b",
        @"\bClipboard\.",
        @"\bCopyLauncherAppHost\(",
        @"\bnew ProcessStartInfo\(Executable\b"));

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("false", "false", true)]
    [InlineData("true", null, false)]
    [InlineData("1", null, false)]
    [InlineData(null, "true", false)]
    [InlineData(null, "1", false)]
    public void ShouldSkipWindowsUiTests_ローカル実行ではスキップしCIでは実行する(
        string? ci, string? githubActions, bool expected)
    {
        WindowsUiTestGuard.ShouldSkipWindowsUiTests(ci, githubActions).Should().Be(expected);
    }

    [Theory]
    [InlineData("UiAcceptance.InspectDialog(open, inspect);", true)]
    [InlineData("using var form = new Form { Text = name };", true)]
    [InlineData("using var host = new ApplicationHostForm(baseName);", true)]
    [InlineData("using var dialog = new FindReplaceDialog();", true)]
    [InlineData("form.Show();", true)]
    [InlineData("host.ShowHideMemo();", true)]
    [InlineData("host.ShowMemo();", true)]
    [InlineData("host.ShowLauncher();", true)]
    [InlineData("launcher.ShowWindow();", true)]
    [InlineData("host.ShowConfigDialog();", true)]
    [InlineData("dialog.ShowDialogOver(owner);", true)]
    [InlineData("dialog.ShowOrActivate(owner);", true)]
    [InlineData("mouse_event(LeftDown, 0, 0, 0, 0);", true)]
    [InlineData("string text = Clipboard.GetText();", true)]
    [InlineData("result.Show.Should().BeTrue();", false)]
    [InlineData("action.Should().Be(TrayIconAction.ShowConfig);", false)]
    public void 画面や入力を使う文だけを検出する(string statement, bool expected) =>
        UiOrInteractivePattern.IsMatch(statement).Should().Be(expected);

    [Fact]
    public void UIや実入力やクリップボードや製品起動を使う試験メソッドは全てWindowsUi属性で保護する()
    {
        string testsDir = FindTestsDirectory();
        var reflectedMethods = typeof(WindowsUiTestGuardTests).Assembly
            .GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.Name.EndsWith("Tests", StringComparison.Ordinal))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => method.GetCustomAttributes<FactAttribute>(inherit: true).Any())
                .Select(method => (TypeName: type.Name, Method: method)))
            .ToList();

        reflectedMethods.Should().NotBeEmpty();

        var sourceByClass = Directory.GetFiles(testsDir, "*Tests.cs")
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), File.ReadAllText, StringComparer.Ordinal);

        int resolvedCount = 0;
        var unresolved = new List<string>();
        var violations = new List<string>();

        foreach (var group in reflectedMethods.GroupBy(item => item.TypeName))
        {
            if (group.Key == nameof(WindowsUiTestGuardTests))
            {
                resolvedCount += group.Count();
                continue;
            }
            if (!sourceByClass.TryGetValue(group.Key, out string? source))
            {
                unresolved.Add($"{group.Key}:<source not found>");
                continue;
            }

            var helperNames = FindHelpersUsingUiOrInteractive(source);

            foreach (var (_, method) in group)
            {
                if (!TryExtractMethodBody(source, method.Name, out string body))
                {
                    unresolved.Add($"{group.Key}.{method.Name}");
                    continue;
                }
                resolvedCount++;

                bool usesDirectly = UiOrInteractivePattern.IsMatch(body);
                bool usesViaHelper = helperNames.Any(helper => Regex.IsMatch(body, $@"\b{Regex.Escape(helper)}\s*\("));
                bool isProtected = method.GetCustomAttribute<WindowsUiFactAttribute>() is not null
                    || method.GetCustomAttribute<WindowsUiTheoryAttribute>() is not null;

                if ((usesDirectly || usesViaHelper) && !isProtected)
                {
                    violations.Add($"{group.Key}.{method.Name}");
                }
            }
        }

        unresolved.Should().BeEmpty("リフレクションで列挙した全試験メソッドの本文をソースから対応付けられること");
        resolvedCount.Should().Be(reflectedMethods.Count);
        violations.Should().BeEmpty(
            "UI・実入力・クリップボード・製品起動を伴う試験はローカル実行でスキップできるよう[WindowsUiFact]または[WindowsUiTheory]を付ける");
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
                bool usesDirectly = UiOrInteractivePattern.IsMatch(segment);
                if (usesDirectly || result.Any(helper => Regex.IsMatch(segment, $@"\b{Regex.Escape(helper)}\s*\(")))
                {
                    result.Add(name);
                    changed = true;
                }
            }
        }
        return result;
    }

    static bool TryExtractMethodBody(string source, string methodName, out string body)
    {
        var match = Regex.Match(
            source,
            $@"(?m)^\s*public\s+(?:async\s+)?(?:void|Task)\s+{Regex.Escape(methodName)}\s*\([^)]*\)");
        if (!match.Success)
        {
            body = string.Empty;
            return false;
        }
        body = ExtractMemberBody(source, match.Index + match.Length);
        return body.Length > 0;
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
