using System.Text.Json;
using Launcher.Core;

namespace Launcher.UI;

public static class DialogDraft
{
    public static void Attach<T>(Form form, DraftNode draft, Button cancel, T original, Action<T> show, Func<T> read)
        where T : class
    {
        show(original);
        string unchanged = JsonSerializer.Serialize(read());
        var kept = draft.Value as T;

        if (kept is not null)
        {
            var previous = kept;
            var button = AddRestoreButton(form, cancel);
            button.Click += (_, _) =>
            {
                kept = null;
                show(previous);
                form.SelectNextControl(null, true, true, true, false);
                button.Visible = false;
            };
            HideOnEdit(form, button, IsChanged);
        }

        form.FormClosing += (_, _) =>
        {
            if (form.DialogResult == DialogResult.OK) draft.Value = null;
            else draft.Value = IsChanged() ? read() : kept;
        };

        bool IsChanged() => JsonSerializer.Serialize(read()) != unchanged;
    }

    static Button AddRestoreButton(Form form, Button cancel)
    {
        var footer = cancel.Parent!;
        var accept = (Button)form.AcceptButton!;
        var button = new Button
        {
            Name = "buttonRestoreDraft",
            Text = "前回の書きかけを戻す",
            Location = new Point(footer.ClientSize.Width - cancel.Right, cancel.Top),
            Size = new Size(cancel.Width * 2, cancel.Height),
            Anchor = (cancel.Anchor & ~AnchorStyles.Right) | AnchorStyles.Left,
            TabIndex = accept.TabIndex,
            UseVisualStyleBackColor = true,
        };
        accept.TabIndex++;
        cancel.TabIndex++;
        footer.Controls.Add(button);
        return button;
    }

    static void HideOnEdit(Control parent, Button button, Func<bool> isChanged)
    {
        foreach (Control control in parent.Controls)
        {
            if (control == button) continue;
            switch (control)
            {
                // NumericUpDownのValueは読むと入力途中の文字を書き換えるため、文字の入力では値を比べない。 pyfltr: allow-comment
                case TextBoxBase text:
                    text.TextChanged += Hide;
                    break;
                case CheckBox checkBox:
                    checkBox.CheckedChanged += Hide;
                    break;
                case RadioButton radioButton:
                    radioButton.CheckedChanged += Hide;
                    break;
                case ComboBox comboBox:
                    comboBox.SelectedIndexChanged += Hide;
                    break;
                // 一覧の中身はボタンとダブルクリックだけで変わり、変わったことを知らせるイベントがない。 pyfltr: allow-comment
                case Button other:
                    other.Click += HideIfChanged;
                    break;
                case ListBox list:
                    list.DoubleClick += HideIfChanged;
                    break;
            }
            HideOnEdit(control, button, isChanged);
        }

        void Hide(object? sender, EventArgs e) => button.Visible = false;

        void HideIfChanged(object? sender, EventArgs e)
        {
            if (button.Visible && isChanged()) button.Visible = false;
        }
    }
}
