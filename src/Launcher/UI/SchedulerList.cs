using Launcher.Core;

namespace Launcher.UI;

internal sealed class SchedulerList<T>(
    Form owner, ListBox list, DraftNode draft, string newKey,
    Func<T, object> editKey, Func<T, T> cloneAsNew, Func<T, string> describe,
    Func<T, string, DraftNode, Form> createEditor) where T : class
{
    public void Add(T item, Action<T>? onRegistered = null)
    {
        using var editor = createEditor(item, "登録", draft.Child(newKey));
        if (editor.ShowDialogOver(owner) != DialogResult.OK) return;
        onRegistered?.Invoke(item);
        FormsHelper.Insert(list, item);
    }

    public void CloneSelected()
    {
        if (list.SelectedItem is not T selected) return;
        if (!ConfirmDialog.Show(owner, $"{describe(selected)}を複製しますか？", owner.Text,
            "複製", MessageBoxIcon.Question)) return;
        FormsHelper.Insert(list, cloneAsNew(selected));
    }

    public void EditSelected()
    {
        if (list.SelectedItem is not T selected) return;
        using var editor = createEditor(selected, "変更", draft.Child(editKey(selected)));
        if (editor.ShowDialogOver(owner) == DialogResult.OK)
        {
            list.Items[list.SelectedIndex] = selected;
        }
    }

    public void DeleteSelected()
    {
        if (list.SelectedItem is not T selected) return;
        if (ConfirmDialog.ShowDelete(owner, describe(selected))) FormsHelper.RemoveSelected(list);
    }
}
