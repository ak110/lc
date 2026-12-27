using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace Launcher.Tests;

internal static class TestDesktopIsolation
{
    const uint GenericAll = 0x1000_0000;
    const int UoiName = 2;

    static nint isolatedStation;
    static nint isolatedDesktop;

    public static bool IsIsolated { get; private set; }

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

        nint station = CreateWindowStation(null, 0, GenericAll, nint.Zero);
        if (station == nint.Zero) throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (!SetProcessWindowStation(station)) throw new Win32Exception(Marshal.GetLastPInvokeError());

        nint desktop = CreateDesktop("Default", null, nint.Zero, 0, GenericAll, nint.Zero);
        if (desktop == nint.Zero) throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (!SetThreadDesktop(desktop)) throw new Win32Exception(Marshal.GetLastPInvokeError());

        isolatedStation = station;
        isolatedDesktop = desktop;
        IsIsolated = true;
    }

    internal static void AttachCurrentThread()
    {
        if (!IsIsolated || isolatedDesktop == nint.Zero) return;
        if (GetThreadDesktop(GetCurrentThreadId()) == isolatedDesktop) return;
        if (!SetThreadDesktop(isolatedDesktop)) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    internal static void AssertIsolatedIfEnabled()
    {
        if (!IsIsolated) return;
        string stationName = GetCurrentWindowStationName();
        if (string.Equals(stationName, "WinSta0", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"隔離モードにもかかわらず対話型ウィンドウステーション({stationName})で実行されている");
        }
        if (GetThreadDesktop(GetCurrentThreadId()) != isolatedDesktop)
        {
            throw new InvalidOperationException("現在のスレッドが隔離デスクトップへ割り当てられていない");
        }
    }

    internal static string GetCurrentWindowStationName()
    {
        nint station = GetProcessWindowStation();
        if (station == nint.Zero) throw new Win32Exception(Marshal.GetLastPInvokeError());
        return GetObjectName(station);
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

    [DllImport("user32.dll", EntryPoint = "CreateWindowStationW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWindowStation(string? name, uint flags, uint desiredAccess, nint security);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetProcessWindowStation(nint windowStation);

    [DllImport("user32.dll", EntryPoint = "CreateDesktopW", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateDesktop(string desktop, string? device, nint devMode, uint flags, uint desiredAccess, nint security);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetThreadDesktop(nint desktop);

    [DllImport("user32.dll", SetLastError = true)]
    static extern nint GetProcessWindowStation();

    [DllImport("user32.dll", SetLastError = true)]
    static extern nint GetThreadDesktop(uint threadId);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetUserObjectInformation(nint obj, int index, byte[] info, uint length, out uint lengthNeeded);
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
internal sealed class InteractiveInputFactAttribute : FactAttribute
{
    public InteractiveInputFactAttribute()
    {
        if (TestDesktopIsolation.IsIsolated)
        {
            Skip = "ログオン中のユーザーの画面・入力を妨げないため、実マウス・実キー入力を使う試験はWindows CIで実行する";
        }
    }
}
