using System.Runtime.InteropServices;
using Launcher.Infrastructure;

namespace Launcher.Win32;

public sealed class AttachThreadInput : IDisposable
{
    uint foreground, current;
    bool attached;

    public AttachThreadInput()
    {
        foreground = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        current = NativeMethods.GetCurrentThreadId();
        // 前景が切り替わる途中にはウィンドウが無く、接続先のスレッドIDも0になる。
        if (foreground != 0 && current != foreground)
        {
            attached = AttachThreadInput_(current, foreground, true);
            // 別desktopや入力キューの終了などで接続できない場合も通常の表示処理を続ける。
            if (!attached) LogFailure("接続");
        }
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        if (attached)
        {
            attached = false;
            if (!AttachThreadInput_(current, foreground, false)) LogFailure("解除");
        }
    }

    static void LogFailure(string operation)
    {
        var ex = new System.ComponentModel.Win32Exception();
        DiagnosticLog.Warn("Window.AttachThreadInput", $"入力の{operation}に失敗: {ex.NativeErrorCode}",
            "対応不要（ウィンドウの前面化を継続した）");
    }

    #region WinAPI

    [DllImport("user32.dll", EntryPoint = "AttachThreadInput", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    extern static bool AttachThreadInput_(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool fAttach);

    #endregion
}
