using System.Runtime.CompilerServices;

namespace Launcher.Tests;

internal static class VisualStylesInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // 読み上げ名の取得でプロセスがSystemAwareに変わる前に、本体と同じWindows既定のモードに固定する。 pyfltr: allow-comment
        Application.SetHighDpiMode(HighDpiMode.DpiUnaware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
    }
}
