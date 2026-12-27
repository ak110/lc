using Launcher.Win32;

namespace Launcher.UI;

public static class IconReceiver
{
    public static void Receive(
        Control control,
        AsyncIconLoader loader,
        IconLoadedEventArgs result,
        Action<Icon> apply,
        Action? onMissing = null)
    {
        if (result.Generation != loader.Generation || loader.IsDisposed)
        {
            result.Icon?.Dispose();
            return;
        }
        UiThreadDispatcher.SafeBeginInvoke(control, () =>
        {
            using var icon = result.Icon;
            if (loader.IsDisposed || result.Generation != loader.Generation) return;
            if (icon is null)
            {
                onMissing?.Invoke();
                return;
            }
            apply(icon);
        }, () => result.Icon?.Dispose());
    }
}
