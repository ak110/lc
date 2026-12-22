using FluentAssertions;
using Launcher.Core;
using Launcher.Infrastructure;
using Xunit;

namespace Launcher.Tests;

public sealed class PathHelperTests
{
    [Fact]
    public void PathNormalize_スラッシュをバックスラッシュに変換()
    {
        PathHelper.PathNormalize(@"C:/Users/test").Should().Be(@"C:\Users\test");
    }

    [Fact]
    public void PathNormalize_末尾のバックスラッシュを除去()
    {
        PathHelper.PathNormalize(@"C:\Users\test\").Should().Be(@"C:\Users\test");
    }

    [Fact]
    public void PathNormalize_ドライブルートは末尾バックスラッシュを維持()
    {
        PathHelper.PathNormalize(@"C:").Should().Be(@"C:\");
    }

    [Fact]
    public void PathNormalize_環境変数を展開()
    {
        string systemRoot = Environment.GetEnvironmentVariable("SystemRoot")!;
        PathHelper.PathNormalize(@"%SystemRoot%\System32").Should().Be(systemRoot + @"\System32");
    }

    [Theory]
    [InlineData("%LC_TEST_REGISTERED%", @"C:\", @"C:\")]
    [InlineData("%LC_TEST_REGISTERED%/docs/", @"C:\Users", @"C:\Users\docs")]
    [InlineData("%LC_TEST_REGISTERED%/path?q=a/b/", "https://example.com", "https://example.com/path?q=a/b/")]
    [InlineData("%LC_TEST_REGISTERED%", null, "%LC_TEST_REGISTERED%")]
    public void ExpandRegisteredPath_パスは正規化しURIは展開だけを行う(
        string registeredPath, string? value, string expected)
    {
        const string name = "LC_TEST_REGISTERED";
        Environment.SetEnvironmentVariable(name, value);
        try
        {
            PathHelper.ExpandRegisteredPath(registeredPath).Should().Be(expected);
            LaunchRequestBuilder.Create(registeredPath).FileName.Should().Be(expected);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void EqualsPath_大文字小文字無視()
    {
        PathHelper.EqualsPath(@"C:\WINDOWS", @"C:\windows").Should().BeTrue();
    }

    [Fact]
    public void EqualsPath_スラッシュの違いを吸収()
    {
        PathHelper.EqualsPath(@"C:/Windows", @"C:\Windows").Should().BeTrue();
    }

    [Fact]
    public void EqualsPath_末尾スラッシュの有無を吸収()
    {
        PathHelper.EqualsPath(@"C:\Windows\", @"C:\Windows").Should().BeTrue();
    }

    [Fact]
    public void EqualsPath_異なるパスはfalse()
    {
        PathHelper.EqualsPath(@"C:\Windows", @"C:\Users").Should().BeFalse();
    }
}
