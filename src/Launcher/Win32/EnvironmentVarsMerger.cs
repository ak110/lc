using System.Text.RegularExpressions;

namespace Launcher.Win32;

public static partial class EnvironmentVarsMerger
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
        foreach (string name in merged.Keys)
            Expand(name);
        return expanded;

        string Expand(string name)
        {
            if (expanded.TryGetValue(name, out var result)) return result;
            pending.Add(name);
            int length = merged[name].Length;
            result = VariableReference().Replace(merged[name], match =>
            {
                string key = match.Groups[1].Value;
                if (pending.Contains(key)) return match.Value;
                // 今回削除された変数は、反映前のプロセスにはまだ残っている。 pyfltr: allow-comment
                string? replacement = merged.ContainsKey(key) ? Expand(key)
                    : previous?.ContainsKey(key) == true ? null : Environment.GetEnvironmentVariable(key);
                if (replacement is null) return match.Value;
                const int MaxVariableLength = 32767;
                int next = length - match.Length + replacement.Length;
                if (next > MaxVariableLength) return match.Value;
                length = next;
                return replacement;
            });
            pending.Remove(name);
            expanded[name] = result;
            return result;
        }
    }

    [GeneratedRegex("%([^%]+)%")]
    private static partial Regex VariableReference();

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
