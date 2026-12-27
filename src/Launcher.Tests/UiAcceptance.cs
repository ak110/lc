using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

[CollectionDefinition("UI受入", DisableParallelization = true)]
public sealed class UiAcceptanceCollection;

internal static class UiAcceptance
{
    public static void Run(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                TestDesktopIsolation.AttachCurrentThread();
                TestDesktopIsolation.AssertIsolatedIfEnabled();
                action();
            }
            catch (Exception ex) when ((failure = ExceptionDispatchInfo.Capture(ex)) is not null)
            {
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(60)).Should().BeTrue(
            "UI受入の操作が60秒で終わらなかった。閉じないモーダルや戻らない待機を、この試験だけを"
            + "`dotnet test --filter`で再実行して60秒より前に取ったテストホストのダンプ（`--blame-hang --blame-hang-timeout 50s`）から調べる。"
            + "STAスレッドは残るため、同じ実行の後続の失敗はこの失敗の影響を受けうる");
        failure?.Throw();
    }

    public static void InspectDialog(Form dialog, Action inspect, Form? owner = null)
    {
        ExceptionDispatchInfo? failure = null;
        dialog.Shown += (_, _) =>
        {
            try
            {
                inspect();
            }
            catch (Exception ex) when ((failure = ExceptionDispatchInfo.Capture(ex)) is not null)
            {
            }
            finally
            {
                dialog.Close();
            }
        };
        Launcher.UI.FormsHelper.ShowDialogOver(dialog, owner);
        failure?.Throw();
    }

    /// <summary>
    /// キー入力を対象コントロールの通常の入力前処理へ送る。キー状態はこのSTAだけで変更して元へ戻す。
    /// SendKeysは前景の別アプリへ届きうるため、受入対象のコントロールへ限定する。
    /// </summary>
    public static void PreProcessShortcut(Control control, Keys keys)
    {
        var original = new byte[256];
        GetKeyboardState(original).Should().BeTrue();
        var state = new byte[256];
        if ((keys & Keys.Alt) != 0) state[(int)Keys.Menu] = 0x80;
        if ((keys & Keys.Control) != 0) state[(int)Keys.ControlKey] = 0x80;
        if ((keys & Keys.Shift) != 0) state[(int)Keys.ShiftKey] = 0x80;
        try
        {
            SetKeyboardState(state).Should().BeTrue();
            var message = Message.Create(control.Handle, (keys & Keys.Alt) != 0 ? 0x0104 : 0x0100, (nint)(keys & Keys.KeyCode), nint.Zero);
            control.PreProcessMessage(ref message).Should().BeTrue();
        }
        finally
        {
            SetKeyboardState(original).Should().BeTrue();
        }
    }

    public static ContextMenuStrip? VisibleMenu(Control source)
    {
        ContextMenuStrip? menu = null;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (Control.FromHandle(window) is ContextMenuStrip { Visible: true } popup && popup.SourceControl == source)
                menu = popup;
            return menu is null;
        }, 0);
        return menu;
    }

    public static void PressMouse(Control control, bool loseCapture = false)
    {
        var original = new byte[256];
        GetKeyboardState(original).Should().BeTrue();
        var state = new byte[256];
        state[(int)Keys.LButton] = 0x80;
        try
        {
            SetKeyboardState(state).Should().BeTrue();
            nint position = (control.Height / 2 << 16) | 8;
            SendMessage(control.Handle, WM_LBUTTONDOWN, 1, position);
            if (loseCapture) control.Capture = false;
            else SendMessage(control.Handle, WM_LBUTTONUP, 0, position);
        }
        finally
        {
            SetKeyboardState(original).Should().BeTrue();
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetKeyboardState([Out] byte[] state);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetKeyboardState(byte[] state);

    public static void OperateChild<TForm>(Action open, Action<TForm> operate) where TForm : Form
    {
        Exception? failure = null;
        bool operated = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        timer.Tick += (_, _) =>
        {
            var child = Application.OpenForms.OfType<TForm>().SingleOrDefault(form => form.Visible);
            if (child is null) return;
            timer.Stop();
            operated = true;
            try
            {
                operate(child);
            }
            catch (Exception ex) when ((failure = ex) is not null)
            {
                child.Controls.Find("buttonCancel", true).OfType<Button>().Single().PerformClick();
            }
        };
        timer.Start();
        open();
        if (failure is not null) throw new InvalidOperationException($"{typeof(TForm).Name}の操作に失敗した", failure);
        operated.Should().BeTrue($"{typeof(TForm).Name}が開く");
    }

    // WinFormsの独自ボタンのIDは100から始まり、キャンセルはIDCANCELのままである。 pyfltr: allow-comment
    public static void AnswerConfirm(bool accept, Action open) =>
        PostToNativeDialog(TDM_CLICK_BUTTON, accept ? 100 : 2, open);

    public static void CloseMessageBox(Action open, Action? whileOpen = null) =>
        PostToNativeDialog(WM_CLOSE, 0, open, whileOpen);

    static void PostToNativeDialog(int message, nint wParam, Action open, Action? whileOpen = null)
    {
        bool answered = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 10 };
        timer.Tick += (_, _) => EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var text = new StringBuilder(256);
            if (GetClassName(window, text, text.Capacity) == 0 || text.ToString() != "#32770") return true;
            // 案内に続けて確認が開く時に取り違えないよう、選択肢のある確認だけが持つ部品で見分ける。 pyfltr: allow-comment
            bool isConfirm = FindWindowEx(window, 0, "DirectUIHWND", null) != 0;
            if (isConfirm != (message == TDM_CLICK_BUTTON)) return true;
            timer.Stop();
            answered = true;
            whileOpen?.Invoke();
            PostMessage(window, message, wParam, 0);
            return false;
        }, 0);
        timer.Start();
        open();
        answered.Should().BeTrue("確認か案内が開く");
    }

    const int WM_CLOSE = 0x0010;
    const int WM_LBUTTONDOWN = 0x0201;
    const int WM_LBUTTONUP = 0x0202;
    const int TDM_CLICK_BUTTON = 0x0400 + 102;

    delegate bool EnumThreadWindowsCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool EnumThreadWindows(uint thread, EnumThreadWindowsCallback callback, nint parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent, nint after, string className, string? title);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(nint window, StringBuilder name, int capacity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);
}
