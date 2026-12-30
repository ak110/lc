using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class ConfigSaveTests : IDisposable
{
    readonly string directory = Path.Combine(Path.GetTempPath(), "lc_save_" + Guid.NewGuid().ToString("N"));

    public ConfigSaveTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, true);

    [Fact]
    public void 六種類とも書込失敗を毎回通知し成功するまでの二回目以降を繰り返しとする()
    {
        CheckWriteFailure(new ConfigFile<Config>(".cfg"));
        CheckWriteFailure(new ConfigFile<CommandList>(".cmd.cfg"));
        CheckWriteFailure(new ConfigFile<ButtonLauncherData>(".btns.cfg"));
        CheckWriteFailure(new ConfigFile<MemoData>(".memo.cfg"));
        CheckWriteFailure(new ConfigFile<SchedulerData>(".sch.cfg"));
        CheckWriteFailure(new ConfigFile<Data>(".dat", protectOriginal: false));
    }

    void CheckWriteFailure<T>(ConfigFile<T> store) where T : ConfigStore, new()
    {
        string baseName = Path.Combine(directory, "data");
        string path = store.FileName(baseName);
        List<ConfigSaveFailure> failures = [];
        store.Load(baseName);
        Directory.CreateDirectory(path + ".tmp");
        store.Save(new T(), failures.Add, baseName).Should().BeFalse();
        store.Save(new T(), failures.Add, baseName).Should().BeFalse();
        failures.Select(f => (f.Kind, f.Repeated)).Should().Equal(
            (ConfigSaveFailureKind.Write, false), (ConfigSaveFailureKind.Write, true));
        Directory.Delete(path + ".tmp");
        store.Save(new T(), failures.Add, baseName).Should().BeTrue();
        Directory.CreateDirectory(path + ".tmp");
        store.Save(new T(), failures.Add, baseName).Should().BeFalse();
        failures.Select(f => f.Repeated).Should().Equal(false, true, false);
        Directory.Delete(path + ".tmp");
    }

    [Fact]
    public void 保存停止と書込失敗を別々に通知して読込状態を窓口ごとに持つ()
    {
        string baseName = Path.Combine(directory, "data");
        var store = new ConfigFile<Config>(".cfg");
        string path = store.FileName(baseName);
        File.WriteAllText(path, "<Config>");
        store.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);
        List<ConfigSaveFailure> failures = [];
        store.Save(new Config(), failures.Add, baseName).Should().BeFalse();
        store.Save(new Config(), failures.Add, baseName).Should().BeFalse();
        failures.Select(f => (f.Kind, f.Repeated)).Should().Equal(
            (ConfigSaveFailureKind.Blocked, false), (ConfigSaveFailureKind.Blocked, true));

        File.Delete(path);
        var independent = new ConfigFile<Config>(".cfg");
        independent.Save(new Config(), failures.Add, baseName).Should().BeTrue();
        store.Save(new Config(), failures.Add, baseName).Should().BeFalse();
        failures[^1].Repeated.Should().BeTrue("別の窓口の保存では保存停止が解けない");

        store.Load(baseName).Status.Should().Be(ConfigLoadStatus.Loaded);
        Directory.CreateDirectory(path + ".tmp");
        store.Save(new Config(), failures.Add, baseName).Should().BeFalse();
        failures[^1].Should().Be(new ConfigSaveFailure(".cfg", ConfigSaveFailureKind.Write));
    }

    [Fact]
    public void 実行状態は破損読込後も保存できバックアップを作成しない()
    {
        string baseName = Path.Combine(directory, "data");
        var store = new ConfigFile<Data>(".dat", protectOriginal: false);
        string path = store.FileName(baseName);
        File.WriteAllText(path, "<Data>");
        store.Load(baseName).Status.Should().Be(ConfigLoadStatus.Failed);
        store.Save(new Data { WindowHandle = 42 }, _ => Assert.Fail("実行状態を保存できない"), baseName)
            .Should().BeTrue();
        store.Load(baseName).Value.WindowHandle.Should().Be(42);
        File.Exists(path + ".bak").Should().BeFalse();
    }

    [Fact]
    public void 送る登録の保存失敗を成功として返さない()
    {
        string baseName = Path.Combine(directory, "data");
        Directory.CreateDirectory(CommandList.Store.FileName(baseName) + ".tmp");
        List<ConfigSaveFailure> failures = [];
        CommandList.AddAndSave(new Command { Name = "追加", FileName = "a.exe" }, failures.Add,
            _ => Assert.Fail("初回読込は成功する"), baseName).Should().BeFalse();
        failures.Should().ContainSingle().Which.Kind.Should().Be(ConfigSaveFailureKind.Write);
        File.Exists(CommandList.Store.FileName(baseName)).Should().BeFalse();
    }
}
