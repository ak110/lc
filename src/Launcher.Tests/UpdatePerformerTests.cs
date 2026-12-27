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
    public async Task 配信されたZIPを動作中のアプリが終わってから適用し新しいアプリを起動する()
    {
        using var env = new BatchEnvironment();
        env.WriteApp("app.cmd", StartScript("old"));
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteApp("user.cfg", "user-data");
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var serving = ServeAsync(server, CreateZip(("app.cmd", StartScript("new")), ("sub/lib.dll", "new-lib")));
        // 更新前から動いているアプリの代わりに、入力を待つプロセスを使う。 pyfltr: allow-comment
        using var running = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c pause")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        })!;
        try
        {
            var release = new GitHubRelease { DownloadUrl = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/update.zip" };
            await UpdatePerformer.PerformUpdateAsync(release, appExecutable: env.AppPath("app.cmd"), processId: running.Id);
            await serving;
            // timeoutは、アプリがまだ動いていると判定した後にだけバッチが起動する。 pyfltr: allow-comment
            SpinWait.SpinUntil(() => CountWaiting() > 0, TimeSpan.FromSeconds(30)).Should().BeTrue("バッチがアプリの終了を待つ");
            env.ReadApp(@"sub\lib.dll").Should().Be("old-lib", "動作中のアプリのファイルは置き換えない");
        }
        finally
        {
            running.Kill(entireProcessTree: true);
        }

        string started = env.AppPath("started.txt");
        SpinWait.SpinUntil(() => ReadIfPresent(started)?.EndsWith('\n') == true, TimeSpan.FromSeconds(30)).Should().BeTrue("更新後にアプリを起動する");
        File.ReadAllText(started).Trim().Should().Be("new");
        env.ReadApp(@"sub\lib.dll").Should().Be("new-lib");
        env.ReadApp("user.cfg").Should().Be("user-data");
        SpinWait.SpinUntil(() => Directory.GetDirectories(env.AppDir, "_update_backup_*").Length == 0, TimeSpan.FromSeconds(30))
            .Should().BeTrue("退避したファイルを残さない");
    }

    [Theory]
    [InlineData(false, "new")]
    [InlineData(true, "old")]
    public void 更新と復旧で起動するアプリに更新前の環境を渡す(bool restore, string version)
    {
        using var env = new BatchEnvironment();
        var options = new UpdateBatchOptions { FailSteps = restore ? ["copy:1"] : [] };
        var (script, psi) = UpdatePerformer.GenerateBatchScript(BatchEnvironment.FinishedProcessId(),
            env.AppDir, env.TempDir, env.AppPath("app.cmd"), env.BatchPath, ["app.cmd", "lib.dll"], options);
        string probe = "";
        foreach (string key in psi.Environment.Keys.Where(k => k.StartsWith("LC_", StringComparison.OrdinalIgnoreCase)))
        {
            string? original = Environment.GetEnvironmentVariable(key);
            if (original is null)
                probe += $"@if defined {key} (>\"%~dp0started.txt\" echo leaked& exit)\r\n";
            else
                psi.Environment[key].Should().Be(original);
        }
        env.WriteApp("app.cmd", probe + StartScript("old"));
        env.WriteNew("app.cmd", probe + StartScript("new"));
        env.WriteNew("lib.dll", "new-lib");
        string[] lines = script.Split("\r\n");
        env.Execute(string.Join("\r\n", lines.Where(line => !line.StartsWith("powershell ", StringComparison.Ordinal))), psi);

        string started = env.AppPath("started.txt");
        SpinWait.SpinUntil(() => ReadIfPresent(started)?.EndsWith('\n') == true, TimeSpan.FromSeconds(30)).Should().BeTrue();
        env.ReadApp("started.txt").Trim().Should().Be(version);
    }

    static string StartScript(string version) => $"@>\"%~dp0started.txt\" echo {version}& exit\r\n";

    static int CountWaiting()
    {
        var processes = Process.GetProcessesByName("timeout");
        foreach (var process in processes) process.Dispose();
        return processes.Length;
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

    [Fact]
    public void 更新バッチ_正常更新で配布ファイルだけを置換して退避物を残さない()
    {
        using var env = new BatchEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteApp("user.cfg", "user-data");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");
        env.WriteNew("added.txt", "new-added");
        File.WriteAllText(env.TempDir + ".zip", "downloaded");

        env.Run(["app.exe", @"sub\lib.dll", "added.txt"], []).Should().Be("success");

        env.ReadApp("app.exe").Should().Be("new-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("new-lib");
        env.ReadApp("added.txt").Should().Be("new-added");
        env.ReadApp("user.cfg").Should().Be("user-data");
        Directory.Exists(env.BackupDir).Should().BeFalse();
        Directory.Exists(env.TempDir).Should().BeFalse();
        File.Exists(env.TempDir + ".zip").Should().BeFalse();
        File.Exists(env.BatchPath).Should().BeFalse();
    }

    [Fact]
    public void 更新バッチ_コピー失敗で更新前の状態へ戻す()
    {
        using var env = new BatchEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteApp("user.cfg", "user-data");
        env.WriteNew("added.txt", "new-added");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");

        env.Run(["added.txt", "app.exe", @"sub\lib.dll"], ["copy:2"]).Should().Be("restored");

        env.ReadApp("app.exe").Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        env.ReadApp("user.cfg").Should().Be("user-data");
        File.Exists(env.AppPath("added.txt")).Should().BeFalse("更新前に無かったファイルは削除する");
        Directory.Exists(env.BackupDir).Should().BeFalse();
    }

    [Fact]
    public void 更新バッチ_退避失敗でコピーせず元へ戻す()
    {
        using var env = new BatchEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");
        env.WriteNew("added.txt", "new-added");

        env.Run(["app.exe", @"sub\lib.dll", "added.txt"], ["backup:1"]).Should().Be("restored");

        env.ReadApp("app.exe").Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");
        File.Exists(env.AppPath("added.txt")).Should().BeFalse("コピーへ進まない");
        Directory.Exists(env.BackupDir).Should().BeFalse();
    }

    [Fact]
    public void 更新バッチ_復旧失敗で退避物を残し手動復旧を案内する()
    {
        using var env = new BatchEnvironment();
        env.WriteApp("app.exe", "old-app");
        env.WriteApp(@"sub\lib.dll", "old-lib");
        env.WriteNew("app.exe", "new-app");
        env.WriteNew(@"sub\lib.dll", "new-lib");

        env.Run(["app.exe", @"sub\lib.dll"], ["copy:1", "restore:0"]).Should().Be("restore_failed");

        File.ReadAllText(Path.Combine(env.BackupDir, "app.exe")).Should().Be("old-app");
        env.ReadApp(@"sub\lib.dll").Should().Be("old-lib");

        var message = UpdatePerformer.BuildRestoreFailedMessage(env.AppDir, env.BackupDir);
        message.Should().Contain(env.BackupDir);
        message.Should().Contain(env.AppDir);
        message.Should().Contain("上書きコピー");
    }

    [UpdateEnumerationFact]
    public void 更新バッチ_処理境界で更新後のファイルがすべてそろった状態か復旧可能な状態を保つ()
    {
        string[] paths = ["app.exe", @"sub\lib.dll"];
        foreach (bool reverse in new[] { false, true })
        {
            List<string> order = reverse ? [paths[1], paths[0]] : [.. paths];
            for (int oldMask = 0; oldMask < 4; oldMask++)
            {
                bool HadOld(int index) => (oldMask & (1 << index)) != 0;

                Check([], [], "success");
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
                        List<string> blockedDeletions = [];
                        for (int index = 0; index < order.Count; index++)
                        {
                            if ((restoreMask & (1 << index)) == 0) continue;
                            if (HadOld(index)) failures.Add($"restore:{index}");
                            else blockedDeletions.Add(order[index]);
                        }
                        Check(failures, blockedDeletions, restoreMask == 0 ? "restored" : "restore_failed");
                    }
                }

                void Check(List<string> failures, List<string> blockedDeletions, string expected)
                {
                    const string settings = "launcher.cfg";
                    const string memo = "launcher.memo.cfg";
                    var scenario = $"order={string.Join(',', order)}, old={oldMask}, failures={string.Join(',', failures)}, delete={string.Join(',', blockedDeletions)}";
                    int? checkpoint = null;
                    int checkpointCount;
                    int stopsReached = 0;
                    do
                    {
                        using var env = new BatchEnvironment();
                        env.WriteApp(settings, "settings");
                        env.WriteApp(memo, "memo");
                        for (int index = 0; index < order.Count; index++)
                        {
                            if (HadOld(index)) env.WriteApp(order[index], $"old-{index}");
                            env.WriteNew(order[index], $"new-{index}");
                        }

                        var (result, count) = env.RunWithCheckpoint(order, failures, checkpoint, blockedDeletions);
                        checkpointCount = count;
                        if (checkpoint is null || result != "interrupted") result.Should().Be(expected, scenario);
                        else stopsReached++;
                        checkpoint = (checkpoint ?? -1) + 1;

                        var reason = $"{scenario}, boundary={checkpoint - 1}, result={result}";
                        env.ReadApp(settings).Should().Be("settings", reason);
                        env.ReadApp(memo).Should().Be("memo", reason);
                        string?[] installed = order.Select(path => ReadIfPresent(env.AppPath(path))).ToArray();
                        bool completeNew = installed.Select((content, i) => content == $"new-{i}").All(match => match);
                        bool completeOld = installed.Select((content, i) => content == (HadOld(i) ? $"old-{i}" : null)).All(match => match);

                        if (result == "success")
                        {
                            completeNew.Should().BeTrue(reason);
                        }
                        else if (result == "restored")
                        {
                            completeOld.Should().BeTrue(reason);
                        }
                        else if (!completeNew || result == "restore_failed")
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

    private static string? ReadIfPresent(string path)
    {
        try { return File.ReadAllText(path); }
        catch (IOException) { return null; }
    }

    private sealed class BatchEnvironment : IDisposable
    {
        private readonly string _root;

        public BatchEnvironment()
        {
            _root = Path.Combine(Path.GetTempPath(),
                "らんちゃ 100%〜😀_한글_é_" + Guid.NewGuid().ToString("N")[..8]);
            AppDir = Path.Combine(_root, "アプリ");
            TempDir = Path.Combine(_root, "update");
            BatchPath = Path.Combine(_root, "_launcher_update_test.bat");
            Directory.CreateDirectory(AppDir);
            Directory.CreateDirectory(TempDir);
        }

        public string AppDir { get; }

        public string TempDir { get; }

        public string BatchPath { get; }

        public string BackupDir => UpdatePerformer.GetBackupDir(AppDir, BatchPath);

        public string AppPath(string relative) => Path.Combine(AppDir, relative);

        public void WriteApp(string relative, string content) => Write(AppPath(relative), content);

        public void WriteNew(string relative, string content) => Write(Path.Combine(TempDir, relative), content);

        public string ReadApp(string relative) => File.ReadAllText(AppPath(relative));

        public string Run(List<string> files, IReadOnlyCollection<string> failSteps) =>
            RunWithCheckpoint(files, failSteps, null).Result;

        public (string Result, int CheckpointCount) RunWithCheckpoint(
            List<string> files, IReadOnlyCollection<string> failSteps, int? checkpoint,
            IReadOnlyCollection<string>? blockedDeletions = null)
        {
            string resultPath = Path.Combine(_root, "result.txt");
            var options = new UpdateBatchOptions { ResultFilePath = resultPath, FailSteps = failSteps };
            var (script, psi) = UpdatePerformer.GenerateBatchScript(
                blockedDeletions is null ? FinishedProcessId() : 0, AppDir, TempDir, AppPath("app.exe"), BatchPath, files, options);
            string resultKey = psi.Environment.Single(pair => pair.Value == resultPath).Key;
            string[] lines = script.Split("\r\n", StringSplitOptions.None);
            if (blockedDeletions is not null)
            {
                int wait = Array.IndexOf(lines, ":WAIT_LOOP");
                wait.Should().BeGreaterThanOrEqualTo(0);
                lines[wait] = "goto WAIT_DONE\r\n" + lines[wait];
            }
            int[] boundaries = Enumerable.Range(0, lines.Length).Where(index =>
                lines[index].StartsWith("ver >NUL", StringComparison.Ordinal)
                || lines[index].Contains(" mkdir ", StringComparison.Ordinal)
                || lines[index].Contains(" del /F /Q ", StringComparison.Ordinal)
                || lines[index].StartsWith("del /F /Q ", StringComparison.Ordinal)
                || lines[index].StartsWith("rd /S /Q ", StringComparison.Ordinal)).ToArray();
            foreach (string path in blockedDeletions ?? [])
            {
                string targetKey = psi.Environment.Single(pair => pair.Value == AppPath(path)
                    && pair.Key.EndsWith($"_TARGET_{files.IndexOf(path)}", StringComparison.Ordinal)).Key;
                string target = $"%{targetKey}%";
                string prefix = $"if exist \"{target}\" del /F /Q \"{target}\"";
                int index = Array.FindIndex(lines, line => line.StartsWith(prefix, StringComparison.Ordinal));
                index.Should().BeGreaterThanOrEqualTo(0);
                lines[index] = "rem leave the file in place";
            }
            if (checkpoint is int stop)
            {
                lines[boundaries[stop]] = $">\"%{resultKey}%\" echo interrupted\r\nexit /b 99\r\n" + lines[boundaries[stop]];
            }
            script = string.Join("\r\n", lines);
            Execute(script, psi);
            return (File.ReadAllText(resultPath).Trim(), boundaries.Length);
        }

        public void Execute(string script, ProcessStartInfo psi)
        {
            UpdatePerformer.WriteBatchFile(BatchPath, script);

            psi.CreateNoWindow = true;
            using var process = Process.Start(psi)!;
            if (!process.WaitForExit(60_000))
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
                throw new TimeoutException("更新バッチが時間内に終わらなかった");
            }
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        private static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public static int FinishedProcessId()
        {
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            process.WaitForExit();
            return process.Id;
        }
    }
}
