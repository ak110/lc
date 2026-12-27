using System.Runtime.InteropServices;
using Launcher.Core;
using Launcher.Win32;

namespace Launcher.UI;

public sealed class PlainRichTextBox : RichTextBox
{
    const int UndoLimit = 1000000;

    public PlainRichTextBox()
    {
        Multiline = true;
        WordWrap = true;
        AcceptsTab = true;
        DetectUrls = false;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        BorderStyle = BorderStyle.None;
        Dock = DockStyle.Fill;
        HideSelection = false;
    }

    public void ApplyFont(Font font)
    {
        Font = font;
        ApplyPadding();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // ハンドル生成後に設定する (ハンドル再生成時にも再設定される)
        var window = new WindowHelper(Handle);
        window.SendMessage(WM.EM_SETUNDOLIMIT, (IntPtr)UndoLimit, IntPtr.Zero);
        DisableAutomaticFontBinding(window);
        SetSpokenName(window);
        ApplyPadding();
    }

    // RichEditは読み上げソフトへ自分で名前を答え、AccessibleNameを使わないため、同じ名前をRichEditへ渡す。 pyfltr: allow-comment
    void SetSpokenName(WindowHelper window)
    {
        if (AccessibleName is null) return;
        nint name = Marshal.StringToHGlobalUni(AccessibleName);
        try
        {
            window.SendMessage(EM_SETUIANAME, IntPtr.Zero, name);
        }
        finally
        {
            Marshal.FreeHGlobal(name);
        }
    }

    /// <summary>
    /// 文字ごとにフォントを割り当てるRichEditの既定動作を止める。
    /// IMF_DUALFONTはASCIIへ英文フォント、アジア文字へアジアフォントを割り当て、
    /// IMF_AUTOFONTはキーボードレイアウトの切り替えに応じてフォントを変える。
    /// いずれも既定で有効なため、書式を持たない運用では入力経路と文字種で文字書式が分かれる。
    /// EM_SETLANGOPTIONSは言語オプションの全ビットを設定するため、
    /// 現在値を取得し、対象の3ビットだけを無効化した値を書き戻す。
    /// </summary>
    static void DisableAutomaticFontBinding(WindowHelper window)
    {
        int options = window.SendMessage(WM.EM_GETLANGOPTIONS, IntPtr.Zero, IntPtr.Zero);
        int updated = options & ~(IMF_AUTOFONT | IMF_AUTOFONTSIZEADJUST | IMF_DUALFONT);
        window.SendMessage(WM.EM_SETLANGOPTIONS, IntPtr.Zero, (IntPtr)updated);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ApplyPadding();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ApplyPadding();
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        ApplyPadding();
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        ApplyPadding();
    }

    /// <summary>
    /// 余白 (約0.5em) を設定する。
    /// 左右はEM_SETRECTでフォーマット矩形を縮める。
    /// 上下は親コンテナーのPaddingで設け、親の背景色を自身の背景色へそろえる。
    /// RichEditはスクロール時にフォーマット矩形の外を再描画しないため、
    /// 上下の余白をクライアント領域内に置くとスクロール前の文字の画素が余白に残る。
    /// </summary>
    void ApplyPadding()
    {
        int pad = Math.Max(1, Font.Height / 2);
        if (Parent is { } parent)
        {
            parent.Padding = new Padding(0, pad, 0, pad);
            parent.BackColor = BackColor;
        }
        if (!IsHandleCreated) return;
        var rect = new NativeMethods.RECT
        {
            Left = pad,
            Top = 0,
            Right = Math.Max(pad + 1, ClientSize.Width - pad),
            Bottom = ClientSize.Height,
        };
        NativeMethods.SendMessageRect(Handle, EM_SETRECT, IntPtr.Zero, ref rect);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.V:
            case Keys.Shift | Keys.Insert:
                PastePlainText();
                return true;
            case Keys.Control | Keys.C:
            case Keys.Control | Keys.Insert:
                CopyPlainText();
                return true;
            case Keys.Tab:
                if (TryHandleMultiLineIndent(dedent: false)) return true;
                return base.ProcessCmdKey(ref msg, keyData);
            case Keys.Shift | Keys.Tab:
                if (TryHandleMultiLineIndent(dedent: true)) return true;
                return base.ProcessCmdKey(ref msg, keyData);
            default:
                // メモのメニュー（Ctrl+Lなど）を優先し、残った書式キーだけをRichEditの手前で止める。 pyfltr: allow-comment
                if (base.ProcessCmdKey(ref msg, keyData)) return true;
                return (keyData & Keys.Modifiers) switch
                {
                    Keys.Control => (keyData & Keys.KeyCode) is Keys.E or Keys.R or Keys.J or Keys.L
                        or Keys.D1 or Keys.D2 or Keys.D5 or Keys.B or Keys.I or Keys.U or Keys.Oemplus,
                    Keys.Control | Keys.Shift => (keyData & Keys.KeyCode) is Keys.A or Keys.L or Keys.Oemplus
                        or Keys.Oemcomma or Keys.OemPeriod or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey,
                    _ => false,
                };
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM.WM_PASTE:
                PastePlainText();
                return;
            case WM.WM_COPY:
                CopyPlainText();
                return;
            default:
                base.WndProc(ref m);
                return;
        }
    }

    void PastePlainText()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                SelectedText = Clipboard.GetText();
            }
        }
        catch (ExternalException)
        {
        }
    }

    void CopyPlainText()
    {
        if (SelectionLength == 0) return;

        try
        {
            Clipboard.SetText(SelectedText);
        }
        catch (ExternalException)
        {
        }
    }

    bool TryHandleMultiLineIndent(bool dedent)
    {
        int selStart = SelectionStart;
        int selLength = SelectionLength;
        if (selLength <= 0) return false;

        string text = Text;
        if (!ContainsLineBreak(text, selStart, selLength)) return false;

        string replaced = TextIndentation.ComputeIndentReplacement(
            text, selStart, selLength, dedent,
            out int regionStart, out int regionLength, out int newSelLength);

        SelectionStart = regionStart;
        SelectionLength = regionLength;
        SelectedText = replaced;

        SelectionStart = regionStart;
        SelectionLength = newSelLength;
        return true;
    }

    static bool ContainsLineBreak(string text, int start, int length)
    {
        int end = start + length;
        for (int i = start; i < end && i < text.Length; i++)
        {
            if (text[i] == '\n') return true;
        }
        return false;
    }

    #region RichEditメッセージ

    const int EM_SETRECT = 0x00B3;
    const int EM_SETUIANAME = 0x0400 + 320;

    // 言語オプションのビット定義 (Windows SDK 10.0.19041.0 の richedit.h)
    const int IMF_AUTOFONT = 0x0002;
    const int IMF_AUTOFONTSIZEADJUST = 0x0010;
    const int IMF_DUALFONT = 0x0080;

    #endregion
}
