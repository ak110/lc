using Launcher.Infrastructure;

namespace Launcher.Core;

public sealed class SendToDrafts : ConfigStore
{
    const int Capacity = 20;

    public List<SendToDraft> Items { get; set; } = [];

    public static ConfigFile<SendToDrafts> Store { get; } = new(".drafts.dat", protectOriginal: false);

    public static Command? Find(string file, string? baseName = null) => Store.Load(baseName).Value.DraftOf(file);

    public static bool Keep(string file, Command command, string? baseName = null) =>
        Store.ModifyAndSave(drafts =>
        {
            drafts.Items.RemoveAll(item => PathHelper.EqualsPath(item.File, file));
            drafts.Items.Add(new SendToDraft { File = file, Command = command });
            if (Capacity < drafts.Items.Count) drafts.Items.RemoveRange(0, drafts.Items.Count - Capacity);
            return true;
        }, _ => { }, _ => { }, baseName);

    public static bool Discard(string file, Command? kept, string? baseName = null) =>
        kept is null || Store.ModifyAndSave(drafts =>
            drafts.Items.RemoveAll(item => PathHelper.EqualsPath(item.File, file)
                && SameContent(item.Command, kept)) > 0, _ => { }, _ => { }, baseName);

    public static bool SameContent(Command? left, Command? right) =>
        left?.StoredDefinition() == right?.StoredDefinition();

    Command? DraftOf(string file) => Items.Find(item => PathHelper.EqualsPath(item.File, file))?.Command;
}

public sealed class SendToDraft
{
    public string File { get; set; } = "";
    public Command Command { get; set; } = new();
}
