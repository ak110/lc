using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace Launcher.Tests;

internal static class TestDesktopIsolation
{
    const uint GenericAll = 0x1000_0000;
    const int UoiName = 2;
    const int ErrorBusy = 170;
    const uint CoinitApartmentThreaded = 0x2;

    static nint isolatedDesktop;

    public static bool IsIsolated { get; private set; }
    public static string? IsolatedDesktopName { get; private set; }

    public static bool ShouldIsolate(string? ci, string? githubActions, string? forceIsolate)
    {
        if (IsTruthy(forceIsolate)) return true;
        if (IsTruthy(ci) || IsTruthy(githubActions)) return false;
        return true;
    }

    internal static void Initialize()
    {
        if (isolatedDesktop != nint.Zero) return;
        if (!ShouldIsolate(
            Environment.GetEnvironmentVariable("CI"),
            Environment.GetEnvironmentVariable("GITHUB_ACTIONS"),
            Environment.GetEnvironmentVariable("LC_TEST_ISOLATE_DESKTOP")))
        {
            IsIsolated = false;
            return;
        }

        // WinSta0上の別デスクトップへ隔離し、UserInteractiveを保ったままDefaultデスクトップへの表示を防ぐ。 pyfltr: allow-comment
        string desktopName = "lc-test-" + Guid.NewGuid().ToString("N");
        nint desktop = CreateDesktop(desktopName, null, nint.Zero, 0, GenericAll, nint.Zero);
        if (desktop == nint.Zero) throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (!SetThreadDesktop(desktop)) throw new Win32Exception(Marshal.GetLastPInvokeError());

        isolatedDesktop = desktop;
        IsolatedDesktopName = desktopName;
        IsIsolated = true;
    }

    internal static void AttachCurrentThread()
    {
        if (!IsIsolated || isolatedDesktop == nint.Zero) return;
        if (GetThreadDesktop(GetCurrentThreadId()) == isolatedDesktop) return;
        if (SetThreadDesktop(isolatedDesktop)) return;

        int error = Marshal.GetLastPInvokeError();
        if (error == ErrorBusy && Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            // .NETのSTAスレッドは開始前にCoInitializeExで隠しウィンドウを作るため、一時解除してからデスクトップを切り替える。 pyfltr: allow-comment
            CoUninitialize();
            bool attached = SetThreadDesktop(isolatedDesktop);
            int retryError = attached ? 0 : Marshal.GetLastPInvokeError();
            int hr = CoInitializeEx(nint.Zero, CoinitApartmentThreaded);
            if (!attached) throw new Win32Exception(retryError);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            return;
        }

        throw new Win32Exception(error);
    }

    internal static void AssertIsolatedIfEnabled()
    {
        if (!IsIsolated) return;
        string desktopName = GetCurrentDesktopName();
        if (string.Equals(desktopName, "Default", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(desktopName, IsolatedDesktopName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"隔離モードにもかかわらず想定外のデスクトップ({desktopName})で実行されている（期待: {IsolatedDesktopName}）");
        }
    }

    internal static string GetCurrentDesktopName()
    {
        nint desktop = GetThreadDesktop(GetCurrentThreadId());
        if (desktop == nint.Zero) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return GetObjectName(desktop);
    }

    static string GetObjectName(nint handle)
    {
        var buffer = new byte[512];
        if (!GetUserObjectInformation(handle, UoiName, buffer, (uint)buffer.Length, out uint needed))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        int length = (int)Math.Min(needed, (uint)buffer.Length);
        return Encoding.Unicode.GetString(buffer, 0, length).TrimEnd('\0');
    }

    static bool IsTruthy(string? value) =>
        string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    [DllImport("user32.dll", EntryPoint = "CreateDesktopW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateDesktop(string desktop, string? device, nint devMode, uint flags, uint desiredAccess, nint security);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetThreadDesktop(nint desktop);

    [DllImport("user32.dll", SetLastError = true)]
    static extern nint GetThreadDesktop(uint threadId);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetUserObjectInformation(nint obj, int index, byte[] info, uint length, out uint lengthNeeded);

    [DllImport("ole32.dll")]
    static extern int CoInitializeEx(nint reserved, uint coInit);

    [DllImport("ole32.dll")]
    static extern void CoUninitialize();
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class WindowsUiFactAttribute : FactAttribute
{
    public WindowsUiFactAttribute(string? reason = null)
    {
        if (TestDesktopIsolation.IsIsolated)
        {
            Skip = reason ?? "ログオン中のWindowsの画面・入力・クリップボードを妨げないため、UI・実入力・クリップボードを使う試験はWindows CIで実行する";
        }
    }
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class WindowsUiTheoryAttribute : TheoryAttribute
{
    public WindowsUiTheoryAttribute(string? reason = null)
    {
        if (TestDesktopIsolation.IsIsolated)
        {
            Skip = reason ?? "ログオン中のWindowsの画面・入力・クリップボードを妨げないため、UI・実入力・クリップボードを使う試験はWindows CIで実行する";
        }
    }
}
