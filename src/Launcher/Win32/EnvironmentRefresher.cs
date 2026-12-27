using Microsoft.Win32;

namespace Launcher.Win32;

/// <summary>
/// レジストリから環境変数を読み込み、現在のプロセスの環境ブロックに反映する。
/// WM_SETTINGCHANGE (lParam="Environment") を受け取った際に呼び出すことで、
/// 環境変数の変更を子プロセスに伝搬できる (ShellExecuteEx は親プロセスの
/// 環境ブロックを継承するため)。
/// </summary>
/// <remarks>
/// マージ規則の詳細は <see cref="EnvironmentVarsMerger"/> を参照。
/// </remarks>
public sealed class EnvironmentRefresher
{
    const string SystemEnvKeyPath = @"System\CurrentControlSet\Control\Session Manager\Environment";
    const string UserEnvKeyPath = @"Environment";

    Dictionary<string, string> previous = ReadRegistryVars();

    public bool Refresh()
    {
        var newVars = ReadRegistryVars(previous);
        var current = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in newVars.Keys.Concat(previous.Keys))
            current[name] = Environment.GetEnvironmentVariable(name);

        var updates = ComputeRefreshDiff(newVars, current, previous);
        foreach (var (name, value) in updates)
            Environment.SetEnvironmentVariable(name, value);
        previous = newVars;
        return updates.Count > 0;
    }

    public static IReadOnlyList<KeyValuePair<string, string?>> ComputeRefreshDiff(
        IReadOnlyDictionary<string, string> newRegistryVars,
        IReadOnlyDictionary<string, string?> currentProcessVars,
        IReadOnlyDictionary<string, string> previous)
    {
        var updates = new List<KeyValuePair<string, string?>>();
        foreach (var (name, value) in newRegistryVars)
        {
            if (string.Equals(previous.GetValueOrDefault(name), value, StringComparison.Ordinal)) continue;
            if (!string.Equals(currentProcessVars.GetValueOrDefault(name), value, StringComparison.Ordinal))
                updates.Add(new(name, value));
        }

        foreach (string name in previous.Keys)
        {
            if (!newRegistryVars.ContainsKey(name))
                updates.Add(new(name, null));
        }
        return updates;
    }

    static Dictionary<string, string> ReadRegistryVars(IReadOnlyDictionary<string, string>? previous = null)
    {
        var systemRaw = ReadKey(Registry.LocalMachine, SystemEnvKeyPath);
        var userRaw = ReadKey(Registry.CurrentUser, UserEnvKeyPath);
        return EnvironmentVarsMerger.Merge(systemRaw, userRaw, previous);
    }

    static List<KeyValuePair<string, string>> ReadKey(RegistryKey root, string subKey)
    {
        var list = new List<KeyValuePair<string, string>>();
        using RegistryKey? key = root.OpenSubKey(subKey);
        if (key is null) return list;

        foreach (string name in key.GetValueNames())
        {
            // DoNotExpandEnvironmentNames で生値を取得し、展開は EnvironmentVarsMerger.Merge で一括
            object? raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is string s)
            {
                list.Add(new KeyValuePair<string, string>(name, s));
            }
        }
        return list;
    }
}
