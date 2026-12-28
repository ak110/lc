using System.Text.RegularExpressions;

namespace Launcher.UI;

public sealed class FindReplaceDialog : Form
{
    readonly Label findLabel;
    readonly TextBox findTextBox;
    readonly Label replaceLabel;
    readonly TextBox replaceTextBox;
    readonly CheckBox matchCaseCheckBox;
    readonly CheckBox regexCheckBox;
    readonly Button findNextButton;
    readonly Button findPrevButton;
    readonly Button replaceButton;
    readonly Button replaceAllButton;
    readonly Button closeButton;
    readonly Label statusLabel;
    readonly TextBox statusDetails;

    bool replaceMode;

    public event EventHandler<FindEventArgs>? FindNext;
    public event EventHandler<FindEventArgs>? FindPrev;
    public event EventHandler<ReplaceEventArgs>? Replace;
    public event EventHandler<ReplaceEventArgs>? ReplaceAll;

    public string FindText => findTextBox.Text;
    public string ReplaceText => replaceTextBox.Text;
    public bool MatchCase => matchCaseCheckBox.Checked;
    public bool UseRegex => regexCheckBox.Checked;

    public FindReplaceDialog()
    {
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;

        findLabel = new Label { Text = "検索文字列(&N):", AutoSize = true, TabIndex = 0 };
        findTextBox = new TextBox { TabIndex = 1 };
        replaceLabel = new Label { Text = "置換後(&P):", AutoSize = true, TabIndex = 2 };
        replaceTextBox = new TextBox { TabIndex = 3 };
        matchCaseCheckBox = new CheckBox { Text = "大文字と小文字を区別(&C)", AutoSize = true, TabIndex = 4 };
        regexCheckBox = new CheckBox { Text = "正規表現(&E)", AutoSize = true, TabIndex = 5 };
        findNextButton = new Button { Text = "次を検索(&F)", TabIndex = 6 };
        findPrevButton = new Button { Text = "前を検索(&V)", TabIndex = 7 };
        replaceButton = new Button { Text = "置換(&R)", TabIndex = 8 };
        replaceAllButton = new Button { Text = "すべて置換(&A)", TabIndex = 9 };
        closeButton = new Button { Text = "閉じる", TabIndex = 10 };
        statusLabel = new Label { ForeColor = Color.DarkRed, UseMnemonic = false };

        statusDetails = new TextBox
        {
            AccessibleName = "検索結果の詳細",
            TabIndex = 11,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            ForeColor = Color.DarkRed,
            Visible = false,
        };

        findNextButton.Click += (s, e) => RaiseFindNext();
        findPrevButton.Click += (s, e) => RaiseFindPrev();
        replaceButton.Click += (s, e) => RaiseReplace();
        replaceAllButton.Click += (s, e) => RaiseReplaceAll();
        closeButton.Click += (s, e) => Close();

        Controls.AddRange(new Control[]
        {
            findLabel, findTextBox, replaceLabel, replaceTextBox,
            matchCaseCheckBox, regexCheckBox,
            findNextButton, findPrevButton, replaceButton, replaceAllButton, closeButton,
            statusLabel, statusDetails,
        });

        AcceptButton = findNextButton;
        CancelButton = closeButton;

        ApplyMode(replaceMode: false);
    }

    public void ShowOrActivate(Form owner, bool replaceMode, string? initialText, bool preserveStatus = false)
    {
        ApplyMode(replaceMode);
        if (!string.IsNullOrEmpty(initialText))
        {
            findTextBox.Text = initialText;
        }
        if (!preserveStatus) SetStatus(string.Empty);

        if (Visible)
        {
            Activate();
        }
        else
        {
            // モードレス表示ではCenterParentが適用されないため、自前で中央へ配置する
            var bounds = owner.Bounds;
            var pos = new Point(
                bounds.Left + (bounds.Width - Width) / 2,
                bounds.Top + (bounds.Height - Height) / 2);
            FormsHelper.SetLocationWithClip(this, pos);
            Show(owner);
        }
        findTextBox.Focus();
        findTextBox.SelectAll();
    }

    public void SetStatus(string message)
    {
        if (statusLabel.Text == message) return;
        statusLabel.Text = message;
        ApplyLayout();
        if (Visible) FormsHelper.SetLocationWithClip(this, Location);
    }

    public bool TryGetFindCondition(out FindEventArgs args)
    {
        args = new FindEventArgs(FindText, MatchCase, UseRegex);
        if (string.IsNullOrEmpty(FindText))
        {
            SetStatus("検索文字列を入力してください。");
            return false;
        }
        if (UseRegex)
        {
            try
            {
                _ = new Regex(FindText);
            }
            catch (ArgumentException ex)
            {
                SetStatus($"正規表現エラー: 検索文字列を.NETの正規表現の形式に直すか、「正規表現」のチェックを外してください。\r\n{ex.Message}");
                return false;
            }
        }
        SetStatus(string.Empty);
        return true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ApplyLayout();
    }

    void ApplyMode(bool replaceMode)
    {
        this.replaceMode = replaceMode;
        Text = replaceMode ? "置換" : "検索";
        replaceLabel.Visible = replaceMode;
        replaceTextBox.Visible = replaceMode;
        replaceButton.Visible = replaceMode;
        replaceAllButton.Visible = replaceMode;
        ApplyLayout();
    }

    void ApplyLayout()
    {
        int unit = Font.Height;
        int margin = unit;
        int gap = unit / 2;
        int rowHeight = findTextBox.PreferredHeight + gap;
        int buttonHeight = findTextBox.PreferredHeight + gap / 2;

        int labelWidth = Math.Max(findLabel.PreferredSize.Width, replaceLabel.PreferredSize.Width);
        int inputLeft = margin + labelWidth + gap;
        int optionWidth = Math.Max(matchCaseCheckBox.PreferredSize.Width, regexCheckBox.PreferredSize.Width);
        int inputWidth = Math.Max(unit * 16, optionWidth - labelWidth - gap);
        int buttonLeft = inputLeft + inputWidth + margin;
        int buttonWidth = new[] { findNextButton, findPrevButton, replaceButton, replaceAllButton, closeButton }
            .Max(b => b.PreferredSize.Width);

        int top = margin;
        PlaceRow(findLabel, findTextBox, top, margin, inputLeft, inputWidth);
        top += rowHeight;
        if (replaceMode)
        {
            PlaceRow(replaceLabel, replaceTextBox, top, margin, inputLeft, inputWidth);
            top += rowHeight;
        }
        matchCaseCheckBox.Location = new Point(margin, top + (rowHeight - matchCaseCheckBox.Height) / 2);
        top += rowHeight;
        regexCheckBox.Location = new Point(margin, top + (rowHeight - regexCheckBox.Height) / 2);
        top += rowHeight;
        int leftBottom = top;

        // 右列 (Visibleはフォーム非表示中に常にfalseとなるため、モードから配置対象を決める)
        top = margin;
        var buttons = replaceMode
            ? new[] { findNextButton, findPrevButton, replaceButton, replaceAllButton, closeButton }
            : new[] { findNextButton, findPrevButton, closeButton };
        foreach (var button in buttons)
        {
            button.SetBounds(buttonLeft, top, buttonWidth, buttonHeight);
            top += rowHeight;
        }
        int rightBottom = top;

        int statusTop = Math.Max(leftBottom, rightBottom);
        int width = buttonLeft + buttonWidth + margin;
        int statusWidth = width - margin * 2;
        int minStatusHeight = unit + gap / 2;
        int statusHeight = minStatusHeight;
        if (!string.IsNullOrEmpty(statusLabel.Text))
        {
            int measured = TextRenderer.MeasureText(
                statusLabel.Text,
                statusLabel.Font,
                new Size(statusWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
            int preferred = statusLabel.GetPreferredSize(new Size(statusWidth, 0)).Height;
            statusHeight = Math.Max(minStatusHeight, Math.Max(measured, preferred));
        }
        int limit = Screen.FromControl(this).WorkingArea.Height;
        if (MaximumSize.Height > 0) limit = Math.Min(limit, MaximumSize.Height);
        int available = limit - (Height - ClientSize.Height) - statusTop - margin;
        bool overflow = statusHeight > available;
        statusLabel.Visible = !overflow;
        statusDetails.Visible = overflow;
        if (overflow)
        {
            statusHeight = Math.Max(available, minStatusHeight);
            statusDetails.SetBounds(margin, statusTop, statusWidth, statusHeight);
            statusDetails.Text = statusLabel.Text;
            statusDetails.Select(0, 0);
            statusDetails.ScrollToCaret();
        }
        else statusLabel.SetBounds(margin, statusTop, statusWidth, statusHeight);

        ClientSize = new Size(width, statusTop + statusHeight + margin);
    }

    static void PlaceRow(Label label, TextBox textBox, int top, int labelLeft, int inputLeft, int inputWidth)
    {
        textBox.SetBounds(inputLeft, top, inputWidth, textBox.PreferredHeight);
        label.Location = new Point(labelLeft, top + (textBox.Height - label.Height) / 2);
    }

    void RaiseFindNext()
    {
        if (!TryGetFindCondition(out var args)) return;
        FindNext?.Invoke(this, args);
    }

    void RaiseFindPrev()
    {
        if (!TryGetFindCondition(out var args)) return;
        FindPrev?.Invoke(this, args);
    }

    void RaiseReplace()
    {
        if (!TryGetFindCondition(out var args)) return;
        Replace?.Invoke(this, new ReplaceEventArgs(args.Pattern, ReplaceText, args.MatchCase, args.UseRegex));
    }

    void RaiseReplaceAll()
    {
        if (!TryGetFindCondition(out var args)) return;
        ReplaceAll?.Invoke(this, new ReplaceEventArgs(args.Pattern, ReplaceText, args.MatchCase, args.UseRegex));
    }
}

public class FindEventArgs(string pattern, bool matchCase, bool useRegex) : EventArgs
{
    public string Pattern { get; } = pattern;
    public bool MatchCase { get; } = matchCase;
    public bool UseRegex { get; } = useRegex;
}

public sealed class ReplaceEventArgs(string pattern, string replacement, bool matchCase, bool useRegex)
    : FindEventArgs(pattern, matchCase, useRegex)
{
    public string Replacement { get; } = replacement;
}
