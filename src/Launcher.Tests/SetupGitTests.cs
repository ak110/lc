using System.Diagnostics;
using System.Text;
using FluentAssertions;
using Xunit;

namespace Launcher.Tests;

public sealed class SetupGitTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("lc_setup_git_test_").FullName;
    readonly string repository;

    public SetupGitTests()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Launcher.sln")))
            directory = directory.Parent;
        repository = directory!.FullName;
        File.WriteAllText(Path.Combine(root, "global.gitconfig"), string.Empty);
        File.WriteAllText(Path.Combine(root, ".pre-commit-config.yaml"), """
            repos:
              - repo: local
                hooks:
                  - id: record
                    name: record
                    entry: git config --local setup-test.hook-ran true
                    language: system
                    pass_filenames: false

            """);
        Run("git", "init", "--quiet");
    }

    [Theory]
    [InlineData("--local")]
    [InlineData("--global")]
    public void フックの登録_hooksPathが設定済みならGitの設定とフックを変えない(string scope)
    {
        Run("git", "config", scope, "core.hooksPath", "existing-hooks");
        string before = Run("git", "config", "--list", "--show-origin");

        Setup().Should().Contain("core.hooksPath");

        Run("git", "config", "--list", "--show-origin").Should().Be(before);
        File.Exists(Path.Combine(root, ".git", "hooks", "pre-commit")).Should().BeFalse();
        Directory.Exists(Path.Combine(root, "existing-hooks")).Should().BeFalse();
    }

    [Fact]
    public void フックの登録_hooksPathが未設定ならフックとコミットテンプレートを登録する()
    {
        string output = Setup();

        // prekとGitのバージョンにより登録先が`.git/hooks`かGitの設定かに分かれるため、コミットでフックが動くことを確かめる。 pyfltr: allow-comment
        Run("git", "add", ".pre-commit-config.yaml");
        Run("git", "-c", "user.name=Setup Test", "-c", "user.email=setup-test@example.invalid", "-c", "commit.gpgsign=false", "commit", "--quiet", "-m", "test");
        Run("git", "config", "--local", "--default", "false", "--get", "setup-test.hook-ran").Trim().Should().Be("true", "{0}", output);
        Run("git", "config", "--local", "commit.template").Trim().Should().Be(".gitmessage");
    }

    string Setup() => Run("uv", "run", "--no-project", Path.Combine(repository, "scripts", "setup_git.py"));

    string Run(string executable, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string argument in arguments) info.ArgumentList.Add(argument);
        info.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(root, "global.gitconfig");
        info.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        info.Environment.Remove("GIT_CONFIG_COUNT");
        info.Environment.Remove("GIT_CONFIG_PARAMETERS");
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException($"{executable}が時間内に終了しなかった");
        }
        process.ExitCode.Should().Be(0, "{0} {1}: {2}", executable, string.Join(' ', arguments), error.GetAwaiter().GetResult());
        return output.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(root, true);
    }
}
