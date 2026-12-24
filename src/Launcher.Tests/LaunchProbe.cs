using System.Text;

namespace Launcher.Tests;

internal sealed class LaunchProbe : IDisposable
{
    public const string Name = "lcprobe";

    readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("lc-probe-");

    public LaunchProbe() => File.WriteAllText(FileName, "@>>\"%~dp0runs.txt\" echo(%*\r\n", Encoding.ASCII);

    public string FileName => Path.Combine(directory.FullName, Name + ".cmd");

    public string[] ReadRuns()
    {
        try
        {
            string text = File.ReadAllText(Path.Combine(directory.FullName, "runs.txt"));
            return text.EndsWith('\n') ? text.TrimEnd().Split("\r\n").Select(line => line.Trim()).ToArray() : [];
        }
        catch (IOException)
        {
            return [];
        }
    }

    // 記録した直後のcmdは、終わるまで作業フォルダーを使っている。 pyfltr: allow-comment
    public void Dispose() => SpinWait.SpinUntil(() =>
    {
        try
        {
            directory.Delete(recursive: true);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }, TimeSpan.FromSeconds(10));
}
