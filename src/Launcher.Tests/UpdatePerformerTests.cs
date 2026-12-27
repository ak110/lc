using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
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
            await UpdatePerformer.PerformUpdateAsync(release, appExecutable: env.AppPath("app.cmd"), processId: 4242);
            await serving;

            SpinWait.SpinUntil(() => ReadIfPresent(receivedFile)?.Contains('\n') == true, TimeSpan.FromSeconds(30))
                .Should().BeTrue("新しい実行ファイルが起動して引数と環境変数を受け取る");
            File.ReadAllText(receivedFile).Trim()
                .Should().Be($"{UpdatePerformer.ApplyUpdateArg}|4242|{env.AppDir}|{markerValue}");
        }
        finally
        {
            Environment.SetEnvironmentVariable(markerKey, previous);
            Environment.SetEnvironmentVariable(outputKey, previousOut);
            try { if (File.Exists(receivedFile)) File.Delete(receivedFile); } catch (IOException) { }
        }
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
                },
                notify: (message, _, icon) => notified.Add((message, icon)),
                operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero }));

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

    [Fact]
    public void 公開引数で起動した更新プロセスが入れ替えを開始する()
    {
        using var env = new UpdateEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp("user.cfg", "user-data");

        string launcherDir = AppContext.BaseDirectory;
        string launcherDllName = typeof(UpdatePerformer).Assembly.GetName().Name + ".dll";
        foreach (string file in Directory.GetFiles(launcherDir))
        {
            File.Copy(file, Path.Combine(env.SourceDir, Path.GetFileName(file)), overwrite: true);
        }
        env.WriteNew("marker.txt", "updated-by-real-process");

        var psi = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = env.SourceDir,
        };
        psi.ArgumentList.Add(Path.Combine(env.SourceDir, launcherDllName));
        psi.ArgumentList.Add(UpdatePerformer.ApplyUpdateArg);
        psi.ArgumentList.Add("0");
        psi.ArgumentList.Add(env.AppDir);

        using var process = Process.Start(psi)!;
        process.WaitForExit(30_000).Should().BeTrue();
        process.ExitCode.Should().Be(0);

        env.ReadApp("marker.txt").Should().Be("updated-by-real-process");
        env.ReadApp("user.cfg").Should().Be("user-data");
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
                },
                notify: (message, _, icon) => notified.Add((message, icon)),
                operations: new UpdateFileOperations { RetryCount = 0, RetryDelay = TimeSpan.Zero });

            result.Should().Be(UpdateApplyResult.Restored);
        }

        env.ReadApp("app.exe").Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        env.ReadApp("user.cfg").Should().Be("user-data");
        File.Exists(env.AppPath("added.txt")).Should().BeFalse("更新前に無かったファイルは削除する");
        Directory.GetDirectories(env.AppDir, "_update_backup_*").Should().BeEmpty();
        launchedExe.Should().Be(env.AppPath("app.exe"));
        launchedArgs.Should().BeEmpty("旧版へ未知の掃除引数を渡して登録画面を開かせない");
        notified.Should().ContainSingle();
        notified[0].Icon.Should().Be(MessageBoxIcon.Warning);
        notified[0].Message.Should().Be(UpdatePerformer.BuildRestoredMessage());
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

        var result = env.Run(["app.exe", @"sub\lib.dll"], ["copy:1", "restore:0"]);

        result.Should().Be(UpdateApplyResult.RestoreFailed);
        File.ReadAllText(Path.Combine(env.BackupDir, "app.exe")).Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");

        var message = UpdatePerformer.BuildRestoreFailedMessage(env.AppDir, env.BackupDir);
        message.Should().Contain(env.BackupDir);
        message.Should().Contain(env.AppDir);
        message.Should().Contain("上書きコピー");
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
            SourceDir = Path.Combine(Root, "update");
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
                var result = UpdatePerformer.ApplyFiles(SourceDir, AppDir, BackupDir, files, ops);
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
