using Launcher.Core;
using Launcher.Infrastructure;

namespace Launcher.Win32;

public static class CommandFactory
{
    public static Command FromFile(string file)
    {
        file = PathHelper.PathNormalize(file);
        var command = new Command();
        if (string.Equals(Path.GetExtension(file), ".lnk", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var link = new ShellLink(file);
                string targetPath = PathHelper.PathNormalize(link.TargetPath);
                // 「エクスプローラー」などのリンク先はパスを持たず、例外なしに空になる。 pyfltr: allow-comment
                if (targetPath.Length > 0)
                {
                    string workingDirectory = PathHelper.PathNormalize(link.WorkingDirectory);
                    return CreateFromShortcutProperties(
                        targetPath,
                        link.Arguments,
                        workingDirectory,
                        PathHelper.EqualsPath(Path.GetDirectoryName(targetPath) ?? string.Empty, workingDirectory),
                        link.DisplayMode);
                }
            }
            catch (Exception ex) when (ex is IOException or System.Runtime.InteropServices.COMException)
            {
                DiagnosticLog.Error("Command.ReadShortcut", ex,
                    "ショートカット自体を使います。リンク先を登録したい場合は、ショートカットのプロパティを確認してください");
            }
        }
        command.Name = Path.GetFileNameWithoutExtension(file);
        command.FileName = file;
        return command;
    }

    static Command CreateFromShortcutProperties(
        string normalizedTargetPath,
        string? arguments,
        string normalizedWorkingDirectory,
        bool workDirMatchesTargetDir,
        ShellLink.ShellLinkDisplayMode displayMode) => new()
        {
            Name = Path.GetFileNameWithoutExtension(normalizedTargetPath),
            FileName = normalizedTargetPath,
            Param = arguments ?? string.Empty,
            WorkDir = workDirMatchesTargetDir && 2 <= normalizedWorkingDirectory.Length && normalizedWorkingDirectory[1] == ':'
            ? null
            : normalizedWorkingDirectory,
            Show = displayMode switch
            {
                ShellLink.ShellLinkDisplayMode.Maximized => WindowStyle.Maximized,
                ShellLink.ShellLinkDisplayMode.Minimized => WindowStyle.Minimized,
                _ => WindowStyle.Normal,
            },
        };
}
