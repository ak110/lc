using Launcher.Win32;

namespace Launcher.UI;

// 利用者がほかのウィンドウへ移った時だけOnLeftForOtherWindowを呼び、自分から開いた画面へ移った時は呼ばない。 pyfltr: allow-comment
public class AutoHideForm : Form
{
    protected virtual void OnLeftForOtherWindow()
    {
    }

    protected override void WndProc(ref Message m)
    {
        // MessageBoxとTaskDialogはOwnedFormsに現れないため、移った先のハンドルから判定する。 pyfltr: allow-comment
        bool left = m.Msg == WM.WM_ACTIVATE && (m.WParam & 0xFFFF) == WM.WA_INACTIVE
            && !WindowHelper.IsBlockedOrOwnerOf(m.HWnd, m.LParam);
        base.WndProc(ref m);
        if (left) OnLeftForOtherWindow();
    }
}
