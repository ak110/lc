using System.Text;

namespace Launcher.Win32;

public static class EnvironmentVarsMerger
{
    // Explorer 互換: システム + ユーザーを連結する変数名
    private static readonly string[] PathLikeVars = ["Path", "PATHEXT", "LIBPATH", "OS2LIBPATH"];

    public static Dictionary<string, string> Merge(
        IReadOnlyList<KeyValuePair<string, string>> systemRaw,
        IReadOnlyList<KeyValuePair<string, string>> userRaw,
        IReadOnlyDictionary<string, string>? previous = null)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, value) in systemRaw)
        {
            merged[name] = value;
        }

        foreach (var (name, value) in userRaw)
        {
            if (IsPathLike(name)
                && merged.TryGetValue(name, out string? sysValue)
                && !string.IsNullOrEmpty(sysValue))
            {
                merged[name] = sysValue.TrimEnd(';') + ";" + value;
            }
            else
            {
                merged[name] = value;
            }
        }

        // ログイン時とプロセス起動時にWindowsが決めた値を、マシンの既定値より優先する。 pyfltr: allow-comment
        merged.Remove("USERNAME");
        merged.Remove("PROCESSOR_ARCHITECTURE");

        var expanded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in merged.Keys.Order(StringComparer.OrdinalIgnoreCase))
            Expand(name);
        return expanded;

        string Expand(string name)
        {
            if (expanded.TryGetValue(name, out var result)) return result;
            pending.Add(name);
            string raw = merged[name];
            var output = new StringBuilder();
            int copied = 0;
            int start = raw.IndexOf('%');
            while (start >= 0)
            {
                int end = raw.IndexOf('%', start + 1);
                if (end < 0) break;
                string key = raw[(start + 1)..end];
                // 未定義の候補の末尾は、次の参照の先頭かもしれない（100%;%JAVA_HOME%）。 pyfltr: allow-comment
                const int MaxVariableLength = 32767;
                string? value = ExpandReference(key);
                if (value is null || output.Length + (start - copied) + value.Length + (raw.Length - end - 1) > MaxVariableLength)
                {
                    start = end;
                    continue;
                }
                output.Append(raw, copied, start - copied).Append(value);
                copied = end + 1;
                start = raw.IndexOf('%', copied);
            }
            output.Append(raw.AsSpan(copied));
            pending.Remove(name);
            return expanded[name] = output.ToString();
        }

        string? ExpandReference(string key)
        {
            if (key.Length == 0 || pending.Contains(key)) return null;
            if (merged.ContainsKey(key)) return Expand(key);
            // 今回削除された変数は、反映前のプロセスにはまだ残っている。 pyfltr: allow-comment
            return previous?.ContainsKey(key) == true ? null : Environment.GetEnvironmentVariable(key);
        }
    }

    private static bool IsPathLike(string name)
    {
        foreach (string p in PathLikeVars)
        {
            if (string.Equals(name, p, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
