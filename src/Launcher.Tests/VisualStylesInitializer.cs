using System.Runtime.CompilerServices;

namespace Launcher.Tests;

internal static class VisualStylesInitializer
{
    [ModuleInitializer]
    internal static void Initialize() => Application.EnableVisualStyles();
}
