using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class CommandFactoryTests : IDisposable
{
    readonly DirectoryInfo root = Directory.CreateTempSubdirectory("lc-link-");

    public void Dispose() => root.Delete(recursive: true);

    [WindowsUiTheory]
    [InlineData(ShellLink.ShellLinkDisplayMode.Normal, WindowStyle.Normal)]
    [InlineData(ShellLink.ShellLinkDisplayMode.Maximized, WindowStyle.Maximized)]
    [InlineData(ShellLink.ShellLinkDisplayMode.Minimized, WindowStyle.Minimized)]
    public void ショートカットの内容からコマンドを作る(ShellLink.ShellLinkDisplayMode displayMode, WindowStyle expected) =>
        UiAcceptance.Run(() =>
        {
            string work = root.CreateSubdirectory("work").FullName;
            var command = FromShortcut("-x value", work, displayMode);

            command.Name.Should().Be("app");
            PathHelper.EqualsPath(command.FileName, Target).Should().BeTrue();
            command.Param.Should().Be("-x value");
            PathHelper.EqualsPath(command.WorkDir!, work).Should().BeTrue();
            command.Show.Should().Be(expected);
        });

    [WindowsUiFact]
    public void 作業フォルダーがリンク先の親と一致するドライブパスなら作業フォルダーを省く() => UiAcceptance.Run(() =>
    {
        var command = FromShortcut("", root.FullName, ShellLink.ShellLinkDisplayMode.Normal);

        command.WorkDir.Should().BeNull();
        command.Param.Should().BeEmpty();
    });

    [Fact]
    public void 濁点と半濁点が分かれた名前で登録して起動する()
    {
        string path = Path.Combine(root.FullName, "か\u3099は\u309A.txt");
        File.WriteAllText(path, "");
        var command = CommandFactory.FromFile(path);
        command.FileName.Should().Be(path);
        FileHelper.ResolveCommandPath(command.FileName).Should().Be(path);
        var request = command.Execute("", new Config(), IntPtr.Zero, false);
        File.Exists(request.FileName).Should().BeTrue();
        request.FileName.Should().Be(path);
    }

    [WindowsUiFact]
    public void 長い引数をショートカットの末尾まで登録する() => UiAcceptance.Run(() =>
    {
        string arguments = new string('a', 350) + " --末尾";
        var command = FromShortcut(arguments, root.FullName, ShellLink.ShellLinkDisplayMode.Normal);
        command.Param.Should().Be(arguments);
    });

    [WindowsUiFact]
    public void 長いリンク先と作業フォルダーを末尾まで登録する() => UiAcceptance.Run(() =>
    {
        string parent = root.CreateSubdirectory(Path.Combine(new string('a', 150), new string('b', 130))).FullName;
        string target = Path.Combine(parent, "app.exe");
        string work = Directory.CreateDirectory(Path.Combine(parent, "work")).FullName;
        File.WriteAllText(target, "");
        string file = Path.Combine(root.FullName, "long.lnk");
        using (var link = new ShellLink())
        {
            link.TargetPath = target;
            link.WorkingDirectory = work;
            link.Save(file);
        }
        File.ReadAllBytes(file).AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(work)).Should().BeGreaterThanOrEqualTo(0);
        var command = CommandFactory.FromFile(file);
        command.FileName.Should().Be(target);
        command.WorkDir.Should().Be(work);
    });

    [WindowsUiFact]
    public void リンク先がパスを持たないショートカットはショートカット自体を登録する() => UiAcceptance.Run(() =>
    {
        string file = Path.Combine(root.FullName, "エクスプローラー.lnk");
        WritePathlessShortcut(file);
        using (var link = new ShellLink(file))
            link.TargetPath.Should().BeEmpty();

        var command = CommandFactory.FromFile(file);

        command.Name.Should().Be("エクスプローラー");
        command.FileName.Should().Be(file);
        command.Execute("", new Config(), IntPtr.Zero, false).FileName.Should().Be(file);
    });

    // MS-SHLLINKの形式で、「PC」（パスを持たないシェルの項目）だけをリンク先に持つショートカットを書く。 pyfltr: allow-comment
    static void WritePathlessShortcut(string file)
    {
        const uint hasLinkTargetIdList = 1, isUnicode = 0x80;
        const int headerSize = 0x4C, showNormal = 1;
        using var writer = new BinaryWriter(File.Create(file));
        writer.Write(headerSize);
        writer.Write(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray());
        writer.Write(hasLinkTargetIdList | isUnicode);
        writer.Write(new byte[0x3C - 0x18]);
        writer.Write(showNormal);
        writer.Write(new byte[headerSize - 0x40]);

        byte[] item = [0x1F, 0x50, .. new Guid("20D04FE0-3AEA-1069-A2D8-08002B30309D").ToByteArray()];
        writer.Write((ushort)(sizeof(ushort) + item.Length + sizeof(ushort)));
        writer.Write((ushort)(sizeof(ushort) + item.Length));
        writer.Write(item);
        writer.Write((ushort)0);
        writer.Write(0);
    }

    string Target => Path.Combine(root.FullName, "app.exe");

    Command FromShortcut(string arguments, string workingDirectory, ShellLink.ShellLinkDisplayMode displayMode)
    {
        File.WriteAllText(Target, "");
        string file = Path.Combine(root.FullName, "名前の違うショートカット.lnk");
        using (var link = new ShellLink())
        {
            link.TargetPath = Target;
            link.Arguments = arguments;
            link.WorkingDirectory = workingDirectory;
            link.DisplayMode = displayMode;
            link.Save(file);
        }
        return CommandFactory.FromFile(file);
    }
}
