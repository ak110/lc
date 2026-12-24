using System.ComponentModel;
using System.Diagnostics;
using Launcher.Win32;

namespace Launcher.Infrastructure;

public sealed class SingleInstance : IDisposable
{
    Mutex? mutex;
    bool firstRun;

    public SingleInstance() : this(GetMutexName()) { }

    private static string GetMutexName()
    {
        string moduleFileName = Environment.ProcessPath!;
        string mutexName = moduleFileName.ToLowerInvariant().Replace('\\', '/');
        return mutexName;
    }

    public SingleInstance(string mutexName)
    {
        try
        {
            mutex = new Mutex(false, mutexName);
            firstRun = mutex.WaitOne(0, false);
        }
        catch (IOException)
        {
            firstRun = false;
        }
        catch (UnauthorizedAccessException)
        {
            firstRun = false;
        }
        catch (AbandonedMutexException)
        {
            firstRun = true;
        }
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        // 閉じるだけでは、ほかのプロセスが同じmutexを開いている間、所有したままになり、再起動で起動した側が二重起動と判定する。 pyfltr: allow-comment
        if (firstRun) mutex?.ReleaseMutex();
        mutex?.Close();
    }

    public bool FirstRun
    {
        get { return firstRun; }
    }

    public static void SetActive(string executable)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable));
        try
        {
            var instances = processes.Where(process => process.Id != Environment.ProcessId
                && string.Equals(ReadFileName(process), executable, StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var process in instances)
            {
                var handle = process.MainWindowHandle;
                if (handle == IntPtr.Zero) continue;
                NativeMethods.SetForegroundWindow(handle);
                NativeMethods.BringWindowToTop(handle);
            }
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    static string? ReadFileName(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        // 管理者として動くプロセスの場所は読めず、終わったプロセスの場所は残らない。 pyfltr: allow-comment
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
