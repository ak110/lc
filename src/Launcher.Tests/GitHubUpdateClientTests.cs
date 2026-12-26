using System.Text.Json;
using FluentAssertions;
using Launcher.Updater;
using Xunit;

namespace Launcher.Tests;

public sealed class GitHubUpdateClientTests
{
    private static readonly string CurrentVersion = "v" + Infrastructure.AppVersion.VersionString;

    [Fact]
    public void 公開したバージョン情報から更新の判定とダウンロードに使う値を読み取れる()
    {
        const string json = """
            {
              "tag_name": "v1.5.27",
              "download_url": "https://github.com/ak110/lc/releases/download/v1.5.27/lc-v1.5.27.zip"
            }
            """;

        var release = JsonSerializer.Deserialize<GitHubRelease>(json);

        release!.TagName.Should().Be("v1.5.27");
        release.DownloadUrl.Should().Be("https://github.com/ak110/lc/releases/download/v1.5.27/lc-v1.5.27.zip");
        GitHubUpdateClient.IsUpdateAvailable(release, "1.5.26").Should().BeTrue();
    }

    [Fact]
    public void IsUpdateAvailable_releaseがnullならfalse()
    {
        GitHubUpdateClient.IsUpdateAvailable(null).Should().BeFalse();
    }

    [Fact]
    public void IsUpdateAvailable_currentVersionと同じならfalse()
    {
        var release = new GitHubRelease { TagName = CurrentVersion };
        GitHubUpdateClient.IsUpdateAvailable(release).Should().BeFalse();
    }

    [Theory]
    [InlineData("v0.0.0")]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("v99.99")]
    [InlineData("v99.99.99.1")]
    [InlineData("v99.99.99-rc.1")]
    [InlineData("99.99.99")]
    public void IsUpdateAvailable_バージョンと解釈できないタグは案内しない(string tag)
    {
        var release = new GitHubRelease { TagName = tag };
        GitHubUpdateClient.IsUpdateAvailable(release).Should().BeFalse();
    }

    [Fact]
    public void IsUpdateAvailable_バージョンの各桁を数値の大小で比較する()
    {
        var current = Version.Parse(Infrastructure.AppVersion.VersionString);
        var newerTags = new[]
        {
            $"v{current.Major + 1}.0.0",
            $"v{current.Major}.{current.Minor + 1}.0",
            $"v{current.Major}.{current.Minor}.{current.Build + 1}",
        };
        foreach (var tag in newerTags)
        {
            GitHubUpdateClient.IsUpdateAvailable(new GitHubRelease { TagName = tag }).Should().BeTrue();
        }
        if (current.Major > 0)
        {
            GitHubUpdateClient.IsUpdateAvailable(new GitHubRelease
            {
                TagName = $"v{current.Major - 1}.999.999",
            }).Should().BeFalse();
        }
        if (current.Minor > 0)
        {
            GitHubUpdateClient.IsUpdateAvailable(new GitHubRelease
            {
                TagName = $"v{current.Major}.{current.Minor - 1}.999",
            }).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("v1.2.4", "1.2.3", true)]
    [InlineData("v1.2.3", "1.2.3", false)]
    [InlineData("v1.2.2", "1.2.3", false)]
    [InlineData("v1.2.4.1", "1.2.3", false)]
    [InlineData("1.2.4", "1.2.3", false)]
    public void IsUpdateAvailable_現在のバージョンより新しいリリースだけを案内する(string tag, string currentVersion, bool expected)
    {
        GitHubUpdateClient.IsUpdateAvailable(new GitHubRelease { TagName = tag }, currentVersion).Should().Be(expected);
    }
}
