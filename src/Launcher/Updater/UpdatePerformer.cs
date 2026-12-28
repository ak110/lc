using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using Launcher.Infrastructure;

namespace Launcher.Updater;

public enum UpdateApplyResult
{
    Succeeded,
    Restored,
    RestoreFailed,
}

public sealed class UpdateFileOperations
{
    public Action<string, int>? OnBeforeStep { get; init; }

    public Action<string>? CreateDirectory { get; init; }

    public Action<string, string>? MoveFile { get; init; }

    public Action<string, string>? CopyFile { get; init; }

    public Action<string>? DeleteFile { get; init; }

    public int RetryCount { get; init; } = 5;

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(100);
}

public static class UpdatePerformer
{
    // 公開済みの旧版がこの引数名と順序（--apply-update <PID> <配置先>）で新しい実行ファイルを起動するため変更不可。 pyfltr: allow-comment
    public const string ApplyUpdateArg = "--apply-update";
    public const string CleanupUpdateArg = "--cleanup-update=";
    const int TempUpdateIdLength = 8;
    const string OwnershipExtension = ".lc-update";
    const string TempUpdatePrefix = "launcher_update_";

    static readonly TimeSpan DownloadIdleTimeout = TimeSpan.FromSeconds(60);

    public static async Task<int> PerformUpdateAsync(GitHubRelease release, IProgress<string>? progress = null,
        string? appExecutable = null, int? processId = null, string? tempRoot = null)
    {
        if (string.IsNullOrEmpty(release.DownloadUrl))
        {
            throw new InvalidOperationException("ダウンロード URL が見つからない");
        }

        appExecutable ??= Application.ExecutablePath;
        string appDir = Path.GetDirectoryName(appExecutable)!;
        string exeName = Path.GetFileName(appExecutable);
        string updateId = Guid.NewGuid().ToString("N")[..TempUpdateIdLength];
        string tempDir = Path.Combine(tempRoot ?? Path.GetTempPath(), TempUpdatePrefix + updateId);
        string zipPath = tempDir + ".zip";
        string marker = tempDir + OwnershipExtension;
        if (Directory.Exists(tempDir) || File.Exists(zipPath))
        {
            throw new IOException("更新の一時保存先が既に使われています。");
        }
        using var ownership = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);

        try
        {
            ownership.Write("Launcher.Update"u8);
            ownership.Flush();
            progress?.Report("ダウンロード中...");
            using var request = SharedHttpClient.CreateUpdateRequest(release.DownloadUrl);
            await HttpFileDownloader.DownloadAsync(SharedHttpClient.Instance, request, zipPath, DownloadIdleTimeout)
                .ConfigureAwait(false);

            progress?.Report("展開中...");
            ZipFile.ExtractToDirectory(zipPath, tempDir);

            string newExecutable = Path.Combine(tempDir, exeName);
            if (!File.Exists(newExecutable))
            {
                throw new FileNotFoundException("更新パッケージに実行ファイルが見つかりません。", exeName);
            }

            progress?.Report("更新を適用しています...");
            var psi = BuildApplyStartInfo(newExecutable, processId ?? Environment.ProcessId, appDir);
            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("更新プロセスの起動に失敗しました。");
            return process.Id;
        }
        catch
        {
            DeleteTempFiles(tempDir);
            throw;
        }
    }

    public static ProcessStartInfo BuildApplyStartInfo(string newExecutable, int parentPid, string appDir)
    {
        var psi = new ProcessStartInfo(newExecutable)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(newExecutable) ?? "",
        };
        psi.ArgumentList.Add(ApplyUpdateArg);
        psi.ArgumentList.Add(parentPid.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(appDir);
        return psi;
    }

    public static bool TryHandleCommandLine(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length < 1 || !string.Equals(args[0], ApplyUpdateArg, StringComparison.Ordinal))
        {
            return false;
        }
        if (args.Length < 3 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parentPid))
        {
            exitCode = 1;
            return true;
        }

        string appDir = args[2];
        var result = ApplyUpdateProcess(parentPid, appDir);
        exitCode = result == UpdateApplyResult.RestoreFailed ? 1 : 0;
        return true;
    }

    public static void StartCleanupTemp(string tempDir)
    {
        _ = Task.Run(() => CleanupTemp(tempDir));
    }

    public static void CleanupTemp(string tempDir, string? tempRoot = null, string? currentProcessDir = null)
    {
        if (ContainsCurrentProcess(tempDir, currentProcessDir)) return;
        for (int i = 0; i < 10; i++)
        {
            using (var ownership = OpenUpdateMarker(tempDir, tempRoot ?? Path.GetTempPath()))
            {
                if (ownership is null || DeleteTempFiles(tempDir)) return;
            }
            Thread.Sleep(200);
        }
    }

    public static void StartCleanupStaleTempUpdates(string? tempRoot = null, string? currentProcessDir = null)
    {
        _ = Task.Run(() => CleanupStaleTempUpdates(tempRoot, currentProcessDir));
    }

    public static void CleanupStaleTempUpdates(string? tempRoot = null, string? currentProcessDir = null)
    {
        string root = tempRoot ?? Path.GetTempPath();
        if (!Directory.Exists(root)) return;

        try
        {
            foreach (string marker in Directory.GetFiles(root, TempUpdatePrefix + "*" + OwnershipExtension))
            {
                string dir = marker[..^OwnershipExtension.Length];
                CleanupTemp(dir, root, currentProcessDir);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static FileStream? OpenUpdateMarker(string path, string root)
    {
        string name = Path.GetFileName(path);
        if (name.Length != TempUpdatePrefix.Length + TempUpdateIdLength
            || !name.StartsWith(TempUpdatePrefix, StringComparison.Ordinal)
            || !name[TempUpdatePrefix.Length..].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f')
            || !string.Equals(path, Path.Combine(root, name), StringComparison.OrdinalIgnoreCase)) return null;

        FileStream? marker = null;
        try
        {
            marker = new FileStream(path + OwnershipExtension, FileMode.Open, FileAccess.Read, FileShare.Delete);
            ReadOnlySpan<byte> expected = "Launcher.Update"u8;
            if (marker.Length == expected.Length)
            {
                Span<byte> actual = stackalloc byte[expected.Length];
                marker.ReadExactly(actual);
                if (actual.SequenceEqual(expected)) return marker;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        marker?.Dispose();
        return null;
    }

    static bool DeleteTempFiles(string dir)
    {
        // 親が印を閉じてから更新プロセスが開き直すまでの間も、実行中の展開先を丸ごと残す。 pyfltr: allow-comment
        try
        {
            if (Directory.Exists(dir))
            {
                foreach (string exe in Directory.GetFiles(dir, "*.exe"))
                {
                    using var file = File.Open(exe, FileMode.Open, FileAccess.Write, FileShare.None);
                }
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }

        TryDeleteFile(dir + ".zip");
        TryDeleteDirectory(dir);
        if (Directory.Exists(dir) || File.Exists(dir + ".zip")) return false;
        TryDeleteFile(dir + OwnershipExtension);
        return true;
    }

    static bool ContainsCurrentProcess(string dir, string? currentProcessDir)
    {
        string? current = NormalizeDirectoryPath(currentProcessDir ?? AppContext.BaseDirectory);
        string? candidate = NormalizeDirectoryPath(dir);
        return current is null || candidate is null
            || current.Equals(candidate, StringComparison.OrdinalIgnoreCase)
            || current.StartsWith(candidate + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static UpdateApplyResult ApplyUpdateProcess(
        int parentPid,
        string appDir,
        string? sourceDir = null,
        string? appExecutableName = null,
        Func<string, string[], bool>? launchApp = null,
        Action<string, string, MessageBoxIcon>? notify = null,
        UpdateFileOperations? operations = null,
        string? tempRoot = null)
    {
        WaitForProcessExit(parentPid);

        sourceDir ??= AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        appExecutableName ??= ResolveDefaultExecutableName();
        string updateId = Guid.NewGuid().ToString("N")[..8];
        string backupDir = Path.Combine(appDir, "_update_backup_" + updateId);

        launchApp ??= DefaultLaunchApp;
        notify ??= (message, title, icon) => MessageBox.Show(message, title, MessageBoxButtons.OK, icon);

        var recovery = new ManualRecovery();
        UpdateApplyResult result;
        using (var ownership = OpenUpdateMarker(sourceDir, tempRoot ?? Path.GetTempPath()))
        {
            result = ApplyFiles(sourceDir, appDir, backupDir, GetRelativeFiles(sourceDir), operations, recovery);
            if (ownership is not null) TryDeleteFile(sourceDir + ".zip");
        }
        string appExecutable = Path.Combine(appDir, appExecutableName);

        switch (result)
        {
            case UpdateApplyResult.Succeeded:
                TryDeleteDirectory(backupDir);
                if (!launchApp(appExecutable, [CleanupUpdateArg + sourceDir]))
                {
                    notify(BuildUpdatedLaunchFailedMessage(), "らんちゃの更新", MessageBoxIcon.Warning);
                }
                break;

            case UpdateApplyResult.Restored:
                TryDeleteDirectory(backupDir);
                bool relaunched = launchApp(appExecutable, []);
                notify(
                    relaunched ? BuildRestoredMessage() : BuildRestoredLaunchFailedMessage(),
                    "らんちゃの更新",
                    MessageBoxIcon.Warning);
                break;

            case UpdateApplyResult.RestoreFailed:
                notify(recovery.Message(appDir, backupDir), "らんちゃの更新", MessageBoxIcon.Error);
                break;
        }

        return result;
    }

    public static UpdateApplyResult ApplyFiles(
        string sourceDir,
        string appDir,
        string backupDir,
        IReadOnlyList<string> files,
        UpdateFileOperations? operations = null) =>
        ApplyFiles(sourceDir, appDir, backupDir, files, operations, new ManualRecovery());

    static UpdateApplyResult ApplyFiles(string sourceDir, string appDir, string backupDir,
        IReadOnlyList<string> files, UpdateFileOperations? operations, ManualRecovery recovery)
    {
        operations ??= new UpdateFileOperations();
        var createDirectory = operations.CreateDirectory ?? (path => Directory.CreateDirectory(path));
        var moveFile = operations.MoveFile ?? ((src, dst) => File.Move(src, dst, overwrite: true));
        var copyFile = operations.CopyFile ?? ((src, dst) => File.Copy(src, dst, overwrite: true));
        var deleteFile = operations.DeleteFile ?? File.Delete;

        bool copyStarted = false;

        try
        {
            operations.OnBeforeStep?.Invoke("mkdir_backup", 0);
            ExecuteWithRetry(() => createDirectory(backupDir), operations);

            for (int i = 0; i < files.Count; i++)
            {
                string target = Path.Combine(appDir, files[i]);
                if (!File.Exists(target)) continue;

                string backup = Path.Combine(backupDir, files[i]);
                if (Path.GetDirectoryName(backup) is { Length: > 0 } backupParent)
                {
                    operations.OnBeforeStep?.Invoke("mkdir_backup_parent", i);
                    ExecuteWithRetry(() => createDirectory(backupParent), operations);
                }
                operations.OnBeforeStep?.Invoke("backup", i);
                ExecuteWithRetry(() => moveFile(target, backup), operations);
            }

            copyStarted = true;
            for (int i = 0; i < files.Count; i++)
            {
                string source = Path.Combine(sourceDir, files[i]);
                string target = Path.Combine(appDir, files[i]);
                if (Path.GetDirectoryName(target) is { Length: > 0 } targetParent)
                {
                    operations.OnBeforeStep?.Invoke("mkdir_target_parent", i);
                    ExecuteWithRetry(() => createDirectory(targetParent), operations);
                }
                operations.OnBeforeStep?.Invoke("copy", i);
                ExecuteWithRetry(() => copyFile(source, target), operations);
            }

            return UpdateApplyResult.Succeeded;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticLog.Warn("Update.Apply", $"更新の適用に失敗したため復元へ移行: {ex.GetType().Name}",
                "復元結果の画面案内に従う");
        }

        for (int i = files.Count - 1; i >= 0; i--)
        {
            string target = Path.Combine(appDir, files[i]);
            string backup = Path.Combine(backupDir, files[i]);
            if (File.Exists(backup))
            {
                try
                {
                    if (Path.GetDirectoryName(target) is { Length: > 0 } targetParent)
                    {
                        operations.OnBeforeStep?.Invoke("mkdir_restore_parent", i);
                        ExecuteWithRetry(() => createDirectory(targetParent), operations);
                    }
                    operations.OnBeforeStep?.Invoke("restore", i);
                    ExecuteWithRetry(() => moveFile(backup, target), operations);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    DiagnosticLog.Error("Update.Restore", ex, "画面の手動復旧案内に従う");
                    recovery.NeedsCopy = true;
                }
            }
            else if (copyStarted && File.Exists(target))
            {
                try
                {
                    operations.OnBeforeStep?.Invoke("delete_added", i);
                    ExecuteWithRetry(() => deleteFile(target), operations);
                    if (File.Exists(target)) recovery.AddedFiles.Add(target);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    DiagnosticLog.Error("Update.Restore", ex, "画面の手動復旧案内に従う");
                    recovery.AddedFiles.Add(target);
                }
            }
        }

        return recovery.NeedsCopy || recovery.AddedFiles.Count != 0
            ? UpdateApplyResult.RestoreFailed : UpdateApplyResult.Restored;
    }

    public static List<string> GetRelativeFiles(string baseDir)
    {
        List<string> files = [];
        foreach (var fullPath in Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(baseDir, fullPath);
            if (IsRuntimeGeneratedPath(relativePath)) continue;
            files.Add(relativePath);
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    static bool IsRuntimeGeneratedPath(string relativePath)
    {
        if (relativePath.Equals("_update.bat", StringComparison.OrdinalIgnoreCase)) return true;
        int sep = relativePath.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);
        if (sep < 0) return false;
        string topDir = relativePath[..sep];
        return topDir.Equals("logs", StringComparison.OrdinalIgnoreCase)
            || topDir.Equals("favicons", StringComparison.OrdinalIgnoreCase)
            || topDir.StartsWith("_update_backup_", StringComparison.OrdinalIgnoreCase);
    }

    static string? NormalizeDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (PathTooLongException) { return null; }
    }

    public static string BuildUpdatedLaunchFailedMessage() =>
        "らんちゃの更新は完了しましたが、自動起動に失敗しました。\r\n\r\n" +
        "手動でらんちゃを起動してください。";

    public static string BuildRestoredMessage() =>
        "らんちゃの更新に失敗したため、更新前のバージョンに戻して起動しました。\r\n\r\n" +
        "時間をおいて、もう一度更新してください。";

    public static string BuildRestoredLaunchFailedMessage() =>
        "らんちゃの更新に失敗したため、更新前のバージョンに戻しましたが、自動起動に失敗しました。\r\n\r\n" +
        "手動でらんちゃを起動してから、時間をおいてもう一度更新してください。";

    sealed class ManualRecovery
    {
        public bool NeedsCopy { get; set; }
        public List<string> AddedFiles { get; } = [];

        public string Message(string appDir, string backupDir)
        {
            string message = "らんちゃの更新に失敗し、更新前の状態に戻せませんでした。\r\n"
                + "らんちゃが終了していることを確認してから、次の操作を行ってください。\r\n\r\n";
            if (NeedsCopy)
            {
                message += $"次のフォルダーの中身をすべて上書きコピーしてください。\r\nコピー元: {backupDir}\r\nコピー先: {appDir}\r\n\r\n";
            }
            if (AddedFiles.Count != 0)
            {
                message += "今回の更新で追加した次のファイルだけを削除してください。\r\n"
                    + string.Join("\r\n", AddedFiles) + "\r\n\r\n";
            }
            return message + "設定・コマンド・メモなどのファイルは更新の対象外です。";
        }
    }

    static string ResolveDefaultExecutableName()
    {
        string? processFile = Path.GetFileName(Environment.ProcessPath);
        if (!string.IsNullOrEmpty(processFile)
            && !string.Equals(processFile, "dotnet.exe", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(processFile, "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return processFile;
        }
        return (typeof(UpdatePerformer).Assembly.GetName().Name ?? "らんちゃ") + ".exe";
    }

    static void WaitForProcessExit(int pid)
    {
        if (pid <= 0) return;
        try
        {
            using var process = Process.GetProcessById(pid);
            process.WaitForExit();
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
    }

    static bool DefaultLaunchApp(string executable, string[] arguments)
    {
        if (!File.Exists(executable)) return false;
        try
        {
            var psi = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(executable) ?? "",
            };
            foreach (string arg in arguments)
            {
                psi.ArgumentList.Add(arg);
            }
            using var process = Process.Start(psi);
            return process is not null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
        {
            DiagnosticLog.Warn("Update.Launch", $"更新後の起動に失敗: {ex.GetType().Name}",
                "手動でらんちゃを起動し直す");
            return false;
        }
    }

    static void ExecuteWithRetry(Action action, UpdateFileOperations operations)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (attempt < operations.RetryCount
                && ex is IOException or UnauthorizedAccessException)
            {
                if (operations.RetryDelay > TimeSpan.Zero)
                {
                    Thread.Sleep(operations.RetryDelay);
                }
            }
        }
    }

    static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
