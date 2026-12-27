using System.Runtime.CompilerServices;

namespace Launcher.Tests;

internal static class VisualStylesInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // ウィンドウやUIリソースを作る前に、ローカル実行時は専用ウィンドウステーションとデスクトップへ隔離する。 pyfltr: allow-comment
        TestDesktopIsolation.Initialize();
        // 読み上げ名の取得より前に、本体と同じSystemAwareへ固定する。 pyfltr: allow-comment
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
    }
}
