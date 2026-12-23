using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class SendToRegistrationTests
{
    [Fact]
    public void 送るから開いた登録は入力を変えて閉じると確認し取り消すと入力が残る()
    {
        string executable = Path.Combine(AppContext.BaseDirectory, "らんちゃ.exe");
        using var process = Process.Start(new ProcessStartInfo(executable, $"\"{executable}\"") { UseShellExecute = false })!;
        try
        {
            nint form = WaitFor(process, "らんちゃ : コマンドの編集");
            nint input = 0;
            EnumChildWindows(form, (window, _) =>
            {
                if (!GetText(GetClassName, window).Contains("EDIT", StringComparison.OrdinalIgnoreCase)) return true;
                input = window;
                return false;
            }, 0);
            input.Should().NotBe(0, "入力欄がある");
            SendMessage(input, WM_SETTEXT, 0, "書きかけの入力");

            PostMessage(form, WM_SYSCOMMAND, SC_CLOSE, 0).Should().BeTrue();
            nint confirm = WaitFor(process, "確認");
            PostMessage(confirm, TDM_CLICK_BUTTON, IDCANCEL, 0).Should().BeTrue();
            SpinWait.SpinUntil(() => !IsWindow(confirm), Timeout).Should().BeTrue();
            process.HasExited.Should().BeFalse();
            var text = new StringBuilder(256);
            _ = SendMessage(input, WM_GETTEXT, text.Capacity, text);
            text.ToString().Should().Be("書きかけの入力");

            PostMessage(form, WM_SYSCOMMAND, SC_CLOSE, 0).Should().BeTrue();
            PostMessage(WaitFor(process, "確認"), TDM_CLICK_BUTTON, FirstCustomButton, 0).Should().BeTrue();
            process.WaitForExit(Timeout).Should().BeTrue("確認で閉じると終わる");
            process.ExitCode.Should().Be(0);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit();
            }
        }
    }

    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    static nint WaitFor(Process process, string title)
    {
        nint found = 0;
        var titles = new List<string>();
        SpinWait.SpinUntil(() =>
        {
            titles.Clear();
            EnumWindows((window, parameter) =>
            {
                _ = GetWindowThreadProcessId(window, out uint owner);
                if (owner != process.Id || !IsWindowVisible(window)) return true;
                titles.Add(GetText(GetWindowText, window));
                if (titles[^1] != title) return true;
                found = window;
                return false;
            }, 0);
            return found != 0 || process.HasExited;
        }, Timeout);
        found.Should().NotBe(0, $"「{title}」の画面が開く（終了={process.HasExited} 表示中の画面=[{string.Join(", ", titles)}]）");
        return found;
    }

    static string GetText(Func<nint, StringBuilder, int, int> read, nint window)
    {
        var text = new StringBuilder(256);
        _ = read(window, text, text.Capacity);
        return text.ToString();
    }

    const int WM_SETTEXT = 0x000C;
    const int WM_GETTEXT = 0x000D;
    const int WM_SYSCOMMAND = 0x0112;
    const int SC_CLOSE = 0xF060;
    const int TDM_CLICK_BUTTON = 0x0400 + 102;
    const int IDCANCEL = 2;
    const int FirstCustomButton = 100;

    delegate bool EnumWindowsCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool EnumChildWindows(nint parent, EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(nint window, StringBuilder name, int capacity);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(nint window, StringBuilder text, int capacity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessage(nint window, int message, nint wParam, string text);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessage(nint window, int message, nint wParam, StringBuilder text);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);
}
