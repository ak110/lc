using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class MemoSearchTests
{
    [Theory]
    [InlineData(false, false, 0, 0)]
    [InlineData(false, true, 0, 8)]
    [InlineData(true, false, 11, 8)]
    [InlineData(true, true, 8, -1)]
    public void 文字列検索は方向と大文字小文字と開始位置を守る(bool reverse, bool matchCase, int start, int expected)
    {
        var result = MemoSearch.FindMatch("Abc def abc", "abc", start, reverse, matchCase, false);
        (result?.Range ?? (-1, 0)).Should().Be((expected, expected < 0 ? 0 : 3));
    }

    [Theory]
    [InlineData(false, 0, -1)]
    [InlineData(true, 0, -1)]
    [InlineData(false, 1, 0)]
    [InlineData(true, 1, 0)]
    [InlineData(false, 5, 4)]
    [InlineData(true, 5, 4)]
    public void 後ろ向きの検索は開始位置より前の1文字だけに一致する(bool useRegex, int start, int expected)
    {
        var result = MemoSearch.FindMatch("a b a", "a", start, true, false, useRegex);
        (result?.Range ?? (-1, 0)).Should().Be((expected, expected < 0 ? 0 : 1));
    }

    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 7, 5)]
    public void 正規表現検索は一致位置と長さを返す(bool reverse, int start, int expected)
    {
        MemoSearch.FindMatch("a12 b34", @"\d+", start, reverse, false, true)!.Range
            .Should().Be((expected, 2));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[")]
    public void 無効な検索条件は一致しない(string pattern)
    {
        MemoSearch.FindMatch("text", pattern, 0, false, false, true).Should().BeNull();
    }

    [Fact]
    public void 単一置換は逆方向で見つけた範囲と本文中のキャプチャを使う()
    {
        var reverse = MemoSearch.FindMatch("abc", "b|bc", 3, true, true, true);
        reverse!.Range.Should().Be((1, 2));
        reverse.ComputeReplacement("X").Should().Be("X");
        MemoSearch.FindMatch("abc", "(?<=(a))b(?=(c))", 0, false, true, true)!
            .ComputeReplacement("$2$1").Should().Be("ca");
        MemoSearch.FindMatch("a", "a*", 0, false, true, true)!.ComputeReplacement("X").Should().Be("X");
    }

    [Theory]
    [InlineData(false, "abc ABC", "abc", "x", "x x", 2)]
    [InlineData(true, "a12 a34", @"a(\d+)", "$1", "12 34", 2)]
    [InlineData(false, "abc", "none", "x", "abc", 0)]
    public void 全置換は文字列と置換件数を返す(bool regex, string text, string pattern, string replacement, string expected, int expectedCount)
    {
        MemoSearch.ReplaceAllInText(text, pattern, replacement, false, regex, out int count).Should().Be(expected);
        count.Should().Be(expectedCount);
    }

    [Theory]
    [InlineData(@"a(\d)", @"$1\n", "a1 a2", "1\n 2\n")]
    [InlineData("a", @"\t\r\a\f\v\e\0", "a", "\t\r\a\f\v\u001B\0")]
    [InlineData("a", @"\x41\u3042", "a", "Aあ")]
    [InlineData("a", @"\\n", "a", @"\n")]
    [InlineData("a", @"\x24\u00241", "a", "$$1")]
    [InlineData("a", @"\q\x4\u30", "a", @"\q\x4\u30")]
    [InlineData("a", "x\\", "a", "x\\")]
    public void 正規表現の置換後文字列は文字エスケープを解釈し後方参照も働く(string pattern, string replacement, string text, string expected)
    {
        MemoSearch.ReplaceAllInText(text, pattern, replacement, true, true, out _).Should().Be(expected);
    }

    [Fact]
    public void 正規表現の単一置換も置換後文字列のエスケープを解釈し文字列置換は文字どおりに使う()
    {
        MemoSearch.FindMatch("a1", @"a(\d)", 0, false, true, true)!.ComputeReplacement(@"[$1]\t\\").Should().Be("[1]\t\\");
        MemoSearch.FindMatch("a1", "a1", 0, false, true, false)!.ComputeReplacement(@"\t").Should().Be(@"\t");
        MemoSearch.FindMatch("a12", "a12", 0, false, true, false)!.ComputeReplacement("$1!").Should().Be("$1!");
        MemoSearch.ReplaceAllInText("a1", "a1", @"\n", true, false, out _).Should().Be(@"\n");
    }
}
