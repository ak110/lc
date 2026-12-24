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

        if (draft.Value is T restored)
        {
            show(restored);
            AddRestoredNotice(form, cancel, () =>
            {
                draft.Discard();
                show(original);
            });
        }

        form.FormClosing += (_, _) =>
        {
            var current = read();
            bool changed = JsonSerializer.Serialize(current) != unchanged;
            draft.Value = form.DialogResult != DialogResult.OK && changed ? current : null;
        };
    }

    static void AddRestoredNotice(Form form, Button cancel, Action reset)
    {
        int margin = form.ClientSize.Width - cancel.Right;
        var accept = (Button)form.AcceptButton!;
        var button = new Button
        {
            Name = "buttonResetDraft",
            Text = "元に戻す",
            Location = new Point(margin, cancel.Top),
            Size = cancel.Size,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            TabIndex = accept.TabIndex,
            UseVisualStyleBackColor = true,
        };
        var label = new Label
        {
            Name = "labelDraft",
            Text = "前回の書きかけ",
            Location = new Point(button.Right, cancel.Top),
            Size = new Size(cancel.Width * 6 / 5, cancel.Height),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        button.Click += (_, _) =>
        {
            if (!ConfirmDialog.Show(form, "書きかけを捨てて、元の内容に戻しますか？", "確認",
                "元に戻す", MessageBoxIcon.Warning)) return;
            reset();
            form.SelectNextControl(null, true, true, true, false);
            button.Visible = label.Visible = false;
        };
        accept.TabIndex++;
        cancel.TabIndex++;
        form.Controls.Add(button);
        form.Controls.Add(label);
    }
}
