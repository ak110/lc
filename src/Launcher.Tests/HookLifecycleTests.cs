using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using FluentAssertions;
using Launcher.Core;
using Launcher.Win32;
using Xunit;
using Xunit.Abstractions;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class HookLifecycleTests(ITestOutputHelper output)
{
    [WindowsUiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void 登録スレッド終了でOSが解除したフックを繰り返し回収できる(bool mouse)
    {
        using var trace = new StringWriter();
        using var listener = new TextWriterTraceListener(trace);
        Trace.Listeners.Add(listener);
        try
        {
            UiAcceptance.Run(() =>
            {
                if (mouse) Hook.SetMouseHook();
                else Hook.SetKeyHook();
            });
            Action unregister = mouse ? Hook.UnsetMouseHook : Hook.UnsetKeyHook;
            var error = Record.Exception(unregister);
            if (error is Win32Exception nativeError) output.WriteLine($"UNREGISTER_ERROR={nativeError.NativeErrorCode}");
            error.Should().BeNull();
            unregister.Should().NotThrow();
            listener.Flush();
            trace.ToString().Should().Contain("alreadyRemoved=true error=1404");
        }
        finally
        {
            Trace.Listeners.Remove(listener);
            listener.Flush();
            output.WriteLine(trace.ToString());
        }
    }

    [WindowsUiFact]
    public void 登録したスレッドがメッセージを処理しなくてもフックの専用スレッドで入力を受ける()
    {
        var managerType = typeof(Launcher.UI.ConfigForm).Assembly.GetType("Launcher.UI.HookManager", throwOnError: true)!;
        var manager = Activator.CreateInstance(managerType, (Func<Config>)(() => new Config()),
            (Func<IntPtr>)(() => IntPtr.Zero), (Action<Action>)(_ => { }))!;
        void Call(string name)
        {
            try { managerType.GetMethod(name)!.Invoke(manager, null); }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            }
        }

        int callerThread = Environment.CurrentManagedThreadId;
        using var received = new ManualResetEventSlim();
        int hookThread = 0;
        void OnKey(object? sender, KeyHookEventArgs e)
        {
            if (e.HookStruct.vkCode != UnassignedKey) return;
            hookThread = Environment.CurrentManagedThreadId;
            received.Set();
        }

        Hook.KeyHook += OnKey;
        try
        {
            Call("Register");
            try
            {
                keybd_event(UnassignedKey, 0, 0, IntPtr.Zero);
                keybd_event(UnassignedKey, 0, KeyUp, IntPtr.Zero);
                received.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                hookThread.Should().NotBe(callerThread);
            }
            finally
            {
                Call("Unregister");
            }
            received.Reset();
            keybd_event(UnassignedKey, 0, 0, IntPtr.Zero);
            keybd_event(UnassignedKey, 0, KeyUp, IntPtr.Zero);
            received.Wait(TimeSpan.FromMilliseconds(500)).Should().BeFalse();
        }
        finally
        {
            Hook.KeyHook -= OnKey;
        }
    }

    const byte UnassignedKey = 0x88;
    const uint KeyUp = 0x0002;

    [DllImport("user32.dll")]
    static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, IntPtr dwExtraInfo);
}
