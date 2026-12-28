using System.Runtime.InteropServices;
using Launcher.Core;
using Launcher.Infrastructure;

namespace Launcher.Win32;

public static class ResidentMessages
{
    internal const int WM_APPMSG_CLOSE = 0x26a47dc1;

    public const int WM_APPMSG = WM.WM_APP + 0;
    public static readonly IntPtr WM_APPMSG_WPARAM = (IntPtr)0x11747b79;
    public static readonly IntPtr WM_APPMSG_SHOWHIDE = (IntPtr)0x14d94a96;
    public static readonly IntPtr WM_APPMSG_RELOAD = (IntPtr)0x338ca4c1;
    public static readonly IntPtr WM_APPMSG_RESTART = (IntPtr)0x6b60850f;
    public static readonly IntPtr WM_APPMSG_SHOWBUTTONLAUNCHER = (IntPtr)0x2a3f7c01;
    public static readonly IntPtr WM_APPMSG_SHOWMEMO = (IntPtr)0x5e2d9f13;

#pragma warning disable CA1031
    public static void TryPostMessageToResident(
        IntPtr command,
        string label, string successDescription, string failureDescription, string failureNextAction)
    {
        void ReportFailure(string description) => Console.Error.WriteLine($"{label}: {description} {failureNextAction}");

        try
        {
            var result = Data.Load();
            if (result.Status == ConfigLoadStatus.Failed)
            {
                ReportFailure("実行状態のファイルを読み込めませんでした。");
                return;
            }
            nint window = checked((nint)result.Value.WindowHandle);
            if (window != 0 && GetProp(window, Environment.ProcessPath!) == WM_APPMSG_WPARAM && Post(window, command))
                Console.WriteLine($"{label}: {successDescription}");
            else
                ReportFailure(failureDescription);
        }
        catch (Exception ex)
        {
            ReportFailure(ex.Message);
        }
    }
#pragma warning restore CA1031

    internal static long Register(nint window) =>
        SetProp(window, Environment.ProcessPath!, WM_APPMSG_WPARAM) ? window.ToInt64() : 0;

    internal static void Unregister(long window)
    {
        if (window != 0) RemoveProp((nint)window, Environment.ProcessPath!);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SetProp(nint window, string name, nint value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint GetProp(nint window, string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint RemoveProp(nint window, string name);

    public static bool Post(IntPtr window, IntPtr command) =>
        new WindowHelper(window).PostMessage(WM_APPMSG, WM_APPMSG_WPARAM, command);
}
