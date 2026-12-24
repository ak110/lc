using Launcher.Infrastructure;

namespace Launcher.Core;

public sealed class SendToDrafts : ConfigStore
{
    const int Capacity = 20;

    public List<SendToDraft> Items { get; set; } = [];

    public static ConfigFile<SendToDrafts> Store { get; } = new(".drafts.dat", protectOriginal: false);

    public static Command? Find(string file, string? baseName = null) => Store.Load(baseName).Value.DraftOf(file);

    public static bool Keep(string file, Command command, string? baseName = null) =>
        Replace(file, new SendToDraft { File = file, Command = command }, baseName);

    public static bool Discard(string file, string? baseName = null)
    {
        var loaded = Store.Load(baseName);
        bool readable = loaded.Status != ConfigLoadStatus.Failed || ConfigFailure.IsXml(loaded.Error!);
        return readable && (loaded.Value.DraftOf(file) is null || Replace(file, null, baseName));
    }

    Command? DraftOf(string file) => Items.Find(item => PathHelper.EqualsPath(item.File, file))?.Command;

    static bool Replace(string file, SendToDraft? draft, string? baseName) =>
        Store.ModifyAndSave(drafts =>
        {
            drafts.Items.RemoveAll(item => PathHelper.EqualsPath(item.File, file));
            if (draft is not null) drafts.Items.Add(draft);
            if (Capacity < drafts.Items.Count) drafts.Items.RemoveRange(0, drafts.Items.Count - Capacity);
        }, _ => { }, _ => { }, baseName);
}

public sealed class SendToDraft
{
    public string File { get; set; } = "";
    public Command Command { get; set; } = new();
}
