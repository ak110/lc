using Launcher.Infrastructure;

namespace Launcher.Win32;

public sealed class IconLoadedEventArgs : EventArgs
{
    public System.Drawing.Icon? Icon { get; }
    public string FileName { get; set; }
    public bool Small { get; set; }
    public object? Arg { get; }
    public int Generation { get; }
    public IconLoadedEventArgs(System.Drawing.Icon? icon, string fileName, bool small, object? arg, int generation)
    {
        Icon = icon;
        FileName = fileName;
        Small = small;
        Arg = arg;
        Generation = generation;
    }
}

/// <summary>
/// アイコン非同期読み込み。
/// Shell APIのSTA制約のためTask.Run(ThreadPool/MTA)は使用不可。
///
/// ワーカースレッドはコンストラクタで一括起動され、Disposeまで長寿命で生存する。
/// Clear()はキュードレイン+世代インクリメントのみでスレッドの停止・再作成は行わない。
///
/// Shell API (SHGetFileInfo) は高並行度で不安定になるため、ワーカー数は
/// ProcessorCount等の動的な値ではなく用途別の固定値を使用する。
/// グリッド全体用は8本固定、フォルダポップアップメニュー用にメニューごとに生成するインスタンスは4本とする。
/// 詳細は .claude/rules/threading.md「アイコンローダーの並行度」節を参照。
/// </summary>
public sealed class AsyncIconLoader : IDisposable
{
    const int DefaultWorkerCount = 8;
    const int MaxRetries = 2;

    readonly Queue<Request> queue = new();
    readonly Func<string, bool, int?, System.Drawing.Icon?> extractIcon;
    readonly FaviconCache _faviconCache;
    volatile int generation;
    volatile bool disposed;

    struct Request
    {
        public string FileName;
        public bool Small;
        public int? IconSize;
        public object? Arg;
        public int Generation;
        public int RetryCount;
        public Request(string fileName, bool small, int? iconSize, object? arg, int generation)
        {
            FileName = fileName;
            Small = small;
            IconSize = iconSize;
            Arg = arg;
            Generation = generation;
            RetryCount = 0;
        }
    }

    public int Generation => generation;

    public bool IsDisposed => disposed;

    public event EventHandler<IconLoadedEventArgs>? IconLoaded;

    public AsyncIconLoader(
        int workerCount = DefaultWorkerCount,
        ThreadPriority threadPriority = ThreadPriority.Normal,
        Func<string, bool, System.Drawing.Icon?>? extractIcon = null)
    {
        _faviconCache = new FaviconCache(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "favicons"));
        this.extractIcon = extractIcon is not null
            ? (fileName, small, _) => extractIcon(fileName, small)
            : DefaultExtractIcon;
        for (int i = 0; i < workerCount; i++)
        {
            var thread = new Thread(OnThread);
            thread.SetApartmentState(ApartmentState.STA); // Shell API (SHGetFileInfo) にはSTAが必須
            thread.IsBackground = true;
            thread.Priority = threadPriority;
            thread.Start();
        }
    }

    System.Drawing.Icon? DefaultExtractIcon(string fileName, bool small, int? iconSize)
    {
        string path = PathHelper.ExpandRegisteredPath(fileName);
        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return _faviconCache.Get(path, iconSize ?? (small ? 16 : 32));
        }

        // シェル名前空間パス ("::{CLSID}"や"shell:xxx"形式) はPIDL経由で取得
        if (path.StartsWith("::", StringComparison.Ordinal)
            || path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            return IconExtractor.ExtractIconByShellNamespace(path, small);
        }

        string resolved = FileHelper.ResolveExecutable(path);
        return IconExtractor.ExtractAssociatedIcon(resolved, small);
    }

    public void Clear()
    {
        lock (queue)
        {
            generation++;
            queue.Clear();
        }
    }

    public void Load(string fileName, bool small, object? arg, int? iconSize = null) =>
        Enqueue(new Request(fileName, small, iconSize, arg, generation));

    void Enqueue(Request request)
    {
        lock (queue)
        {
            if (disposed || request.Generation != generation) return;
            queue.Enqueue(request);
            Monitor.Pulse(queue);
        }
    }

    void OnThread()
    {
        try
        {
            while (true)
            {
                Request request;
                lock (queue)
                {
                    while (!disposed && queue.Count == 0) Monitor.Wait(queue);
                    if (disposed) return;
                    request = queue.Dequeue();
                }
                ProcessRequest(request);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    void ProcessRequest(Request r)
    {
        if (r.Generation != generation) return;

        System.Drawing.Icon? icon = null;
        try
        {
            icon = extractIcon(r.FileName, r.Small, r.IconSize);

            if (r.Generation != generation)
            {
                icon?.Dispose();
                return;
            }
        }
        catch (Exception e) when (e is not OperationCanceledException and not ObjectDisposedException)
        {
            DiagnosticLog.Warn(
                "IconLoader.Load",
                $"アイコン読み込み失敗 (retry={r.RetryCount}): {e.GetType().Name}",
                $"対応不要（{MaxRetries}回まで再試行し、読み込めなければアイコンなしで表示を継続する）");
            icon?.Dispose();

            if (r.Generation != generation) return;
            if (r.RetryCount < MaxRetries)
            {
                Thread.Sleep(50);
                r.RetryCount++;
                Enqueue(r);
                return;
            }
            icon = null;
        }

        try
        {
            CallEvent(r, icon);
        }
#pragma warning disable CA1031
        catch (Exception e)
#pragma warning restore CA1031
        {
            DiagnosticLog.Error("IconLoader.Load", e, "対応不要（このアイコンの反映を中止し、読み込みを継続した）");
            icon?.Dispose();
        }
    }

    private void CallEvent(Request r, System.Drawing.Icon? icon)
    {
        EventHandler<IconLoadedEventArgs>? handler = IconLoaded;
        if (handler is null)
        {
            icon?.Dispose();
            return;
        }

        handler(this, new IconLoadedEventArgs(
            icon, r.FileName, r.Small, r.Arg, r.Generation));
    }

    public void Dispose()
    {
        lock (queue)
        {
            if (disposed) return;
            disposed = true;
            generation++;
            queue.Clear();
            Monitor.PulseAll(queue);
        }
    }
}
