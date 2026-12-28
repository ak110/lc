using Launcher.Infrastructure;

namespace Launcher.Core;

public sealed class SendToDrafts : ConfigStore
{
    const int Capacity = 20;

    public List<SendToDraft> Items { get; set; } = [];

    public static ConfigFile<SendToDrafts> Store { get; } = new(".drafts.dat", protectOriginal: false);

    public static SendToDraft? Find(string file, string? baseName = null) =>
        Store.Load(baseName).Value.DraftOf(file);

    public static bool Keep(string file, Command command, string? baseName = null) =>
        Save(file, command, _ => true, baseName) is not null;

    public static SendToDraft? KeepAfterFailure(string file, Command command, SendToDraft? kept) =>
        Save(file, command, current => current is null || current.Matches(kept), null);

    static SendToDraft? Save(string file, Command command, Func<SendToDraft?, bool> canReplace, string? baseName)
    {
        SendToDraft? saved = null;
        bool success = Store.ModifyAndSave(drafts =>
        {
            if (!canReplace(drafts.DraftOf(file))) return false;
            drafts.Items.RemoveAll(item => PathHelper.EqualsPath(item.File, file));
            saved = new SendToDraft { File = file, Command = command.Clone(), Revision = Guid.NewGuid() };
            drafts.Items.Add(saved);
            if (Capacity < drafts.Items.Count) drafts.Items.RemoveRange(0, drafts.Items.Count - Capacity);
            return true;
        }, _ => { }, _ => { }, baseName);
        return success ? saved : null;
    }

    public static bool Discard(SendToDraft? kept, string? baseName = null) =>
        kept is null || Store.ModifyAndSave(drafts =>
            drafts.Items.RemoveAll(item => PathHelper.EqualsPath(item.File, kept.File)
                && item.Matches(kept)) > 0, _ => { }, _ => { }, baseName);

    SendToDraft? DraftOf(string file) => Items.Find(item => PathHelper.EqualsPath(item.File, file));
}

public sealed class SendToDraft
{
    public string File { get; set; } = "";
    public Command Command { get; set; } = new();
    public Guid Revision { get; set; }

    internal bool Matches(SendToDraft? kept) =>
        kept is not null && Revision == kept.Revision
            && (Revision != Guid.Empty || SameContent(Command, kept.Command));

    public static bool SameContent(Command? left, Command? right) =>
        left?.StoredDefinition() == right?.StoredDefinition();
}
