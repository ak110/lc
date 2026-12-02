using System.Runtime.InteropServices;
using Launcher.Infrastructure;
using Launcher.Win32;

namespace Launcher.UI;

internal static class ShellContextMenuPresenter
{
    public static void Show(Control owner, IntPtr ownerHwnd, string path, Point screenLocation)
    {
        DiagnosticLog.Info("Popup.InvokeContextMenu", "show");
        try
        {
            ShellContextMenuInvoker.Show(path, ownerHwnd, screenLocation);
        }
        catch (ExternalException ex)
        {
            DiagnosticLog.Error("Popup.InvokeContextMenu", ex, "画面の案内に従う");
            MessageBox.Show(owner,
                $"シェルメニューの表示に失敗しました: {ex.Message}\n"
                    + "時間をおいてやり直すか、エクスプローラーで対象を開いて操作してください。", "エラー",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
