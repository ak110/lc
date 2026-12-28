using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class SendToRegistrationTests : IDisposable
{
    static readonly string Executable = Path.Combine(AppContext.BaseDirectory, "らんちゃ.exe");
    static readonly string BaseName = Path.ChangeExtension(Executable, null);

    public enum CloseBy
    {
        TitleBarClose,
        Escape,
        CloseButton,
    }

    public SendToRegistrationTests() => DeleteSavedFiles();

    public void Dispose() => DeleteSavedFiles();

    static void DeleteSavedFiles()
    {
        foreach (string extension in new[] { ".drafts.dat", ".dat", ".cfg", ".cmd.cfg", ".btns.cfg", ".memo.cfg", ".sch.cfg" })
        {
            File.Delete(BaseName + extension);
            File.Delete(BaseName + extension + ".bak");
        }
    }

    [WindowsUiTheory]
    [InlineData(CloseBy.TitleBarClose)]
    [InlineData(CloseBy.Escape)]
    [InlineData(CloseBy.CloseButton)]
    public void 送るから開いた登録はどの閉じ方でも確認せずに終わり開き直すとボタンで戻して登録できる(CloseBy closeBy)
    {
        Register(form =>
        {
            GetInput(form).Text.Should().NotBe("書きかけの入力");
            SendMessage(GetInput(form).Window, WM_SETTEXT, 0, "書きかけの入力");
            switch (closeBy)
            {
                case CloseBy.TitleBarClose:
                    PostMessage(form, WM_SYSCOMMAND, SC_CLOSE, 0).Should().BeTrue();
                    break;
                case CloseBy.Escape:
                    PostMessage(GetInput(form).Window, WM_KEYDOWN, VK_ESCAPE, 0).Should().BeTrue();
                    break;
                case CloseBy.CloseButton:
                    Click(form, "閉じる");
                    break;
            }
        });
        File.Exists(BaseName + ".cmd.cfg").Should().BeFalse("閉じただけでは登録しない");

        Register(form =>
        {
            GetInput(form).Text.Should().NotBe("書きかけの入力", "開いた時は元の内容で始まる");
            Click(form, "閉じる");
        });

        Register(form =>
        {
            Restore(form, "書きかけの入力");
            Click(form, "登録");
        });
        File.ReadAllText(BaseName + ".cmd.cfg").Should().Contain("書きかけの入力");

        Register(form =>
        {
            FindButton(form, RestoreButton).Should().Be(0, "登録した内容は書きかけとして残さない");
            Click(form, "閉じる");
        });
    }

    [WindowsUiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void 同じ書きかけを開いた別の画面を変えずに閉じても新しい書きかけを上書きしない(bool restore)
    {
        Register(form => Edit(form, "最初の入力"));
        Register(unchanged =>
        {
            if (restore) Restore(unchanged, "最初の入力");
            Register(form => Edit(form, "新しい入力"));
            Click(unchanged, "閉じる");
        });
        Register(form =>
        {
            Restore(form, "新しい入力");
            Click(form, "閉じる");
        });
    }

    [WindowsUiTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void 登録画面を開いた後に別画面で残した入力を登録後も戻せる(bool hasDraft, bool retry)
    {
        if (hasDraft) Register(form => Edit(form, "前の入力"));
        Run((process, first) =>
        {
            Register(other => Edit(other, "別の入力"));
            SendMessage(GetInput(first).Window, WM_SETTEXT, 0, "登録する入力");
            if (retry)
            {
                string temporary = BaseName + ".cmd.cfg.tmp";
                Directory.CreateDirectory(temporary);
                try
                {
                    Click(first, "登録");
                    Dismiss(WaitFor(process, AppVersion.Title), WM_CLOSE);
                }
                finally
                {
                    Directory.Delete(temporary);
                }
            }
            Click(first, "登録");
            process.WaitForExit(Timeout).Should().BeTrue();
            process.ExitCode.Should().Be(0);
        });
        File.ReadAllText(BaseName + ".cmd.cfg").Should().Contain("登録する入力").And.NotContain("別の入力");
        Register(form =>
        {
            Restore(form, "別の入力");
            Click(form, "閉じる");
        });
    }

    [WindowsUiFact]
    public void 登録画面を開いた後に同じ内容を残し直しても新しい書きかけは残る()
    {
        Register(form => Edit(form, "同じ入力"));
        Register(first =>
        {
            Register(other => Click(other, "登録"));
            Register(other => Edit(other, "同じ入力"));
            SendMessage(GetInput(first).Window, WM_SETTEXT, 0, "登録する入力");
            Click(first, "登録");
        });
        Register(form =>
        {
            Restore(form, "同じ入力");
            Click(form, "閉じる");
        });
    }

    [WindowsUiFact]
    public void 登録に失敗した入力は案内を閉じる前に終わっても残る()
    {
        File.WriteAllText(BaseName + ".cmd.cfg", "<CommandList>");
        Run((process, form) =>
        {
            SendMessage(GetInput(form).Window, WM_SETTEXT, 0, "書きかけの入力");
            Click(form, "登録");
            WaitFor(process, AppVersion.Title);
            process.Kill();
            process.WaitForExit();
        });
        Register(form =>
        {
            Restore(form, "書きかけの入力");
            Click(form, "閉じる");
        });
    }

    [WindowsUiFact]
    public void 登録も書きかけの保存も失敗した時は入力を残した画面へ戻り直した後に登録できる()
    {
        string drafts = BaseName + ".drafts.dat.tmp";
        Directory.CreateDirectory(drafts);
        File.WriteAllText(BaseName + ".cmd.cfg", "<CommandList>");
        try
        {
            Run((process, form) =>
            {
                SendMessage(GetInput(form).Window, WM_SETTEXT, 0, "書きかけの入力");
                for (int i = 0; i < 2; i++)
                {
                    Click(form, "登録");
                    Dismiss(WaitFor(process, AppVersion.Title), WM_CLOSE);
                }
                Click(form, "閉じる");
                Dismiss(WaitFor(process, "確認"), TDM_CLICK_BUTTON, IDCANCEL);
                GetInput(form).Text.Should().Be("書きかけの入力");

                File.Delete(BaseName + ".cmd.cfg");
                Click(form, "登録");
                process.WaitForExit(Timeout).Should().BeTrue();
            });
        }
        finally
        {
            Directory.Delete(drafts);
        }
        File.ReadAllText(BaseName + ".cmd.cfg").Should().Contain("書きかけの入力");
    }

    [WindowsUiFact]
    public void 登録したプログラムは常駐中のらんちゃからすぐに起動でき終了の指定で常駐が終わる() => WithResident(() =>
    {
        using var probe = new LaunchProbe();
        using var resident = WaitForResident();
        Register(form => Click(form, "登録"), probe.FileName);
        RunFromLauncher(resident, probe);

        SendOption("/close");
        resident.WaitForExit(Timeout).Should().BeTrue("常駐が終わる");
        ResidentWindow.Should().Be(0);
    });

    [WindowsUiFact]
    public void 古い宛先が登録画面を指しても終了指定は失敗し登録を続けられる() => Register(form =>
    {
        new Data { WindowHandle = form.ToInt64() }.Save(_ => Assert.Fail("実行状態の保存失敗"), BaseName)
            .Should().BeTrue();
        SendOption("/close", accepted: false);
        GetInput(form).Window.Should().NotBe(0);
        Click(form, "閉じる");
    });

    [WindowsUiFact]
    public void 再起動の指定で常駐が入れ替わる() => WithResident(() =>
    {
        using var before = WaitForResident();
        SendOption("/restart");
        before.WaitForExit(Timeout).Should().BeTrue("前の常駐が終わる");
        using var after = WaitForResident();
        after.Id.Should().NotBe(before.Id);
    });

    [WindowsUiFact]
    public void 登録画面を2つ開いたまま起動しても常駐は1つだけで登録した内容をすぐに起動できる()
    {
        using var probe = new LaunchProbe();
        Run((registration, form) => Run((_, _) => WithResident(() =>
        {
            using var resident = WaitForResident();
            using (var second = Process.Start(new ProcessStartInfo(Executable) { UseShellExecute = false })!)
            {
                second.WaitForExit(Timeout).Should().BeTrue("2つ目は常駐しない");
                second.ExitCode.Should().Be(0);
            }
            resident.HasExited.Should().BeFalse();

            Click(form, "登録");
            registration.WaitForExit(Timeout).Should().BeTrue();
            RunFromLauncher(resident, probe);
        })), probe.FileName);
    }

    static void RunFromLauncher(Process resident, LaunchProbe probe)
    {
        ResidentMessages.Post(ResidentWindow, ResidentMessages.WM_APPMSG_SHOWHIDE).Should().BeTrue();
        nint launcher = WaitFor(resident, AppVersion.Title);
        SendMessage(GetInput(launcher).Window, WM_SETTEXT, 0, LaunchProbe.Name);
        Click(launcher, "実行");
        SpinWait.SpinUntil(() => probe.ReadRuns().Length > 0, Timeout).Should().BeTrue("登録したプログラムが起動する");
    }

    static void WithResident(Action operate)
    {
        new Config { TrayIcon = false, HideFirst = true, HotKey = "", WindowHideNoActive = false }
            .Save(_ => Assert.Fail("初期設定の保存失敗"), BaseName).Should().BeTrue();
        try
        {
            using (Process.Start(new ProcessStartInfo(Executable) { UseShellExecute = false })) { }
            operate();
        }
        finally
        {
            // 再起動で入れ替わった常駐も残さない。利用者が使っているらんちゃは、実行ファイルの場所が違うため止めない。 pyfltr: allow-comment
            foreach (var process in Process.GetProcessesByName(Path.GetFileName(BaseName)))
            {
                using (process)
                {
                    if (!IsUnderTest(process)) continue;
                    process.Kill();
                    process.WaitForExit();
                }
            }
        }
    }

    static bool IsUnderTest(Process process)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, Executable, StringComparison.OrdinalIgnoreCase);
        }
        // 管理者として動くらんちゃの場所は読めず、終わったプロセスの場所は残らない。 pyfltr: allow-comment
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    static nint ResidentWindow => (nint)Data.Load(BaseName).Value.WindowHandle;

    static Process WaitForResident()
    {
        uint id = 0;
        SpinWait.SpinUntil(() =>
        {
            nint window = ResidentWindow;
            return window != 0 && GetWindowThreadProcessId(window, out id) != 0;
        }, Timeout).Should().BeTrue("常駐の窓口ができる");
        return Process.GetProcessById((int)id);
    }

    static void SendOption(string option, bool accepted = true)
    {
        using var process = Process.Start(new ProcessStartInfo(Executable, option)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(Timeout).Should().BeTrue();
        process.ExitCode.Should().Be(0);
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        (accepted ? output : error).Should().StartWith(option + ":");
        (accepted ? error : output).Should().BeEmpty();
    }

    static void Dismiss(nint window, int message, nint wParam = 0)
    {
        PostMessage(window, message, wParam, 0).Should().BeTrue();
        SpinWait.SpinUntil(() => !IsWindow(window), Timeout).Should().BeTrue("案内が閉じる");
    }

    static void Edit(nint form, string text)
    {
        SendMessage(GetInput(form).Window, WM_SETTEXT, 0, text);
        Click(form, "閉じる");
    }

    static void Register(Action<nint> operate, string? file = null) => Run((process, form) =>
    {
        operate(form);
        process.WaitForExit(Timeout).Should().BeTrue("確認を出さずに終わる");
        process.ExitCode.Should().Be(0);
    }, file);

    static void Run(Action<Process, nint> operate, string? file = null)
    {
        using var process = Process.Start(new ProcessStartInfo(Executable, $"\"{file ?? Executable}\"") { UseShellExecute = false })!;
        try
        {
            operate(process, WaitFor(process, "らんちゃ : コマンドの編集"));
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

    static (nint Window, string Text) GetInput(nint form)
    {
        nint input = FindChild(form, window => GetText(GetClassName, window).Contains("EDIT", StringComparison.OrdinalIgnoreCase));
        var text = new StringBuilder(256);
        _ = SendMessage(input, WM_GETTEXT, text.Capacity, text);
        return (input, text.ToString());
    }

    static void Click(nint form, string text)
    {
        nint button = FindButton(form, text);
        button.Should().NotBe(0, $"「{text}」がある");
        PostMessage(button, BM_CLICK, 0, 0).Should().BeTrue();
    }

    const string RestoreButton = "前回の書きかけを戻す";

    static void Restore(nint form, string expected)
    {
        Click(form, RestoreButton);
        SpinWait.SpinUntil(() => GetInput(form).Text == expected, Timeout).Should().BeTrue($"「{expected}」が欄へ戻る");
    }

    static nint FindButton(nint form, string text) => FindChild(form, window => GetText(GetWindowText, window) == text);

    static nint FindChild(nint form, Func<nint, bool> matches)
    {
        nint found = 0;
        EnumChildWindows(form, (window, _) =>
        {
            if (!matches(window)) return true;
            found = window;
            return false;
        }, 0);
        return found;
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
    const int WM_KEYDOWN = 0x0100;
    const int VK_ESCAPE = 0x1B;
    const int BM_CLICK = 0x00F5;
    const int WM_CLOSE = 0x0010;
    const int TDM_CLICK_BUTTON = 0x0400 + 102;
    const int IDCANCEL = 2;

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
