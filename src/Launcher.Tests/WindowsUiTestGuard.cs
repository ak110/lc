using Xunit;

namespace Launcher.Tests;

internal static class WindowsUiTestGuard
{
    public const string SkipReason =
        "ログオン中のWindowsの画面・入力・クリップボードを妨げないため、UI・実入力・クリップボード・製品起動を伴う試験はWindows CIで実行する";

    public static bool IsLocalInteractiveSession { get; } = ShouldSkipWindowsUiTests(
        Environment.GetEnvironmentVariable("CI"),
        Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));

    public static bool ShouldSkipWindowsUiTests(string? ci, string? githubActions) =>
        !(IsTruthy(ci) || IsTruthy(githubActions));

    static bool IsTruthy(string? value) =>
        string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class WindowsUiFactAttribute : FactAttribute
{
    public WindowsUiFactAttribute()
    {
        if (WindowsUiTestGuard.IsLocalInteractiveSession)
        {
            Skip = WindowsUiTestGuard.SkipReason;
        }
    }
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class WindowsUiTheoryAttribute : TheoryAttribute
{
    public WindowsUiTheoryAttribute()
    {
        if (WindowsUiTestGuard.IsLocalInteractiveSession)
        {
            Skip = WindowsUiTestGuard.SkipReason;
        }
    }
}
