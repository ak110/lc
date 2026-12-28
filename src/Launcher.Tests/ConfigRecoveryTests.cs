using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class ConfigRecoveryTests : IDisposable
{
    const string Broken = "<?xml version=\"1.0\"?><CommandList><Commands><Command>";

    readonly List<ConfigSaveFailure> failures = [];
    readonly string dir;
    readonly string baseName;

    public ConfigRecoveryTests()
    {
        dir = Path.Combine(Path.GetTempPath(), "lc_cfg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        baseName = Path.Combine(dir, "らんちゃ");
    }

    public void Dispose()
    {
        try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static CommandList Commands(params string[] names)
    {
        var list = new CommandList();
        foreach (var name in names)
        {
            list.Add(new Command { Name = name, FileName = name + ".exe" });
        }
        return list;
    }

    static IEnumerable<string> Names(CommandList list) => list.Commands.Select(c => c.Name);

    string CommandFile => CommandList.Store.FileName(baseName);

    [Fact]
    public void 読込失敗したファイルへは保存せず原本を変えない()
    {
        File.WriteAllText(CommandFile, Broken);
        byte[] original = File.ReadAllBytes(CommandFile);

        var result = CommandList.Load(baseName);

        result.Status.Should().Be(ConfigLoadStatus.Failed);
        result.Value.Commands.Should().BeEmpty();
        var save = () => Commands("new").Save(failures.Add, baseName);
        save().Should().BeFalse();
        failures.Should().ContainSingle().Which.Kind.Should().Be(ConfigSaveFailureKind.Blocked);
        failures[0].Message.Should().NotContain(dir);
        File.ReadAllBytes(CommandFile).Should().Equal(original);
    }

    [Fact]
    public void 復元で原本を保全してバックアップの内容へ戻し保存を再開する()
    {
        Commands("a", "b").Save(failures.Add, baseName);
        CommandList.Load(baseName).Status.Should().Be(ConfigLoadStatus.Loaded);
        File.WriteAllText(CommandFile, Broken);

        var failed = CommandList.Load(baseName);
        failed.Status.Should().Be(ConfigLoadStatus.Failed);
        failed.BackupAvailable.Should().BeTrue();

        var restored = CommandList.Store.RestoreFromBackup(baseName);
        Names(restored).Should().Equal("a", "b");
        var brokenFiles = Directory.GetFiles(dir, "らんちゃ.cmd.cfg.broken-*");
        brokenFiles.Should().ContainSingle();
        File.ReadAllText(brokenFiles[0]).Should().Be(Broken);

        restored.Add(new Command { Name = "c", FileName = "c.exe" });
        restored.Save(failures.Add, baseName);
        var reloaded = CommandList.Load(baseName);
        reloaded.Status.Should().Be(ConfigLoadStatus.Loaded);
        Names(reloaded.Value).Should().Equal("a", "b", "c");
    }

    [Fact]
    public void 保存時に直前の正常な内容をバックアップへ写す()
    {
        Commands("a").Save(failures.Add, baseName);
        var loaded = CommandList.Load(baseName).Value;
        loaded.Add(new Command { Name = "b", FileName = "b.exe" });
        loaded.Save(failures.Add, baseName);
        loaded.Add(new Command { Name = "c", FileName = "c.exe" });
        loaded.Save(failures.Add, baseName);

        var backup = XmlTestSerializer.DeserializeFromFile<CommandList>(ConfigFileState.BackupName(CommandFile));
        Names(backup).Should().Equal("a", "b");
        Names(CommandList.Load(baseName).Value).Should().Equal("a", "b", "c");
    }

    [Fact]
    public void 外部で壊れた本体はバックアップへ写さず別名で保全する()
    {
        Commands("a").Save(failures.Add, baseName);
        var loaded = CommandList.Load(baseName).Value;
        File.WriteAllText(CommandFile, Broken);

        loaded.Add(new Command { Name = "b", FileName = "b.exe" });
        loaded.Save(failures.Add, baseName);

        var backup = XmlTestSerializer.DeserializeFromFile<CommandList>(ConfigFileState.BackupName(CommandFile));
        Names(backup).Should().Equal("a");
        var brokenFiles = Directory.GetFiles(dir, "らんちゃ.cmd.cfg.broken-*");
        brokenFiles.Should().ContainSingle();
        File.ReadAllText(brokenFiles[0]).Should().Be(Broken);
        Names(CommandList.Load(baseName).Value).Should().Equal("a", "b");
    }

    [Fact]
    public void バックアップを作成できない場合は本体を置換しない()
    {
        Commands("a").Save(failures.Add, baseName);
        var loaded = CommandList.Load(baseName).Value;
        byte[] original = File.ReadAllBytes(CommandFile);
        File.Delete(ConfigFileState.BackupName(CommandFile));
        Directory.CreateDirectory(ConfigFileState.BackupName(CommandFile));

        loaded.Add(new Command { Name = "b", FileName = "b.exe" });
        var save = () => loaded.Save(failures.Add, baseName);

        save().Should().BeFalse();
        failures.Should().ContainSingle().Which.Kind.Should().Be(ConfigSaveFailureKind.Write);
        File.ReadAllBytes(CommandFile).Should().Equal(original);
    }

    [Fact]
    public void 読込時にバックアップを作成できない場合は結果に失敗を含める()
    {
        Commands("a").Save(failures.Add, baseName);
        Directory.CreateDirectory(ConfigFileState.BackupName(CommandFile));

        var result = CommandList.Load(baseName);

        result.Status.Should().Be(ConfigLoadStatus.Loaded);
        Names(result.Value).Should().Equal("a");
        result.BackupError.Should().NotBeNull();

        Directory.Delete(ConfigFileState.BackupName(CommandFile));
        CommandList.Load(baseName).BackupError.Should().BeNull();
    }

    [Fact]
    public void 本体もバックアップも無い初回は初期値で保存できる()
    {
        var result = CommandList.Load(baseName);

        result.Status.Should().Be(ConfigLoadStatus.NotFound);
        result.Value.Commands.Should().BeEmpty();
        result.Value.Add(new Command { Name = "a", FileName = "a.exe" });
        result.Value.Save(failures.Add, baseName);
        Names(CommandList.Load(baseName).Value).Should().Equal("a");
    }

    [Fact]
    public void バックアップだけがある場合は読込失敗として扱う()
    {
        Commands("a").Save(failures.Add, baseName);
        CommandList.Load(baseName);
        File.Delete(CommandFile);

        var result = CommandList.Load(baseName);

        result.Status.Should().Be(ConfigLoadStatus.Failed);
        result.BackupAvailable.Should().BeTrue();
        var save = () => Commands("x").Save(failures.Add, baseName);
        save().Should().BeFalse();
        failures.Should().ContainSingle().Which.Kind.Should().Be(ConfigSaveFailureKind.Blocked);
        Names(CommandList.Store.RestoreFromBackup(baseName)).Should().Equal("a");
    }

    [Fact]
    public void 破損したXMLを旧形式の空データとして扱わない()
    {
        File.WriteAllText(CommandFile, Broken);
        CommandList.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);

        File.WriteAllText(CommandFile, "<?xml version=\"1.0\"?>\r\n<CommandList>\r\n  <Commands>\r\n    <Command>x = a.exe\\n\\n\\n0\\n3\r\n");
        CommandList.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);

        string configFile = Config.Store.FileName(baseName);
        File.WriteAllText(configFile, "<?xml version=\"1.0\"?><Config><TrayIcon>");
        Config.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);
    }

    const string NilConfig = """<Config xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:nil="true"/>""";

    [Fact]
    public void 設定がnullなら保存を止め正常なバックアップから復元できる()
    {
        var config = new Config { HotKey = "F8" };
        config.Save(failures.Add, baseName).Should().BeTrue();
        var loaded = Config.Load(baseName);
        File.WriteAllText(loaded.FileName, NilConfig);
        var failed = Config.Load(baseName);
        failed.Status.Should().Be(ConfigLoadStatus.Failed);
        failed.BackupAvailable.Should().BeTrue();
        failed.Value.Save(failures.Add, baseName).Should().BeFalse();
        File.ReadAllText(loaded.FileName).Should().Be(NilConfig);
        Config.Store.RestoreFromBackup(baseName).HotKey.Should().Be("F8");
        Config.Load(baseName).Value.HotKey.Should().Be("F8");
    }

    [Fact]
    public void nullの退避から本体を置き換えず保存直前にnullになった本体は別名で保全する()
    {
        var config = new Config { HotKey = "F8" };
        config.Save(failures.Add, baseName).Should().BeTrue();
        string file = Config.Store.FileName(baseName);
        string backup = ConfigFileState.BackupName(file);
        byte[] original = File.ReadAllBytes(file);
        File.WriteAllText(backup, NilConfig);
        Action restore = () => Config.Store.RestoreFromBackup(baseName);
        restore.Should().Throw<System.Xml.XmlException>();
        File.ReadAllBytes(file).Should().Equal(original);

        Config.Load(baseName).Status.Should().Be(ConfigLoadStatus.Loaded);
        File.WriteAllText(file, NilConfig);
        config.HotKey = "F9";
        config.Save(failures.Add, baseName).Should().BeTrue();
        File.ReadAllBytes(backup).Should().Equal(original);
        File.ReadAllText(Directory.GetFiles(dir, "らんちゃ.cfg.broken-*").Single()).Should().Be(NilConfig);
    }

    [Fact]
    public void 旧形式の設定は読込に成功する()
    {
        File.WriteAllText(CommandFile, "mycmd = test.exe\\n-param\\n\\n0\\n3\r\n");

        var result = CommandList.Load(baseName);

        result.Status.Should().Be(ConfigLoadStatus.Loaded);
        var command = result.Value.Commands.Should().ContainSingle().Subject;
        command.Name.Should().Be("mycmd");
        command.FileName.Should().Be("test.exe");
        command.Param.Should().Be("-param");
    }

    [Fact]
    public void 各データ型で読込失敗から復元まで成立する()
    {
        var config = new Config { TrayIcon = false };
        AssertRecovery(Config.Store, config, c => c.TrayIcon.ToString());
        AssertRecovery(CommandList.Store, Commands("a"), c => string.Join(",", Names(c)));
        AssertRecovery(ButtonLauncherData.Store, new ButtonLauncherData { Columns = 3 }, b => b.Columns.ToString());
        AssertRecovery(SchedulerData.Store, new SchedulerData { Items = [new SchedulerItem { Name = "s" }] },
            s => string.Join(",", s.Items.Select(i => i.Name)));
        AssertRecovery(MemoData.Store, new MemoData { Tabs = [new MemoTab { Name = "t", Text = "本文" }] },
            m => string.Join(",", m.Tabs.Select(t => t.Name + ":" + t.Text)));
    }

    void AssertRecovery<T>(ConfigFile<T> store, T sample, Func<T, string> probe)
        where T : ConfigStore, new()
    {
        string fileName = store.FileName(baseName);
        store.Save(sample, failures.Add, baseName).Should().BeTrue();
        store.Load(baseName).Status.Should().Be(ConfigLoadStatus.Loaded, typeof(T).Name);
        File.WriteAllText(fileName, "<?xml version=\"1.0\"?><Broken>");
        byte[] broken = File.ReadAllBytes(fileName);

        var failed = store.Load(baseName);
        failed.Status.Should().Be(ConfigLoadStatus.Failed, typeof(T).Name);
        var save = () => store.Save(new T(), failures.Add, baseName);
        save().Should().BeFalse(typeof(T).Name);
        File.ReadAllBytes(fileName).Should().Equal(broken, typeof(T).Name);

        var restored = store.RestoreFromBackup(baseName);
        probe(restored).Should().Be(probe(sample), typeof(T).Name);
        store.Save(restored, failures.Add, baseName).Should().BeTrue();
        probe(store.Load(baseName).Value).Should().Be(probe(sample), typeof(T).Name);
    }

    [Fact]
    public void コマンド一覧を読めない場合は送るからの追加をしない()
    {
        File.WriteAllText(CommandFile, Broken);
        byte[] original = File.ReadAllBytes(CommandFile);

        var rejected = new List<ConfigLoadResult<CommandList>>();
        var result = CommandList.AddAndSave(new Command { Name = "added", FileName = "added.exe" },
            failures.Add, rejected.Add, baseName);

        result.Should().BeFalse();
        rejected.Should().ContainSingle().Which.Status.Should().Be(ConfigLoadStatus.Failed);
        File.ReadAllBytes(CommandFile).Should().Equal(original);
    }

    [Fact]
    public void 送るからの追加は既存のコマンドを保つ()
    {
        Commands("a").Save(failures.Add, baseName);

        var result = CommandList.AddAndSave(new Command { Name = "b", FileName = "b.exe" },
            failures.Add, _ => Assert.Fail("正常な一覧の読み込みに失敗した"), baseName);

        result.Should().BeTrue();
        Names(CommandList.Load(baseName).Value).Should().Equal("a", "b");
    }

    [Fact]
    public void 送るの追加を取り込む保存に失敗しても再試行で二重に登録しない()
    {
        var resident = CommandList.Load(baseName).Value;
        resident.Add(new Command { Name = "a" });
        CommandList.AddAndSave(new Command { Name = "b" }, failures.Add, _ => Assert.Fail(), baseName)
            .Should().BeTrue();
        Directory.CreateDirectory(CommandFile + ".tmp");
        resident.Save(failures.Add, baseName).Should().BeFalse();
        Names(CommandList.Load(baseName).Value).Should().Equal("b");
        Directory.Delete(CommandFile + ".tmp");
        resident.Save(failures.Add, baseName).Should().BeTrue();
        Names(CommandList.Load(baseName).Value).Should().Equal("a", "b");
    }

    [Fact]
    public void 読込失敗したメモへ自動保存しない()
    {
        string memoFile = MemoData.Store.FileName(baseName);
        File.WriteAllText(memoFile, "<?xml version=\"1.0\"?><MemoData><Tabs>");
        byte[] original = File.ReadAllBytes(memoFile);

        var result = MemoData.Load(baseName);
        result.Status.Should().Be(ConfigLoadStatus.Failed);
        result.Value.Tabs.Add(new MemoTab { Name = "t", Text = "入力" });
        var save = () => result.Value.Save(failures.Add, baseName);

        save().Should().BeFalse();
        failures.Should().ContainSingle().Which.Kind.Should().Be(ConfigSaveFailureKind.Blocked);
        File.ReadAllBytes(memoFile).Should().Equal(original);
    }

    [Fact]
    public void ドットを含むベース名の障害ログはベース名の一部を残さず設定の種類を記録する()
    {
        string ext = ".lc" + Guid.NewGuid().ToString("N")[..8] + ".cfg";
        var store = new ConfigFile<Config>(ext);
        string dotted = Path.Combine(dir, "launcher.synth-user.synth-host");
        string file = store.FileName(dotted);
        var log = DiagnosticLogDelta.Start();

        store.Save(new Config(), failures.Add, dotted).Should().BeTrue();
        File.Delete(file + ".bak");
        Directory.CreateDirectory(file + ".bak");
        store.Load(dotted).BackupError.Should().NotBeNull();
        File.WriteAllText(file, "<Config>");
        store.Load(dotted).Status.Should().Be(ConfigLoadStatus.Failed);
        Directory.Delete(file + ".bak");
        File.WriteAllText(file + ".bak", "<Config/>");
        File.Delete(file);
        store.Load(dotted).Status.Should().Be(ConfigLoadStatus.Failed);

        var lines = log.Lines().Where(line => line.Contains(ext, StringComparison.Ordinal)).ToList();
        lines.Should().Contain(line => line.Contains("[Config.Load]", StringComparison.Ordinal) && line.Contains("読込失敗", StringComparison.Ordinal));
        lines.Should().Contain(line => line.Contains("[Config.Load]", StringComparison.Ordinal) && line.Contains("バックアップだけ", StringComparison.Ordinal));
        lines.Should().Contain(line => line.Contains("[Config.Backup]", StringComparison.Ordinal));
        log.Lines().Should().NotContain(line => line.Contains("synth-user", StringComparison.Ordinal) || line.Contains("synth-host", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 保存停止から戻った後の失敗は改めて通知する(bool restore)
    {
        Commands("a").Save(failures.Add, baseName);
        CommandList.Load(baseName);
        FailToSave();
        FailToSave();
        failures.Should().ContainSingle("同じ失敗は繰り返し通知しない");

        if (restore) CommandList.Store.RestoreFromBackup(baseName);
        else File.Copy(ConfigFileState.BackupName(CommandFile), CommandFile, overwrite: true);
        CommandList.Load(baseName).Status.Should().Be(ConfigLoadStatus.Loaded);
        FailToSave();

        failures.Select(failure => failure.Kind).Should().Equal(ConfigSaveFailureKind.Blocked, ConfigSaveFailureKind.Blocked);

        void FailToSave()
        {
            File.WriteAllText(CommandFile, Broken);
            CommandList.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);
            Commands("b").Save(failures.Add, baseName).Should().BeFalse();
        }
    }
}
