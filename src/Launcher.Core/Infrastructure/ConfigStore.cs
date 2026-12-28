using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace Launcher.Infrastructure;

public class ConfigStore
{
    public static string DefaultBaseName
    {
        get
        {
            return Path.ChangeExtension(Environment.ProcessPath, null)!;
        }
    }

    internal byte[]? LastGood { get; set; }

    internal byte[] SerializeToBytes()
    {
        using var buffer = new MemoryStream();
        using (var writer = new ConfigXmlWriter(buffer) { Formatting = Formatting.Indented })
            new XmlSerializer(GetType()).Serialize(writer, this);
        return buffer.ToArray();
    }

    sealed class ConfigXmlWriter(Stream output) : XmlTextWriter(output, new UTF8Encoding(false))
    {
        public override void WriteString(string? text)
        {
            if (text is null) return;
            StringBuilder? filtered = null;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (XmlConvert.IsXmlChar(text[i])) continue;
                if (char.IsSurrogatePair(text, i))
                {
                    i++;
                    continue;
                }
                filtered ??= new StringBuilder(text.Length);
                filtered.Append(text, start, i - start);
                start = i + 1;
            }
            base.WriteString(filtered?.Append(text, start, text.Length - start).ToString() ?? text);
        }
    }

    internal static void WriteAtomic(string fileName, byte[] content)
    {
        string temporary = fileName + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            MoveFileWithRetry(temporary, fileName);
        }
        catch
        {
            IoFailureHandler.IgnoreIoErrors(() => File.Delete(temporary));
            throw;
        }
    }

    static void MoveFileWithRetry(string source, string dest)
    {
        const int maxRetries = 2;
        const int retryDelayMs = 50;
        for (int i = 0; ; i++)
        {
            try
            {
                File.Move(source, dest, true);
                return;
            }
            catch (Exception ex) when (i < maxRetries && (ex is IOException || ex is UnauthorizedAccessException))
            {
                Thread.Sleep(retryDelayMs);
            }
            catch
            {
                IoFailureHandler.IgnoreIoErrors(() => File.Delete(source));
                throw;
            }
        }
    }

    public static T DeserializeFromStream<T>(Stream stream)
    {
        XmlSerializer formatter = new XmlSerializer(typeof(T));
        return (T)(formatter.Deserialize(stream) ?? throw new XmlException("設定のルート要素に値がありません。"));
    }

    internal static IDisposable Lock(string fileName)
    {
        string mutexName = fileName.ToLowerInvariant().Replace('\\', '/');
        var mutex = new Mutex(false, mutexName);
        try
        {
            if (!mutex.WaitOne(30000))
            {
                throw new TimeoutException("設定ファイルのロック取得がタイムアウトした");
            }
        }
        catch (AbandonedMutexException)
        {
        }
        catch
        {
            mutex.Dispose();
            throw;
        }
        return new MutexLock(mutex);
    }

    private sealed class MutexLock : IDisposable
    {
        private Mutex? mutex;

        public MutexLock(Mutex mutex)
        {
            this.mutex = mutex;
        }

        public void Dispose()
        {
            if (mutex is not null)
            {
                mutex.ReleaseMutex();
                mutex.Close();
                mutex = null;
            }
        }
    }
}
