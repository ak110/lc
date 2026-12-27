using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Launcher.Infrastructure;

namespace Launcher.Updater;

public sealed record UpdateBatchOptions
{
    public string? ResultFilePath { get; init; }

    public IReadOnlyCollection<string> FailSteps { get; init; } = [];
}

internal sealed class AppPathTooLongException() : PathTooLongException("らんちゃのフォルダー内のファイルのパスが長すぎます。");

public static class UpdatePerformer
{
    static readonly TimeSpan DownloadIdleTimeout = TimeSpan.FromSeconds(60);

    public static async Task PerformUpdateAsync(GitHubRelease release, IProgress<string>? progress = null,
        string? appExecutable = null, int? processId = null)
    {
        if (string.IsNullOrEmpty(release.DownloadUrl))
        {
            throw new InvalidOperationException("ダウンロード URL が見つからない");
        }

        appExecutable ??= Application.ExecutablePath;
        string appDir = Path.GetDirectoryName(appExecutable)!;
        string updateId = Guid.NewGuid().ToString("N")[..8];
        string tempDir = Path.Combine(Path.GetTempPath(), "launcher_update_" + updateId);
        string zipPath = tempDir + ".zip";
        // xcopy 等でアプリディレクトリへコピーされないよう、バッチスクリプトは tempDir の外に作成する。
        string batchPath = Path.Combine(Path.GetTempPath(), "_launcher_update_" + updateId + ".bat");

        try
        {
            progress?.Report("ダウンロード中...");
            using var request = SharedHttpClient.CreateUpdateRequest(release.DownloadUrl);
            await HttpFileDownloader.DownloadAsync(SharedHttpClient.Instance, request, zipPath, DownloadIdleTimeout)
                .ConfigureAwait(false);

            progress?.Report("展開中...");
            ZipFile.ExtractToDirectory(zipPath, tempDir);

            var extractedFiles = GetRelativeFiles(tempDir);

            progress?.Report("更新を適用しています...");
            var (batchContent, psi) = GenerateBatchScript(
                processId ?? Environment.ProcessId,
                appDir,
                tempDir,
                appExecutable,
                batchPath,
                extractedFiles
            );
            WriteMessageFiles(batchPath, appDir, GetBackupDir(appDir, batchPath));
            WriteBatchFile(batchPath, batchContent);

            using var process = Process.Start(psi);
        }
        catch
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            foreach (var path in new[] { batchPath, RestoredMessagePath(batchPath), RestoreFailedMessagePath(batchPath) })
            {
                try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            throw;
        }
    }

    private static List<string> GetRelativeFiles(string baseDir)
    {
        List<string> files = [];
        foreach (var fullPath in Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(baseDir, fullPath);
            if (relativePath.Equals("_update.bat", StringComparison.OrdinalIgnoreCase)) continue;
            files.Add(relativePath);
        }
        return files;
    }

    /// <include file="UpdatePerformerDocumentation.xml" path="/documentation/member[@name='WriteBatchFile']/*" /> <!-- pyfltr: allow-comment -->
    public static void WriteBatchFile(string batchPath, string batchContent)
    {
        File.WriteAllText(batchPath, batchContent, Encoding.ASCII);
    }

    public static string GetBackupDir(string appDir, string batchPath)
    {
        string id = Path.GetFileNameWithoutExtension(batchPath).TrimStart('_');
        return Path.Combine(appDir, "_update_backup_" + id);
    }

    public static string RestoredMessagePath(string batchPath) => batchPath + ".restored.txt";

    public static string RestoreFailedMessagePath(string batchPath) => batchPath + ".failed.txt";

    public static string BuildRestoredMessage() =>
        "らんちゃの更新に失敗したため、更新前のバージョンに戻して起動しました。\r\n\r\n" +
        "時間をおいて、もう一度更新してください。";

    public static string BuildRestoreFailedMessage(string appDir, string backupDir) =>
        "らんちゃの更新に失敗し、更新前のバージョンへ戻すこともできませんでした。\r\n\r\n" +
        "更新前のファイルは次のフォルダーに残っています。\r\n" +
        backupDir + "\r\n\r\n" +
        "手動で戻すには、らんちゃが起動していないことを確認してから、" +
        "上のフォルダーの中身をすべて次のフォルダーへ上書きコピーしてください。\r\n" +
        appDir + "\r\n\r\n" +
        "設定・コマンド・メモなどのファイルは更新の対象外のため、変更していません。";

    public static void WriteMessageFiles(string batchPath, string appDir, string backupDir)
    {
        File.WriteAllText(RestoredMessagePath(batchPath), BuildRestoredMessage(), Encoding.UTF8);
        File.WriteAllText(RestoreFailedMessagePath(batchPath), BuildRestoreFailedMessage(appDir, backupDir), Encoding.UTF8);
    }

    /// <include file="UpdatePerformerDocumentation.xml" path="/documentation/member[@name='GenerateBatchScript']/*" /> <!-- pyfltr: allow-comment -->
    public static (string Script, ProcessStartInfo StartInfo) GenerateBatchScript(
        int pid, string appDir, string tempDir, string appExe, string batchPath, List<string> files,
        UpdateBatchOptions? options = null)
    {
        options ??= new UpdateBatchOptions();
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        string prefix = "LC_";
        while (psi.Environment.Keys.Any(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            prefix += "_";
        psi.Environment[prefix + "TITLE"] = "らんちゃの更新";
        string Variable(string name, string path, bool temporary = false)
        {
            if (path.Length >= 260)
                throw temporary
                    ? new PathTooLongException("一時フォルダー内のファイルのパスが長すぎます。")
                    : new AppPathTooLongException();
            psi.Environment[prefix + name] = path;
            return $"%{prefix}{name}%";
        }

        string backupRoot = GetBackupDir(appDir, batchPath);
        string backupDir = Variable("BACKUP", backupRoot);
        string batch = Variable("BATCH", batchPath, temporary: true);
        psi.Arguments = $"/d /v:off /s /c \"\"{batch}\"\"";
        string zipPath = Variable("ZIP", tempDir + ".zip", temporary: true);
        string extracted = Variable("EXTRACTED", tempDir, temporary: true);
        string restored = Variable("RESTORED", RestoredMessagePath(batchPath), temporary: true);
        string failed = Variable("FAILED", RestoreFailedMessagePath(batchPath), temporary: true);
        string executable = Variable("EXE", appExe);
        string Target(int i) => Variable($"TARGET_{i}", Path.Combine(appDir, files[i]));
        string Backup(int i) => Variable($"BACKUP_{i}", Path.Combine(backupRoot, files[i]));
        string Source(int i) => Variable($"SOURCE_{i}", Path.Combine(tempDir, files[i]), temporary: true);
        string Checked(string step, int i, string command) =>
            options.FailSteps.Contains($"{step}:{i}") ? "cmd /c exit 1" : command;

        if (options.ResultFilePath is not null)
            Variable("RESULT", options.ResultFilePath);
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("setlocal");
        sb.AppendLine("set \"COPY_STARTED=\"");
        sb.AppendLine("title Update");
        sb.AppendLine();

        sb.AppendLine(":WAIT_LOOP");
        sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>NUL | find \"{pid}\" >NUL");
        sb.AppendLine("if errorlevel 1 goto WAIT_DONE");
        sb.AppendLine("timeout /t 1 /nobreak >NUL");
        sb.AppendLine("goto WAIT_LOOP");
        sb.AppendLine(":WAIT_DONE");
        sb.AppendLine();

        sb.AppendLine($"if not exist \"{backupDir}\\\" mkdir \"{backupDir}\"");
        sb.AppendLine($"if not exist \"{backupDir}\\\" goto RESTORE");
        for (int i = 0; i < files.Count; i++)
        {
            sb.AppendLine($"if not exist \"{Target(i)}\" goto B{i}_DONE");
            if (Path.GetDirectoryName(files[i]) is { Length: > 0 } parent)
            {
                string backupParent = Variable($"BACKUP_DIR_{i}", Path.Combine(backupRoot, parent));
                sb.AppendLine($"if not exist \"{backupParent}\\\" mkdir \"{backupParent}\"");
            }
            sb.AppendLine("ver >NUL");
            sb.AppendLine(Checked("backup", i, $"move /Y \"{Target(i)}\" \"{Backup(i)}\" >NUL"));
            sb.AppendLine("if errorlevel 1 goto RESTORE");
            sb.AppendLine($":B{i}_DONE");
        }
        sb.AppendLine();

        sb.AppendLine("set \"COPY_STARTED=1\"");
        for (int i = 0; i < files.Count; i++)
        {
            if (Path.GetDirectoryName(files[i]) is { Length: > 0 } parent)
            {
                string targetParent = Variable($"TARGET_DIR_{i}", Path.Combine(appDir, parent));
                sb.AppendLine($"if not exist \"{targetParent}\\\" mkdir \"{targetParent}\"");
            }
            sb.AppendLine("ver >NUL");
            sb.AppendLine(Checked("copy", i, $"copy /Y \"{Source(i)}\" \"{Target(i)}\" >NUL"));
            sb.AppendLine("if errorlevel 1 goto RESTORE");
        }
        sb.AppendLine();

        AppendResult(sb, options, prefix, "success");
        if (options.ResultFilePath is null)
        {
            AppendRestart();
        }
        sb.AppendLine($"rd /S /Q \"{backupDir}\"");
        sb.AppendLine("goto CLEANUP");
        sb.AppendLine();

        sb.AppendLine(":RESTORE");
        sb.AppendLine("set \"RESTORE_FAILED=0\"");
        for (int i = files.Count - 1; i >= 0; i--)
        {
            sb.AppendLine($"if not exist \"{Backup(i)}\" goto R{i}_NEW");
            sb.AppendLine("ver >NUL");
            sb.AppendLine(Checked("restore", i, $"move /Y \"{Backup(i)}\" \"{Target(i)}\" >NUL"));
            sb.AppendLine("if errorlevel 1 set \"RESTORE_FAILED=1\"");
            sb.AppendLine($"goto R{i}_DONE");
            sb.AppendLine($":R{i}_NEW");
            sb.AppendLine($"if not defined COPY_STARTED goto R{i}_DONE");
            sb.AppendLine($"if exist \"{Target(i)}\" del /F /Q \"{Target(i)}\" >NUL 2>&1");
            sb.AppendLine($"if exist \"{Target(i)}\" set \"RESTORE_FAILED=1\"");
            sb.AppendLine($":R{i}_DONE");
        }
        sb.AppendLine("if \"%RESTORE_FAILED%\"==\"1\" goto RESTORE_FAILED");
        AppendResult(sb, options, prefix, "restored");
        if (options.ResultFilePath is null)
        {
            AppendRestart();
            AppendNotify(sb, prefix, "RESTORED", "Warning");
        }
        sb.AppendLine($"rd /S /Q \"{backupDir}\"");
        sb.AppendLine("goto CLEANUP");
        sb.AppendLine();

        sb.AppendLine(":RESTORE_FAILED");
        AppendResult(sb, options, prefix, "restore_failed");
        if (options.ResultFilePath is null)
        {
            AppendNotify(sb, prefix, "FAILED", "Error");
        }
        sb.AppendLine();

        sb.AppendLine(":CLEANUP");
        sb.AppendLine($"if exist \"{zipPath}\" del /F /Q \"{zipPath}\"");
        sb.AppendLine($"rd /S /Q \"{extracted}\"");
        sb.AppendLine($"if exist \"{restored}\" del /F /Q \"{restored}\"");
        sb.AppendLine($"if exist \"{failed}\" del /F /Q \"{failed}\"");
        sb.AppendLine();

        sb.AppendLine($"del /F /Q \"{batch}\"");
        sb.AppendLine("exit");

        return (sb.ToString(), psi);

        void AppendRestart()
        {
            sb.AppendLine("endlocal");
            sb.AppendLine("setlocal");
            foreach (string key in psi.Environment.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal) && key != prefix + "EXE")
                    sb.AppendLine($"set \"{key}=\"");
            }
            // cmdは同じ行の変数を実行前に展開するので、起動先に実行パスの変数を渡さずに済む。 pyfltr: allow-comment
            sb.AppendLine($"set \"{prefix}EXE=\" & start \"\" \"{executable}\"");
            sb.AppendLine("endlocal");
        }
    }

    private static void AppendResult(StringBuilder sb, UpdateBatchOptions options, string prefix, string result)
    {
        if (options.ResultFilePath is not null)
        {
            sb.AppendLine($">\"%{prefix}RESULT%\" echo {result}");
        }
    }

    private static void AppendNotify(StringBuilder sb, string prefix, string variable, string icon)
    {
        sb.AppendLine(
            "powershell -NoProfile -ExecutionPolicy Bypass -Command \"Add-Type -AssemblyName System.Windows.Forms; " +
            $"[void][System.Windows.Forms.MessageBox]::Show((Get-Content -Raw -Encoding UTF8 -LiteralPath $env:{prefix}{variable}), " +
            $"$env:{prefix}TITLE, 'OK', '{icon}')\"");
    }
}
