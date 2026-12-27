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

        using var icon = cache.Get("https://example.com/", 16);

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

        using var icon = cache.Get("https://example.com/", 16);
        reader!.Dispose();

        icon.Should().NotBeNull();
        File.ReadAllBytes(cached).Should().Equal(first);
        root.GetFiles().Should().ContainSingle("一時ファイルを残さない");
    }

    [Fact]
    public void ファビコンは指定サイズで生成し旧32pxキャッシュは大きいサイズ要求時に高解像度へ更新する()
    {
        int fetchCount = 0;
        var cache = new FaviconCache(root.FullName, fetch: _ =>
        {
            fetchCount++;
            return Png(128);
        });

        using (var small24 = cache.Get("https://new.example.com/", 24))
        using (var large48 = cache.Get("https://new.example.com/", 48))
        {
            small24.Should().NotBeNull();
            small24!.Width.Should().Be(24);
            small24.Height.Should().Be(24);
            large48.Should().NotBeNull();
            large48!.Width.Should().Be(48);
            large48.Height.Should().Be(48);
            fetchCount.Should().Be(1);
        }

        string oldCachePath = Path.Combine(root.FullName, "old.example.com.png");
        File.WriteAllBytes(oldCachePath, Png(32));
        fetchCount = 0;

        using (var upgraded = cache.Get("https://old.example.com/", 48))
        {
            upgraded.Should().NotBeNull();
            upgraded!.Width.Should().Be(48);
            upgraded.Height.Should().Be(48);
            fetchCount.Should().Be(1, "旧32pxキャッシュは48px要求時に高解像度へ再取得する");
        }

        using (var cachedBitmap = new Bitmap(oldCachePath))
        {
            cachedBitmap.Width.Should().Be(128);
        }

        using (var second = cache.Get("https://old.example.com/", 48))
        {
            second.Should().NotBeNull();
            fetchCount.Should().Be(1, "更新済みキャッシュは再取得しない");
        }

        string smallOnlyPath = Path.Combine(root.FullName, "smallonly.example.com.png");
        File.WriteAllBytes(smallOnlyPath, Png(32));
        int smallOnlyFetches = 0;
        var smallOnlyCache = new FaviconCache(root.FullName, fetch: _ =>
        {
            smallOnlyFetches++;
            return Png(32);
        });
        using (var first = smallOnlyCache.Get("https://smallonly.example.com/", 48))
        using (var second = smallOnlyCache.Get("https://smallonly.example.com/", 48))
        {
            first.Should().NotBeNull();
            second.Should().NotBeNull();
            smallOnlyFetches.Should().Be(1, "再取得しても小さいままなら同じセッションで繰り返さない");
        }
    }

    [WindowsUiFact]
    public void 読み込みに失敗したアイコンは同じファイル名のまま編集して保存すると読み直され成功済みは読み直さない() => UiAcceptance.Run(() =>
    {
        bool failRetryTarget = true;
        var loadedFiles = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var launcherLoader = new AsyncIconLoader(workerCount: 1, extractIcon: (file, _) =>
        {
            loadedFiles.Enqueue(file);
            if (file == "retry.exe" && failRetryTarget) throw new FileLoadException("一時失敗");
            return (Icon)SystemIcons.Application.Clone();
        });
        using var mgmtLoader = new AsyncIconLoader(workerCount: 1, extractIcon: (file, _) =>
        {
            if (file == "retry.exe" && failRetryTarget) throw new FileLoadException("一時失敗");
            return (Icon)SystemIcons.Application.Clone();
        });
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            LargeIcon = false,
            ReplaceEnv = [],
        });
        data.Write(".cmd.cfg", new CommandList
        {
            Commands =
            [
                new Command { Name = "成功", FileName = "ok.exe" },
                new Command { Name = "再試行対象", FileName = "retry.exe" },
            ],
        });
        using var host = new ApplicationHostForm(data.BaseName, commandIconLoader: launcherLoader);
        try
        {
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();
            var list = launcher.Controls.Find("listView1", true).OfType<ListView>().Single();

            using var management = new CommandManagementForm(host, mgmtLoader);
            management.Show();
            var mgmtList = management.Controls.Find("listView1", true).OfType<ListView>().Single();
            var editButton = management.Controls.Find("buttonEdit", true).OfType<Button>().Single();

            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Count == 2
                    && list.Items[0].ImageIndex >= 0
                    && mgmtList.Items.Count == 2
                    && mgmtList.Items[0].ImageIndex >= 0
                    && loadedFiles.Count(f => f == "retry.exe") >= 3;
            }, TimeSpan.FromSeconds(20)).Should().BeTrue();

            // 失敗したアイコンのnull通知がUIスレッドで処理されるのを待つ。 pyfltr: allow-comment
            for (int i = 0; i < 10; i++)
            {
                Thread.Sleep(20);
                Application.DoEvents();
            }
            list.Items[1].ImageIndex.Should().Be(-1);
            mgmtList.Items[1].ImageIndex.Should().Be(-1);

            while (loadedFiles.TryDequeue(out _)) { }
            failRetryTarget = false;
            mgmtList.Items[0].Selected = false;
            mgmtList.Items[1].Selected = true;
            UiAcceptance.OperateChild<EditCommandForm>(editButton.PerformClick, dialog =>
            {
                dialog.Controls["textBox1"]!.Text = "再試行対象(更新)";
                dialog.AcceptButton!.PerformClick();
            });

            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Cast<ListViewItem>().All(item => item.ImageIndex >= 0)
                    && mgmtList.Items.Cast<ListViewItem>().All(item => item.ImageIndex >= 0);
            }, TimeSpan.FromSeconds(20)).Should().BeTrue("同じファイル名のまま編集保存すると失敗していたアイコンが読み直される");
            loadedFiles.ToArray().Should().Equal("retry.exe");
        }
        finally
        {
            host.Close();
        }
    });

    [Fact]
    public void アイコンを取得できない例外にパスを含めない()
    {
        const string marker = "synth-user";
        var file = () => IconExtractor.ExtractAssociatedIcon($@"C:\{marker}\none.exe", small: true);
        var shell = () => IconExtractor.ExtractIconByShellNamespace("shell:" + marker, small: true);

        file.Should().Throw<FileLoadException>().Which.ToString().Should().NotContain(marker);
        shell.Should().Throw<FileLoadException>().Which.ToString().Should().NotContain(marker);
    }

    [WindowsUiFact]
    public void コマンド型はサイズ変更時にアイコンをリセットし管理画面の編集と追加では必要な分だけ読み込む() => UiAcceptance.Run(() =>
    {
        var loadedFiles = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (file, _) =>
        {
            loadedFiles.Enqueue(file);
            return (Icon)SystemIcons.Application.Clone();
        });
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            LargeIcon = false,
            ReplaceEnv = [],
        });
        data.Write(".cmd.cfg", new CommandList { Commands = [new Command { Name = "登録済み", FileName = "a.exe" }] });
        using var host = new ApplicationHostForm(data.BaseName, commandIconLoader: loader);
        try
        {
            var launcher = host.OwnedForms.OfType<CommandLauncherForm>().Single();
            var list = launcher.Controls.Find("listView1", true).OfType<ListView>().Single();

            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Count == 1 && list.Items[0].ImageIndex >= 0;
            }, TimeSpan.FromSeconds(20)).Should().BeTrue();
            int oldIndex = list.Items[0].ImageIndex;
            loadedFiles.ToArray().Should().Equal("a.exe");

            while (loadedFiles.TryDequeue(out _)) { }
            using (var management = new CommandManagementForm(host))
            {
                management.Show();
                var mgmtList = management.Controls.Find("listView1", true).OfType<ListView>().Single();
                var editButton = management.Controls.Find("buttonEdit", true).OfType<Button>().Single();
                mgmtList.Items[0].Selected = true;
                UiAcceptance.OperateChild<EditCommandForm>(editButton.PerformClick, dialog =>
                {
                    dialog.Controls["textBox2"]!.Text = "b.exe";
                    dialog.AcceptButton!.PerformClick();
                });
            }

            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Count == 1 && list.Items[0].ImageIndex >= 0 && list.Items[0].ImageIndex != oldIndex;
            }, TimeSpan.FromSeconds(20)).Should().BeTrue("管理画面で実行ファイルを変えた後に新しいアイコンへ更新される");
            loadedFiles.ToArray().Should().Equal("b.exe");

            while (loadedFiles.TryDequeue(out _)) { }
            host.AddCommand(new Command { Name = "追加", FileName = "c.exe" }).Should().BeTrue();
            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Count == 2 && list.Items.Cast<ListViewItem>().All(item => item.ImageIndex >= 0);
            }, TimeSpan.FromSeconds(20)).Should().BeTrue();
            loadedFiles.ToArray().Should().Equal("c.exe");

            while (loadedFiles.TryDequeue(out _)) { }
            host.Config.LargeIcon = true;
            launcher.ApplyConfig();
            list.Items.Cast<ListViewItem>().Should().OnlyContain(item => item.ImageIndex == -1);
            SpinWait.SpinUntil(() =>
            {
                Application.DoEvents();
                return list.Items.Cast<ListViewItem>().All(item => item.ImageIndex >= 0);
            }, TimeSpan.FromSeconds(20)).Should().BeTrue();
            loadedFiles.ToArray().Should().BeEquivalentTo(["b.exe", "c.exe"]);
        }
        finally
        {
            host.Close();
        }
    });

    [WindowsUiFact]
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

    [WindowsUiFact]
    public void ボタン型は読込中に削除したボタンへ以前のアイコンを出さない() => WithHost(host =>
    {
        var tab = host.ButtonLauncherData.Tabs[0];
        tab.SetButton(0, 0, new ButtonEntry { FileName = "deleted.exe" });
        tab.SetButton(0, 1, new ButtonEntry { FileName = "kept.exe" });
        // ワーカーが1本なら依頼した順に届くため、残したボタンの表示を、削除したボタンの分が届いた合図にする。 pyfltr: allow-comment
        var loader = new AsyncIconLoader(workerCount: 1, extractIcon: (_, _) => (Icon)SystemIcons.Application.Clone());
        using var menu = new ContextMenuStrip();
        using var launcher = new ButtonLauncherForm(host, menu, loader);
        var grid = launcher.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
        var deleted = (Button)grid.GetControlFromPosition(column: 0, row: 0)!;
        var kept = (Button)grid.GetControlFromPosition(column: 1, row: 0)!;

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

    static byte[] Png(int size = 16)
    {
        using var bitmap = new Bitmap(size, size);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}
