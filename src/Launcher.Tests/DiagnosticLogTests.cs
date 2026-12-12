using FluentAssertions;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class DiagnosticLogTests : IDisposable
{
    readonly DirectoryInfo tempDir = Directory.CreateTempSubdirectory("launcher-diagnosticlog-tests-");
    readonly MutableTimeProvider clock = new();

    public void Dispose() => tempDir.Delete(recursive: true);

    [Fact]
    public void 書き込み_日跨ぎでファイルを切り替えて保持境界より古いログだけ削除する()
    {
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        writer.Info("Test", "前日");
        var expired = Path.Combine(tempDir.FullName, "expired.log");
        var boundary = Path.Combine(tempDir.FullName, "boundary.log");
        File.WriteAllText(expired, "古いログ");
        File.WriteAllText(boundary, "境界ログ");
        clock.Now = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
        File.SetLastWriteTimeUtc(expired, clock.Now.UtcDateTime.AddDays(-7).AddSeconds(-1));
        File.SetLastWriteTimeUtc(boundary, clock.Now.UtcDateTime.AddDays(-7));

        writer.Warn("Test", "当日", "対応不要");

        File.ReadAllText(Path.Combine(tempDir.FullName, "20260101.log")).Should().Contain("前日").And.NotContain("当日");
        File.ReadAllText(Path.Combine(tempDir.FullName, "20260102.log")).Should().Contain("[WARN] [Test] 当日");
        File.Exists(expired).Should().BeFalse();
        File.ReadAllText(boundary).Should().Be("境界ログ");
    }

    [Fact]
    public void 書き込み_毎分上限と次の窓の再開を独立インスタンスで管理する()
    {
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        for (var i = 0; i < 200; i++) writer.Info("Test", "記録");
        writer.Info("Test", "上限超過");
        var path = Path.Combine(tempDir.FullName, "20260101.log");
        File.ReadAllLines(path).Should().HaveCount(200);
        clock.Now = clock.Now.AddMinutes(1);
        writer.Info("Test", "再開");
        File.ReadAllLines(path).Should().HaveCount(201);
        File.ReadAllText(path).Should().Contain("再開").And.NotContain("上限超過");
        new DiagnosticLogWriter(tempDir.FullName, clock).Debug("Test", "独立");
        File.ReadAllText(path).Should().Contain("[DEBUG] [Test] 独立");
    }

    [Fact]
    public void ファビコン失敗_URLとメッセージを保存しない()
    {
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        var cache = new FaviconCache(Path.Combine(tempDir.FullName, "favicons"), writer.Warn);
        cache.Get("https://user:secret@[invalid/path?token=secret", true).Should().BeNull();
        var content = File.ReadAllText(Path.Combine(tempDir.FullName, "20260101.log"));
        content.Should().Contain("UriFormatException");
        content.Should().NotContain("https://").And.NotContain("secret").And.NotContain("invalid");
    }

    [Fact]
    public void 書き込み_利用不能な保存先で例外を漏らさない()
    {
        var blocked = Path.Combine(tempDir.FullName, "file");
        File.WriteAllText(blocked, "ファイル");
        var write = () => new DiagnosticLogWriter(blocked, clock).Error("Test", "失敗", "対応不要");
        write.Should().NotThrow();
        new DiagnosticLogWriter(null, clock).Info("Test", "無効");
    }

    [Fact]
    public void 現地の深夜に日別ファイルを切り替える()
    {
        clock.Zone = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");
        clock.Now = new DateTimeOffset(2026, 1, 1, 14, 59, 59, TimeSpan.Zero);
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        writer.Info("Test", "前日");
        clock.Now = clock.Now.AddSeconds(1);
        writer.Info("Test", "当日");

        File.ReadAllLines(Path.Combine(tempDir.FullName, "20260101.log")).Should().Equal(
            "2026-01-01 23:59:59.000 +09:00 [INFO] [Test] 前日");
        File.ReadAllLines(Path.Combine(tempDir.FullName, "20260102.log")).Should().Equal(
            "2026-01-02 00:00:00.000 +09:00 [INFO] [Test] 当日");
    }

    [Fact]
    public void 夏時間終了で繰り返す時刻の失敗を区別し例外の秘密は残さない()
    {
        clock.Zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        clock.Now = new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero);
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        writer.Info("Test", "開始");
        try
        {
            throw new InvalidOperationException("token=synth-secret\r\n偽の記録");
        }
        catch (InvalidOperationException ex)
        {
            writer.Error("Test", ex, "再起動する");
            clock.Now = clock.Now.AddHours(1);
            writer.Error("Test", ex, "再起動する");
        }
        var lines = File.ReadAllLines(Path.Combine(tempDir.FullName, "20261101.log"));
        lines.Should().Equal(
            "2026-11-01 01:30:00.000 -04:00 [INFO] [Test] 開始",
            "2026-11-01 01:30:00.000 -04:00 [ERROR] [Test] System.InvalidOperationException 次の操作: 再起動する",
            "2026-11-01 01:30:00.000 -05:00 [ERROR] [Test] System.InvalidOperationException 次の操作: 再起動する");
    }

    [Fact]
    public void WarnとError_文面と同じ行に次の操作を書く()
    {
        var writer = new DiagnosticLogWriter(tempDir.FullName, clock);
        writer.Warn("Test", "警告の事実", "対応不要（処理は継続した）");
        writer.Error("Test", "失敗の事実", "画面の案内に従う");
        File.ReadAllLines(Path.Combine(tempDir.FullName, "20260101.log")).Should().Equal(
            "2026-01-01 23:58:00.000 +00:00 [WARN] [Test] 警告の事実 次の操作: 対応不要（処理は継続した）",
            "2026-01-01 23:58:00.000 +00:00 [ERROR] [Test] 失敗の事実 次の操作: 画面の案内に従う");
    }

    sealed class MutableTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 23, 58, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;
        public override TimeZoneInfo LocalTimeZone => Zone;
    }

    [Fact]
    public void MigrateLegacyDirectory_旧crashlogが存在しない場合はno_opとなる()
    {
        using var exeDir = new TempDirectory("launcher-migrate-tests-");

        DiagnosticLog.MigrateLegacyDirectory(exeDir.Path);

        Directory.Exists(Path.Combine(exeDir.Path, "logs")).Should().BeFalse();
        Directory.Exists(Path.Combine(exeDir.Path, "crash-log")).Should().BeFalse();
    }

    [Fact]
    public void MigrateLegacyDirectory_logs未作成なら丸ごとlogsへ改名する()
    {
        using var exeDir = new TempDirectory("launcher-migrate-tests-");
        var legacy = Directory.CreateDirectory(Path.Combine(exeDir.Path, "crash-log"));
        File.WriteAllText(Path.Combine(legacy.FullName, "20260101.log"), "old");

        DiagnosticLog.MigrateLegacyDirectory(exeDir.Path);

        var target = Path.Combine(exeDir.Path, "logs");
        Directory.Exists(target).Should().BeTrue();
        Directory.Exists(legacy.FullName).Should().BeFalse();
        File.ReadAllText(Path.Combine(target, "20260101.log")).Should().Be("old");
    }

    [Fact]
    public void MigrateLegacyDirectory_logs既存時はlog個別移動と空crashlog削除で完了する()
    {
        using var exeDir = new TempDirectory("launcher-migrate-tests-");
        var legacy = Directory.CreateDirectory(Path.Combine(exeDir.Path, "crash-log"));
        var target = Directory.CreateDirectory(Path.Combine(exeDir.Path, "logs"));
        File.WriteAllText(Path.Combine(legacy.FullName, "20260101.log"), "old");
        File.WriteAllText(Path.Combine(target.FullName, "20260202.log"), "new");

        DiagnosticLog.MigrateLegacyDirectory(exeDir.Path);

        Directory.Exists(legacy.FullName).Should().BeFalse();
        File.ReadAllText(Path.Combine(target.FullName, "20260101.log")).Should().Be("old");
        File.ReadAllText(Path.Combine(target.FullName, "20260202.log")).Should().Be("new");
    }

    [Fact]
    public void MigrateLegacyDirectory_移動先で同名ファイルがある場合は元ファイルを残す()
    {
        using var exeDir = new TempDirectory("launcher-migrate-tests-");
        var legacy = Directory.CreateDirectory(Path.Combine(exeDir.Path, "crash-log"));
        var target = Directory.CreateDirectory(Path.Combine(exeDir.Path, "logs"));
        File.WriteAllText(Path.Combine(legacy.FullName, "20260101.log"), "old");
        File.WriteAllText(Path.Combine(target.FullName, "20260101.log"), "new");

        DiagnosticLog.MigrateLegacyDirectory(exeDir.Path);

        File.ReadAllText(Path.Combine(target.FullName, "20260101.log")).Should().Be("new");
        Directory.Exists(legacy.FullName).Should().BeTrue();
        File.ReadAllText(Path.Combine(legacy.FullName, "20260101.log")).Should().Be("old");
    }

    sealed class TempDirectory : IDisposable
    {
        public string Path { get; }

        public TempDirectory(string prefix)
        {
            Path = Directory.CreateTempSubdirectory(prefix).FullName;
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
