using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using FluentAssertions;
using Launcher.Core;
using Launcher.Updater;
using Xunit;

namespace Launcher.Tests;

public sealed class UpdatePerformerTests
{
    [Fact]
    public async Task 配信されたZIPを展開し公開引数と元の環境変数で新しい実行ファイルを起動する()
    {
        using var env = new UpdateEnvironment();
        const string markerKey = "LC_UPDATE_ENV_MARKER";
        const string markerValue = "keep-100%&(value)";
        const string outputKey = "LC_UPDATE_TEST_OUT";
        string? previous = Environment.GetEnvironmentVariable(markerKey);
        string? previousOut = Environment.GetEnvironmentVariable(outputKey);
        string receivedFile = Path.Combine(Path.GetTempPath(), "lc_update_out_" + Guid.NewGuid().ToString("N")[..8] + ".txt");
        Environment.SetEnvironmentVariable(markerKey, markerValue);
        Environment.SetEnvironmentVariable(outputKey, receivedFile);
        try
        {
            env.WriteApp("app.cmd", "@exit\r\n");
            env.WriteApp("user.cfg", "user-data");
            string newCmd = string.Join("\r\n",
                "@echo off",
                "chcp 65001 >NUL",
                "setlocal enabledelayedexpansion",
                "set \"A1=%~1\"",
                "set \"A2=%~2\"",
                "set \"A3=%~3\"",
                $">\"!{outputKey}!\" echo !A1!^|!A2!^|!A3!^|!{markerKey}!",
                "");

            using var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            var serving = ServeAsync(server, CreateZip(("app.cmd", newCmd), ("sub/lib.dll", "new-lib")));

            var release = new GitHubRelease
            {
                DownloadUrl = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/update.zip",
            };
            int pid = await UpdatePerformer.PerformUpdateAsync(release,
                appExecutable: env.AppPath("app.cmd"), processId: 4242, tempRoot: env.Root);
            await serving;

            try
            {
                using var process = Process.GetProcessById(pid);
                process.WaitForExit(30_000).Should().BeTrue();
            }
            catch (ArgumentException) { }
            File.ReadAllText(receivedFile).Trim()
                .Should().Be($"--apply-update|4242|{env.AppDir}|{markerValue}");

            string zip = Directory.GetFiles(env.Root, "*.zip").Single();
            string extracted = zip[..^4];
            File.ReadAllText(Path.Combine(extracted, "sub", "lib.dll")).Should().Be("new-lib");
            UpdatePerformer.CleanupTemp(extracted, env.Root);
            Directory.Exists(extracted).Should().BeFalse();
            File.Exists(zip).Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable(markerKey, previous);
            Environment.SetEnvironmentVariable(outputKey, previousOut);
            try { if (File.Exists(receivedFile)) File.Delete(receivedFile); } catch (IOException) { }
        }
    }

    [Fact]
    public void 公開引数の名前と順序は旧版との互換性のため固定されている()
    {
        var psi = UpdatePerformer.BuildApplyStartInfo(@"C:\temp\らんちゃ.exe", 12345, @"C:\app");
        psi.ArgumentList.Should().Equal("--apply-update", "12345", @"C:\app");
    }

    [Fact]
    public async Task 親プロセスの終了を待ってから入れ替えを行い新しいアプリを起動する()
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteApp("user.cfg", "user-data");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");
        env.WriteNew("added.txt", "new-added");
        File.WriteAllText(env.SourceDir + ".zip", "downloaded");
        File.WriteAllText(env.SourceDir + ".lc-update", "Launcher.Update");

        using var running = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c pause")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        })!;

        string? launchedExe = null;
        string[]? launchedArgs = null;
        var notified = new List<(string Message, MessageBoxIcon Icon)>();
        Task<UpdateApplyResult> applyTask;
        try
        {
            applyTask = Task.Run(() => UpdatePerformer.ApplyUpdateProcess(
                running.Id,
                env.AppDir,
                sourceDir: env.SourceDir,
                appExecutableName: "app.exe",
                launchApp: (exe, args) =>
                {
                    launchedExe = exe;
                    launchedArgs = args;
                    return true;
                },
                notify: (message, _, icon) => notified.Add((message, icon)),
                operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero },
                tempRoot: env.Root));

            await Task.Delay(200);
            applyTask.IsCompleted.Should().BeFalse("親プロセスが終了するまで待機する");
            env.ReadApp(@"sub\lib.dll").Should().Be("old-lib", "動作中のアプリのファイルは置き換えない");
        }
        finally
        {
            running.Kill(entireProcessTree: true);
            running.WaitForExit();
        }

        var result = await applyTask.WaitAsync(TimeSpan.FromSeconds(30));
        result.Should().Be(UpdateApplyResult.Succeeded);

        env.ReadApp("app.exe").Should().Be("new-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("new-lib");
        env.ReadApp("added.txt").Should().Be("new-added");
        env.ReadApp("user.cfg").Should().Be("user-data");
        launchedExe.Should().Be(env.AppPath("app.exe"));
        launchedArgs.Should().Equal(UpdatePerformer.CleanupUpdateArg + env.SourceDir);
        notified.Should().BeEmpty();
        Directory.GetDirectories(env.AppDir, "_update_backup_*").Should().BeEmpty();
        File.Exists(env.SourceDir + ".zip").Should().BeFalse();
    }

    [WindowsUiFact]
    public void apphostの実行ファイルで入れ替えに成功しても当日の診断ログを保ち更新後のアプリが起動する()
    {
        using var env = new UpdateEnvironment();
        string exeName = CopyLauncherAppHost(env.SourceDir);
        string appExePath = env.AppPath(exeName);
        env.WriteApp(exeName, "old-app");
        env.WriteApp("user.cfg", "user-data");
        WriteHeadlessConfig(env.AppDir);
        string todayLogRel = Path.Combine("logs", $"{DateTime.Now:yyyyMMdd}.log");
        string[] userLogLines =
        [
            "USER-LOG-LINE 1",
            "USER-LOG-LINE 2",
            "USER-LOG-LINE 3",
            "USER-LOG-LINE 4",
            "USER-LOG-LINE 5",
        ];
        env.WriteApp(todayLogRel, string.Join("\r\n", userLogLines) + "\r\n");
        env.WriteNew("marker.txt", "updated-by-apphost");

        try
        {
            var psi = new ProcessStartInfo(Path.Combine(env.SourceDir, exeName))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = env.SourceDir,
            };
            psi.ArgumentList.Add("--apply-update");
            psi.ArgumentList.Add("0");
            psi.ArgumentList.Add(env.AppDir);

            using var process = Process.Start(psi)!;
            process.WaitForExit(30_000).Should().BeTrue();
            process.ExitCode.Should().Be(0);

            env.ReadApp("marker.txt").Should().Be("updated-by-apphost");
            env.ReadApp("user.cfg").Should().Be("user-data");
            SpinWait.SpinUntil(
                () => (ReadIfPresent(env.AppPath(todayLogRel)) ?? "").Contains("App.Start", StringComparison.Ordinal),
                TimeSpan.FromSeconds(15))
                .Should().BeTrue("入れ替え後の新しいアプリが起動してApp.Startを記録する");

            string logText = env.ReadApp(todayLogRel);
            foreach (string line in userLogLines)
            {
                logText.Should().Contain(line, "更新前からあった当日ログの行を失わない");
            }
        }
        finally
        {
            KillProcessesByPath(appExePath);
        }
    }

    [WindowsUiFact]
    public void apphostの実行ファイルで使用中ファイルがある時は復元して当日ログを保つ()
    {
        using var env = new UpdateEnvironment();
        string exeName = CopyLauncherAppHost(env.SourceDir);
        string appExePath = env.AppPath(exeName);
        CopyLauncherAppHost(env.AppDir);
        WriteHeadlessConfig(env.AppDir);
        env.WriteApp("locked.dat", "old-locked");
        env.WriteNew("locked.dat", "new-locked");
        env.WriteNew("added.txt", "new-added");
        string todayLogRel = Path.Combine("logs", $"{DateTime.Now:yyyyMMdd}.log");
        string[] userLogLines = ["USER-LOG-1", "USER-LOG-2"];
        env.WriteApp(todayLogRel, string.Join("\r\n", userLogLines) + "\r\n");

        using var cts = new CancellationTokenSource();
        Task? closer = null;
        try
        {
            using (var locked = new FileStream(env.AppPath("locked.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var psi = new ProcessStartInfo(Path.Combine(env.SourceDir, exeName))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = env.SourceDir,
                };
                psi.ArgumentList.Add("--apply-update");
                psi.ArgumentList.Add("0");
                psi.ArgumentList.Add(env.AppDir);

                using var process = Process.Start(psi)!;
                closer = CloseMessageBoxLoopAsync(process.Id, "らんちゃの更新", cts.Token);
                process.WaitForExit(30_000).Should().BeTrue();
                process.ExitCode.Should().Be(0);
            }

            env.ReadApp("locked.dat").Should().Be("old-locked");
            File.Exists(env.AppPath("added.txt")).Should().BeFalse();
            string logText = env.ReadApp(todayLogRel);
            foreach (string line in userLogLines)
            {
                logText.Should().Contain(line, "復元後も当日ログの行を失わない");
            }
        }
        finally
        {
            cts.Cancel();
            try { closer?.Wait(TimeSpan.FromSeconds(5)); } catch (AggregateException) { }
            KillProcessesByPath(appExePath);
        }
    }

    [WindowsUiFact]
    public void apphostの実行ファイルを途中で強制終了しても設定とメモが変わらず旧ファイルが残る()
    {
        using var env = new UpdateEnvironment();
        string exeName = CopyLauncherAppHost(env.SourceDir);
        string appExePath = env.AppPath(exeName);
        env.WriteApp("らんちゃ.cfg", "settings-before");
        env.WriteApp("らんちゃ.memo.cfg", "memo-before");

        const int fileCount = 40;
        string payloadOld = new('A', 64 * 1024);
        string payloadNew = new('B', 64 * 1024);
        for (int i = 0; i < fileCount; i++)
        {
            string rel = Path.Combine("payload", $"f{i:D2}.dat");
            env.WriteApp(rel, $"old-{i}-{payloadOld}");
            env.WriteNew(rel, $"new-{i}-{payloadNew}");
        }

        try
        {
            var psi = new ProcessStartInfo(Path.Combine(env.SourceDir, exeName))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = env.SourceDir,
            };
            psi.ArgumentList.Add("--apply-update");
            psi.ArgumentList.Add("0");
            psi.ArgumentList.Add(env.AppDir);

            using var process = Process.Start(psi)!;
            SpinWait.SpinUntil(() =>
            {
                if (process.HasExited) return true;
                string[] backups = Directory.GetDirectories(env.AppDir, "_update_backup_*");
                return backups.Length > 0
                    && Directory.GetFiles(backups[0], "*", SearchOption.AllDirectories).Length > 0;
            }, TimeSpan.FromSeconds(10));

            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            process.WaitForExit(10_000).Should().BeTrue();

            env.ReadApp("らんちゃ.cfg").Should().Be("settings-before");
            env.ReadApp("らんちゃ.memo.cfg").Should().Be("memo-before");

            string[] backupDirs = Directory.GetDirectories(env.AppDir, "_update_backup_*");
            bool allNew = Enumerable.Range(0, fileCount).All(i =>
                ReadIfPresent(env.AppPath(Path.Combine("payload", $"f{i:D2}.dat"))) == $"new-{i}-{payloadNew}");
            if (!allNew)
            {
                for (int i = 0; i < fileCount; i++)
                {
                    string rel = Path.Combine("payload", $"f{i:D2}.dat");
                    string expectedOld = $"old-{i}-{payloadOld}";
                    bool inApp = ReadIfPresent(env.AppPath(rel)) == expectedOld;
                    bool inBackup = backupDirs.Any(b => ReadIfPresent(Path.Combine(b, rel)) == expectedOld);
                    (inApp || inBackup).Should().BeTrue($"旧ファイル {rel} が配置先または退避先に残る");
                }
            }
        }
        finally
        {
            KillProcessesByPath(appExePath);
        }
    }

    [Fact]
    public void 通常起動時の削除で残った更新一時フォルダーとZIPを除去し実行中フォルダーと退避物は残す()
    {
        using var env = new UpdateEnvironment();
        string tempRoot = Path.Combine(env.Root, "temp");
        string staleDir = Path.Combine(tempRoot, "launcher_update_0123abcd");
        string staleZip = staleDir + ".zip";
        string selfDir = Path.Combine(tempRoot, "launcher_update_89abcdef");
        string backupDir = Path.Combine(env.AppDir, "_update_backup_keep");
        string zipOnly = Path.Combine(tempRoot, "launcher_update_1234abcd");
        Directory.CreateDirectory(staleDir);
        foreach (string path in new[] { staleDir, zipOnly, selfDir })
        {
            File.WriteAllText(path + ".lc-update", "Launcher.Update");
        }
        File.WriteAllText(zipOnly + ".zip", "partial");
        File.WriteAllText(Path.Combine(staleDir, "app.exe"), "stale");
        File.WriteAllText(staleZip, "zip");
        Directory.CreateDirectory(selfDir);
        File.WriteAllText(Path.Combine(selfDir, "app.exe"), "self");
        string[] unrelated = ["other_dir", "launcher_update_notes", "launcher_update_1234567g",
            "launcher_update_0123456", "launcher_update_123456789", "launcher_update_20261227"];
        foreach (string name in unrelated)
        {
            string path = Path.Combine(tempRoot, name);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "memo.txt"), "memo");
            File.WriteAllText(path + ".zip", "archive");
        }
        Directory.CreateDirectory(backupDir);
        File.WriteAllText(Path.Combine(backupDir, "app.exe"), "backup");

        UpdatePerformer.CleanupStaleTempUpdates(tempRoot, selfDir);

        Directory.Exists(staleDir).Should().BeFalse();
        File.Exists(staleZip).Should().BeFalse();
        File.Exists(zipOnly + ".zip").Should().BeFalse();
        File.Exists(zipOnly + ".lc-update").Should().BeFalse();
        Directory.Exists(selfDir).Should().BeTrue("自分自身の実行フォルダーは消さない");
        foreach (string name in unrelated)
        {
            string path = Path.Combine(tempRoot, name);
            File.ReadAllText(Path.Combine(path, "memo.txt")).Should().Be("memo");
            File.ReadAllText(path + ".zip").Should().Be("archive");
        }
        Directory.Exists(backupDir).Should().BeTrue("配置先の退避物は消さない");
    }

    [Fact]
    public void 更新後の削除は一時領域直下の更新用フォルダーとZIPに限る()
    {
        using var env = new UpdateEnvironment();
        string current = Path.Combine(env.Root, "launcher_update_12345678");
        File.WriteAllText(current + ".lc-update", "Launcher.Update");
        File.WriteAllText(Path.Combine(env.AppDir, "launcher_update_0123abcd.lc-update"), "Launcher.Update");
        string[] keep = [Path.Combine(env.Root, "launcher_update_notes"), Path.Combine(env.Root, "launcher_update_20261227"),
            Path.Combine(env.AppDir, "launcher_update_0123abcd"), current];
        foreach (string path in keep)
        {
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "memo.txt"), "memo");
            File.WriteAllText(path + ".zip", "archive");

            UpdatePerformer.CleanupTemp(path, env.Root, current);

            File.ReadAllText(Path.Combine(path, "memo.txt")).Should().Be("memo");
            File.ReadAllText(path + ".zip").Should().Be("archive");
        }

        File.WriteAllText(env.SourceDir + ".lc-update", "Launcher.Update");
        env.WriteNew("app.exe", "updated");
        File.WriteAllText(env.SourceDir + ".zip", "downloaded");
        env.WriteNew("sub/lib.dll", "library");
        using (File.Open(Path.Combine(env.SourceDir, "app.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            UpdatePerformer.CleanupStaleTempUpdates(env.Root, current);
            File.ReadAllText(Path.Combine(env.SourceDir, "sub/lib.dll")).Should().Be("library");
            File.Exists(env.SourceDir + ".zip").Should().BeTrue();
        }
        UpdatePerformer.CleanupTemp(env.SourceDir, env.Root, current);
        Directory.Exists(env.SourceDir).Should().BeFalse();
        File.Exists(env.SourceDir + ".zip").Should().BeFalse();
    }

    [Fact]
    public void 配布ファイルの列挙は実行時生成のログとキャッシュと退避物を除外する()
    {
        using var env = new UpdateEnvironment();
        env.WriteNew("らんちゃ.exe", "bin");
        env.WriteNew(@"sub\lib.dll", "lib");
        env.WriteNew(@"logs\20261227.log", "runtime-log");
        env.WriteNew(@"favicons\example.com.png", "cache");
        env.WriteNew(@"_update_backup_12345678\old.dll", "backup");
        env.WriteNew("_update.bat", "legacy");

        UpdatePerformer.GetRelativeFiles(env.SourceDir)
            .Should().BeEquivalentTo(["らんちゃ.exe", Path.Combine("sub", "lib.dll")]);
    }

    [Fact]
    public void 使用中のファイルがある場合は自動で旧版へ戻し通知する()
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteApp("user.cfg", "user-data");
        env.WriteNew("added.txt", "new-added");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");

        string? launchedExe = null;
        string[]? launchedArgs = null;
        var notified = new List<(string Message, MessageBoxIcon Icon)>();

        File.WriteAllText(env.SourceDir + ".lc-update", "Launcher.Update");
        File.WriteAllText(env.SourceDir + ".zip", "downloaded");
        using (var locked = new FileStream(env.AppPath(@"sub\lib.dll"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var result = UpdatePerformer.ApplyUpdateProcess(
                0,
                env.AppDir,
                sourceDir: env.SourceDir,
                appExecutableName: "app.exe",
                launchApp: (exe, args) =>
                {
                    launchedExe = exe;
                    launchedArgs = args;
                    return true;
                },
                notify: (message, _, icon) => notified.Add((message, icon)),
                operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero },
                tempRoot: env.Root);

            result.Should().Be(UpdateApplyResult.Restored);
        }
        File.Exists(env.SourceDir + ".zip").Should().BeFalse();

        env.ReadApp("app.exe").Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        env.ReadApp("user.cfg").Should().Be("user-data");
        File.Exists(env.AppPath("added.txt")).Should().BeFalse("更新前に無かったファイルは削除する");
        Directory.GetDirectories(env.AppDir, "_update_backup_*").Should().BeEmpty();
        launchedExe.Should().Be(env.AppPath("app.exe"));
        launchedArgs.Should().BeEmpty("旧版へ未知の削除引数を渡して登録画面を開かせない");
        UpdatePerformer.CleanupStaleTempUpdates(env.Root, env.AppDir);
        Directory.Exists(env.SourceDir).Should().BeFalse();
        notified.Should().ContainSingle();
        notified[0].Icon.Should().Be(MessageBoxIcon.Warning);
        notified[0].Message.Should().Be(UpdatePerformer.BuildRestoredMessage());
    }

    [Fact]
    public void 更新後や復元後の自動起動に失敗した時は手動起動を案内する()
    {
        using (var env = new UpdateEnvironment())
        {
            env.WriteApp("app.exe", "old-app");
            env.WriteNew("app.exe", "new-app");
            var notified = new List<(string Message, MessageBoxIcon Icon)>();
            File.WriteAllText(env.SourceDir + ".zip", "unrelated");

            var result = UpdatePerformer.ApplyUpdateProcess(
                0,
                env.AppDir,
                sourceDir: env.SourceDir,
                appExecutableName: "app.exe",
                launchApp: (_, _) => false,
                notify: (message, _, icon) => notified.Add((message, icon)),
                operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero });

            result.Should().Be(UpdateApplyResult.Succeeded);
            File.ReadAllText(env.SourceDir + ".zip").Should().Be("unrelated");
            notified.Should().ContainSingle();
            notified[0].Icon.Should().Be(MessageBoxIcon.Warning);
            notified[0].Message.Should().Be(UpdatePerformer.BuildUpdatedLaunchFailedMessage());
            notified[0].Message.Should().Contain("手動で");
        }

        using (var env = new UpdateEnvironment())
        {
            env.WriteApp("app.exe", "old-app");
            env.WriteApp("locked.dat", "old-locked");
            env.WriteNew("app.exe", "new-app");
            env.WriteNew("locked.dat", "new-locked");
            var notified = new List<(string Message, MessageBoxIcon Icon)>();

            using (var locked = new FileStream(env.AppPath("locked.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var result = UpdatePerformer.ApplyUpdateProcess(
                    0,
                    env.AppDir,
                    sourceDir: env.SourceDir,
                    appExecutableName: "app.exe",
                    launchApp: (_, _) => false,
                    notify: (message, _, icon) => notified.Add((message, icon)),
                    operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero });

                result.Should().Be(UpdateApplyResult.Restored);
            }

            notified.Should().ContainSingle();
            notified[0].Icon.Should().Be(MessageBoxIcon.Warning);
            notified[0].Message.Should().Be(UpdatePerformer.BuildRestoredLaunchFailedMessage());
            notified[0].Message.Should().NotContain("起動しました");
            notified[0].Message.Should().Contain("手動で");
        }
    }

    [Fact]
    public void 退避失敗でコピーせず元へ戻す()
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");
        env.WriteNew("added.txt", "new-added");

        var result = env.Run(["app.exe", @"sub\lib.dll", "added.txt"], ["backup:1"]);

        result.Should().Be(UpdateApplyResult.Restored);
        env.ReadApp("app.exe").Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        File.Exists(env.AppPath("added.txt")).Should().BeFalse("コピーへ進まない");
    }

    [Fact]
    public void 復旧失敗で退避物を残し手動復旧を案内する()
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");

        string message = "";
        var result = UpdatePerformer.ApplyUpdateProcess(0, env.AppDir, env.SourceDir,
            launchApp: (_, _) => throw new InvalidOperationException(),
            notify: (text, _, _) => message = text,
            operations: new UpdateFileOperations
            {
                RetryCount = 0,
                OnBeforeStep = (step, index) =>
                {
                    if ((step == "copy" && index == 1) || (step == "restore" && index == 0)) throw new IOException();
                },
            });

        result.Should().Be(UpdateApplyResult.RestoreFailed);
        string backup = Directory.GetDirectories(env.AppDir, "_update_backup_*").Single();
        File.ReadAllText(Path.Combine(backup, "app.exe")).Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        message.Should().Contain(backup).And.NotContain("削除");
        message.Should().Contain(env.AppDir);
        message.Should().Contain("上書きコピー");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 新規ファイルの削除に失敗しても案内に沿って元の構成に戻せる(bool restoreFailed)
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("README.md", "旧");
        env.WriteApp("launcher.cfg", "設定");
        env.WriteApp("launcher.memo.cfg", "本文");
        env.WriteNew("LICENSE", "追加");
        env.WriteNew("README.md", "新");
        string message = "";
        var result = UpdatePerformer.ApplyUpdateProcess(0, env.AppDir, env.SourceDir,
            launchApp: (_, _) => throw new InvalidOperationException(),
            notify: (text, _, _) => message = text,
            operations: new UpdateFileOperations
            {
                RetryCount = 0,
                OnBeforeStep = (step, index) =>
                {
                    if ((step == "copy" && index == 1) || (step == "delete_added" && index == 0)
                        || (restoreFailed && step == "restore" && index == 1)) throw new IOException();
                },
            });

        result.Should().Be(UpdateApplyResult.RestoreFailed);
        message.Should().Contain(env.AppPath("LICENSE")).And.Contain("削除");
        File.Delete(env.AppPath("LICENSE"));
        if (restoreFailed)
        {
            string backup = Directory.GetDirectories(env.AppDir, "_update_backup_*").Single();
            message.Should().Contain(backup).And.Contain("上書きコピー");
            File.Copy(Path.Combine(backup, "README.md"), env.AppPath("README.md"), true);
        }
        else message.Should().NotContain("上書きコピー");
        Directory.GetFiles(env.AppDir).Select(Path.GetFileName).Should()
            .BeEquivalentTo("README.md", "launcher.cfg", "launcher.memo.cfg");
        env.ReadApp("README.md").Should().Be("旧");
        env.ReadApp("launcher.cfg").Should().Be("設定");
        env.ReadApp("launcher.memo.cfg").Should().Be("本文");
    }

    [UpdateEnumerationFact]
    public void 自己更新_処理境界で更新後のファイルがすべてそろった状態か復旧可能な状態を保つ()
    {
        string[] paths = ["app.exe", @"sub\lib.dll"];
        foreach (bool reverse in new[] { false, true })
        {
            List<string> order = reverse ? [paths[1], paths[0]] : [.. paths];
            for (int oldMask = 0; oldMask < 4; oldMask++)
            {
                bool HadOld(int index) => (oldMask & (1 << index)) != 0;

                Check([], UpdateApplyResult.Succeeded);
                for (int failed = 0; failed < order.Count; failed++)
                {
                    if (HadOld(failed))
                    {
                        CheckRestoreMasks($"backup:{failed}", oldMask & ((1 << failed) - 1), 0);
                    }
                    CheckRestoreMasks($"copy:{failed}", oldMask, ~oldMask & ((1 << failed) - 1));
                }

                void CheckRestoreMasks(string initialFailure, int backupMask, int addedMask)
                {
                    for (int restoreMask = 0; restoreMask < 4; restoreMask++)
                    {
                        if ((restoreMask & ~(backupMask | addedMask)) != 0) continue;
                        List<string> failures = [initialFailure];
                        for (int index = 0; index < order.Count; index++)
                        {
                            if ((restoreMask & (1 << index)) == 0) continue;
                            failures.Add(HadOld(index) ? $"restore:{index}" : $"delete_added:{index}");
                        }
                        Check(failures, restoreMask == 0 ? UpdateApplyResult.Restored : UpdateApplyResult.RestoreFailed);
                    }
                }

                void Check(List<string> failures, UpdateApplyResult expected)
                {
                    const string settings = "launcher.cfg";
                    const string memo = "launcher.memo.cfg";
                    var scenario = $"order={string.Join(',', order)}, old={oldMask}, failures={string.Join(',', failures)}";
                    int? checkpoint = null;
                    int checkpointCount;
                    int stopsReached = 0;
                    do
                    {
                        using var env = new UpdateEnvironment();
                        env.WriteApp(settings, "settings");
                        env.WriteApp(memo, "memo");
                        for (int index = 0; index < order.Count; index++)
                        {
                            if (HadOld(index)) env.WriteApp(order[index], $"old-{index}");
                            env.WriteNew(order[index], $"new-{index}");
                        }

                        var (result, interrupted, count) = env.RunWithCheckpoint(order, failures, checkpoint);
                        checkpointCount = count;
                        if (checkpoint is null || !interrupted) result.Should().Be(expected, scenario);
                        else stopsReached++;
                        checkpoint = (checkpoint ?? -1) + 1;

                        var reason = $"{scenario}, boundary={checkpoint - 1}, interrupted={interrupted}, result={result}";
                        env.ReadApp(settings).Should().Be("settings", reason);
                        env.ReadApp(memo).Should().Be("memo", reason);
                        string?[] installed = order.Select(path => ReadIfPresent(env.AppPath(path))).ToArray();
                        bool completeNew = installed.Select((content, i) => content == $"new-{i}").All(match => match);
                        bool completeOld = installed.Select((content, i) => content == (HadOld(i) ? $"old-{i}" : null)).All(match => match);

                        if (!interrupted && result == UpdateApplyResult.Succeeded)
                        {
                            completeNew.Should().BeTrue(reason);
                        }
                        else if (!interrupted && result == UpdateApplyResult.Restored)
                        {
                            completeOld.Should().BeTrue(reason);
                        }
                        else if (!completeNew || result == UpdateApplyResult.RestoreFailed)
                        {
                            for (int index = 0; index < order.Count; index++)
                            {
                                if (!HadOld(index)) continue;
                                var backup = ReadIfPresent(Path.Combine(env.BackupDir, order[index]));
                                (installed[index] == $"old-{index}" || backup == $"old-{index}").Should().BeTrue(reason);
                            }
                        }
                    }
                    while (checkpoint < checkpointCount);
                    stopsReached.Should().BePositive(scenario);
                }
            }
        }
    }

    static string CopyLauncherAppHost(string destDir)
    {
        string exeName = (typeof(UpdatePerformer).Assembly.GetName().Name ?? "らんちゃ") + ".exe";
        string launcherDir = AppContext.BaseDirectory;
        foreach (string file in Directory.GetFiles(launcherDir))
        {
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        }
        File.Exists(Path.Combine(destDir, exeName)).Should().BeTrue("apphost実行ファイルがテスト出力に存在する");
        return exeName;
    }

    static void WriteHeadlessConfig(string appDir)
    {
        string baseName = Path.Combine(appDir, "らんちゃ");
        var config = new Config
        {
            TrayIcon = false,
            HotKey = "",
            HideFirst = true,
            ReplaceEnv = [],
        };
        config.Save(_ => { }, baseName);
    }

    static void KillProcessesByPath(string fullExePath)
    {
        string targetName = Path.GetFileNameWithoutExtension(fullExePath);
        foreach (var proc in Process.GetProcessesByName(targetName))
        {
            try
            {
                if (string.Equals(proc.MainModule?.FileName, fullExePath, StringComparison.OrdinalIgnoreCase))
                {
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(5000);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            catch (NotSupportedException) { }
            finally
            {
                proc.Dispose();
            }
        }
    }

    static Task CloseMessageBoxLoopAsync(int targetPid, string title, CancellationToken token) => Task.Run(() =>
    {
        while (!token.IsCancellationRequested)
        {
            nint hwnd = FindWindow("#32770", title);
            if (hwnd != 0)
            {
                _ = GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == (uint)targetPid)
                {
                    PostMessage(hwnd, 0x0010, 0, 0);
                }
            }
            Thread.Sleep(50);
        }
    }, token);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint FindWindow(string? className, string? windowName);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    static byte[] CreateZip(params (string Name, string Content)[] files)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(content);
            }
        }
        return stream.ToArray();
    }

    static async Task ServeAsync(TcpListener server, byte[] body)
    {
        using var client = await server.AcceptTcpClientAsync();
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync())) { }
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));
        await stream.WriteAsync(body);
    }

    private sealed class UpdateEnumerationFactAttribute : FactAttribute
    {
        public UpdateEnumerationFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("LC_CHECK_UPDATE_BOUNDARIES") != "1")
            {
                Skip = "LC_CHECK_UPDATE_BOUNDARIES=1";
            }
        }
    }

    private sealed class SimulatedInterruptException : Exception;

    private static string? ReadIfPresent(string path)
    {
        try { return File.ReadAllText(path); }
        catch (IOException) { return null; }
    }

    private sealed class UpdateEnvironment : IDisposable
    {
        public UpdateEnvironment()
        {
            Root = Path.Combine(Path.GetTempPath(),
                "らんちゃ 100% & (test)〜😀_한글_é_" + Guid.NewGuid().ToString("N")[..8]);
            AppDir = Path.Combine(Root, "アプリ");
            SourceDir = Path.Combine(Root, "launcher_update_23abcd45");
            BackupDir = Path.Combine(AppDir, "_update_backup_test");
            Directory.CreateDirectory(AppDir);
            Directory.CreateDirectory(SourceDir);
        }

        public string Root { get; }

        public string AppDir { get; }

        public string SourceDir { get; }

        public string BackupDir { get; }

        public string AppPath(string relative) => Path.Combine(AppDir, relative);

        public void WriteApp(string relative, string content) => Write(AppPath(relative), content);

        public void WriteNew(string relative, string content) => Write(Path.Combine(SourceDir, relative), content);

        public string ReadApp(string relative) => File.ReadAllText(AppPath(relative));

        public UpdateApplyResult Run(List<string> files, IReadOnlyCollection<string> failSteps) =>
            RunWithCheckpoint(files, failSteps, null).Result;

        public (UpdateApplyResult Result, bool Interrupted, int CheckpointCount) RunWithCheckpoint(
            List<string> files, IReadOnlyCollection<string> failSteps, int? checkpoint)
        {
            var failures = new HashSet<string>(failSteps, StringComparer.Ordinal);
            int stepCounter = 0;
            string currentStep = "";

            var ops = new UpdateFileOperations
            {
                RetryCount = 0,
                RetryDelay = TimeSpan.Zero,
                OnBeforeStep = (step, index) =>
                {
                    if (checkpoint is int stop && stepCounter == stop)
                    {
                        throw new SimulatedInterruptException();
                    }
                    stepCounter++;
                    currentStep = $"{step}:{index}";
                },
                CreateDirectory = path =>
                {
                    if (currentStep.StartsWith("mkdir_backup:", StringComparison.Ordinal) && failures.Contains(currentStep))
                    {
                        currentStep = "";
                        throw new IOException("injected mkdir failure");
                    }
                    Directory.CreateDirectory(path);
                },
                MoveFile = (src, dst) =>
                {
                    if ((currentStep.StartsWith("backup:", StringComparison.Ordinal)
                            || currentStep.StartsWith("restore:", StringComparison.Ordinal))
                        && failures.Contains(currentStep))
                    {
                        currentStep = "";
                        throw new IOException("injected move failure");
                    }
                    File.Move(src, dst, overwrite: true);
                },
                CopyFile = (src, dst) =>
                {
                    if (currentStep.StartsWith("copy:", StringComparison.Ordinal) && failures.Contains(currentStep))
                    {
                        currentStep = "";
                        throw new IOException("injected copy failure");
                    }
                    File.Copy(src, dst, overwrite: true);
                },
                DeleteFile = path =>
                {
                    if (currentStep.StartsWith("delete_added:", StringComparison.Ordinal) && failures.Contains(currentStep))
                    {
                        currentStep = "";
                        throw new IOException("injected delete failure");
                    }
                    File.Delete(path);
                },
            };

            try
            {
                var (result, _) = UpdatePerformer.ApplyFiles(SourceDir, AppDir, BackupDir, files, ops);
                return (result, false, stepCounter);
            }
            catch (SimulatedInterruptException)
            {
                return (UpdateApplyResult.RestoreFailed, true, stepCounter);
            }
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        private static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }
}
