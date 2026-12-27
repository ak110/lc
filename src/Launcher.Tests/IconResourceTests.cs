using System.Drawing.Imaging;
using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Launcher.UI;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class IconResourceTests : IDisposable
{
    readonly DirectoryInfo root = Directory.CreateTempSubdirectory("lc-icon-");

    public void Dispose() => root.Delete(recursive: true);

    [Fact]
    public void ファビコンは保存先へ書けなくても取得した画像を返す()
    {
        string file = Path.Combine(root.FullName, "file");
        File.WriteAllText(file, "");
        var cache = new FaviconCache(Path.Combine(file, "favicons"), fetch: _ => Png());

        using var icon = cache.Get("https://example.com/", small: true);

        icon.Should().NotBeNull();
    }

    [Fact]
    public void ファビコンは取得中に別のワーカーが保存したファイルを壊さない()
    {
        string cached = Path.Combine(root.FullName, "example.com.png");
        byte[] first = Png();
        FileStream? reader = null;
        var cache = new FaviconCache(root.FullName, fetch: _ =>
        {
            File.WriteAllBytes(cached, first);
            reader = File.OpenRead(cached);
            return Png();
        });

        using var icon = cache.Get("https://example.com/", small: true);
        reader!.Dispose();

        icon.Should().NotBeNull();
        File.ReadAllBytes(cached).Should().Equal(first);
        root.GetFiles().Should().ContainSingle("一時ファイルを残さない");
    }

    [Fact]
    public void アイコンを取得できない例外にパスを含めない()
    {
        const string marker = "synth-user";
        var file = () => IconExtractor.ExtractAssociatedIcon($@"C:\{marker}\none.exe", small: true);
        var shell = () => IconExtractor.ExtractIconByShellNamespace("shell:" + marker, small: true);

        file.Should().Throw<FileLoadException>().Which.ToString().Should().NotContain(marker);
        shell.Should().Throw<FileLoadException>().Which.ToString().Should().NotContain(marker);
    }

    [Fact]
    public void コマンド型のアイコンを読み直す間は以前の番号を使わない() => WithHost(host =>
    {
        var command = new Command { Name = "登録済み", FileName = "a.exe", IconIndex = 0 };
        host.CommandList.Add(command);

        host.OwnedForms.OfType<CommandLauncherForm>().Single().ApplyConfig();

        command.IconIndex.Should().Be(-1);
    });

    [Fact]
    public void ボタン型は作り直しと削除で古いタブとボタンと画像を解放する() => WithHost(host =>
    {
        host.ButtonLauncherData.Tabs.Add(new ButtonTab { Name = "追加" });
        var launcher = host.OwnedForms.OfType<ButtonLauncherForm>().Single();
        var tabs = launcher.Controls.OfType<TabControl>().Single();
        launcher.ApplyGridSize();

        AssertReleased(launcher.ApplyGridSize);
        launcher.ShowLauncher();
        AssertReleased(() => UiAcceptance.AnswerConfirm(accept: true, () =>
            tabs.ContextMenuStrip!.Items.Cast<ToolStripItem>().Single(item => item.Text == "タブを削除(&X)").PerformClick()));
        tabs.TabCount.Should().Be(1);

        void AssertReleased(Action release)
        {
            var page = tabs.SelectedTab!;
            var button = page.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Button>().First();
            var image = new Bitmap(1, 1);
            button.Image = image;

            release();

            page.IsDisposed.Should().BeTrue();
            button.IsDisposed.Should().BeTrue();
            var read = () => image.Width;
            read.Should().Throw<ArgumentException>("解放した画像は読めない");
        }
    });

    [Fact]
    public void ボタン型は読込中に削除したボタンへ以前のアイコンを出さない() => WithHost(host =>
    {
        var tab = host.ButtonLauncherData.Tabs[0];
        tab.SetButton(0, 0, new ButtonEntry { FileName = "deleted.exe" });
        tab.SetButton(0, 1, new ButtonEntry { Name = "R&D", FileName = "kept.exe" });
        // ワーカーが1本なら依頼した順に届くため、残したボタンの表示を、削除したボタンの分が届いた合図にする。 pyfltr: allow-comment
        var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (_, _) => (Icon)SystemIcons.Application.Clone());
        using var menu = new ContextMenuStrip();
        using var launcher = new ButtonLauncherForm(host, menu, loader);
        var grid = launcher.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
        var deleted = (Button)grid.GetControlFromPosition(column: 0, row: 0)!;
        var kept = (Button)grid.GetControlFromPosition(column: 1, row: 0)!;
        kept.Text.Should().Be("R&D");
        kept.UseMnemonic.Should().BeFalse();

        tab.SetButton(0, 0, null);
        SpinWait.SpinUntil(() =>
        {
            Application.DoEvents();
            return kept.Image is not null;
        }, TimeSpan.FromSeconds(20)).Should().BeTrue("残したボタンのアイコンは表示する");

        deleted.Image.Should().BeNull();
    });

    static void WithHost(Action<ApplicationHostForm> operate) => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight,
        });
        using var host = new ApplicationHostForm(data.BaseName);
        try
        {
            operate(host);
        }
        finally
        {
            host.Close();
        }
    });

    static byte[] Png()
    {
        using var bitmap = new Bitmap(16, 16);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}
