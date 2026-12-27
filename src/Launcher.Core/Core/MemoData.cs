using Launcher.Infrastructure;

namespace Launcher.Core;

public sealed class MemoData : ConfigStore
{
    public const int DefaultClosedTabsLimit = 10;

    public List<MemoTab> Tabs { get; set; } = new List<MemoTab>();
    public int CurrentTabIndex { get; set; }

    public List<MemoTab> ClosedTabs { get; set; } = new List<MemoTab>();
    public int ClosedTabsLimit { get; set; } = DefaultClosedTabsLimit;

    public Point WindowPos { get; set; } = Point.Empty;
    public Size WindowSize { get; set; } = Size.Empty;

    public string FontName { get; set; } = "Consolas";
    public float FontSize { get; set; } = 11f;

    public bool Save(Action<ConfigSaveFailure> notify, string? baseName = null) => Store.Save(this, notify, baseName);

    public static ConfigLoadResult<MemoData> Load(string? baseName = null) => Store.Load(baseName);

    public static ConfigFile<MemoData> Store { get; } = new(".memo.cfg");
}

public sealed class MemoTab
{
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
}
