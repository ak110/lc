using FluentAssertions;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

public sealed class EnvironmentVarsMergerTests
{
    static KeyValuePair<string, string> Kv(string k, string v) => new(k, v);

    [Fact]
    public void ユーザー変数がシステム変数を上書きする()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("FOO", "a")],
            [Kv("FOO", "b")]);

        result["FOO"].Should().Be("b");
    }

    [Fact]
    public void PATH連結_システム末尾セミコロンを吸収()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("Path", @"C:\sys;")],
            [Kv("Path", @"C:\user")]);

        result["Path"].Should().Be(@"C:\sys;C:\user");
    }

    [Fact]
    public void PATH_ユーザーのみの場合はそのまま()
    {
        var result = EnvironmentVarsMerger.Merge(
            [],
            [Kv("Path", @"C:\user")]);

        result["Path"].Should().Be(@"C:\user");
    }

    [Fact]
    public void PATH_システムのみの場合はそのまま()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("Path", @"C:\sys")],
            []);

        result["Path"].Should().Be(@"C:\sys");
    }

    [Fact]
    public void PATHEXT連結()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("PATHEXT", ".COM;.EXE")],
            [Kv("PATHEXT", ".PY")]);

        result["PATHEXT"].Should().Be(".COM;.EXE;.PY");
    }

    [Fact]
    public void PATH連結は大文字小文字を無視する()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("path", @"C:\sys")],
            [Kv("PATH", @"C:\user")]);

        result["Path"].Should().Be(@"C:\sys;C:\user");
    }

    [Fact]
    public void 同時に追加した変数と変更した変数をユーザー側の値で展開する()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("Path", @"%JAVA_HOME%\bin;%LC_NEW%"), Kv("JAVA_HOME", "old")],
            [Kv("java_home", @"C:\new"), Kv("LC_NEW", @"%Java_Home%\tools")]);

        result["Path"].Should().Be(@"C:\new\bin;C:\new\tools");
    }

    [Fact]
    public void ログイン時のユーザー名で展開しシステムの値は更新対象に含めない()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("username", "SYSTEM"), Kv("PROCESSOR_ARCHITECTURE", "other")],
            [Kv("USER_COPY", "%USERNAME%")]);

        result.Keys.Should().BeEquivalentTo("USER_COPY");
        result["USER_COPY"].Should().Be(Environment.GetEnvironmentVariable("USERNAME"));
    }

    [Fact]
    public void 削除した変数の参照はプロセスの古い値で展開しない()
    {
        var previous = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["TEMP"] = "old" };
        var result = EnvironmentVarsMerger.Merge([], [Kv("LC_CACHE", @"%Temp%\cache")], previous);
        result["LC_CACHE"].Should().Be(@"%Temp%\cache");
    }

    [Fact]
    public void パス名に含まれるパーセントの後ろでも有効な参照を展開する()
    {
        var result = EnvironmentVarsMerger.Merge(
            [Kv("Path", @"C:\100%")],
            [Kv("Path", @"%JAVA_HOME%\bin"), Kv("JAVA_HOME", @"C:\new"), Kv("SUB", "lib"),
             Kv("LC_PATH", @"C:\100%;%JAVA_HOME%\%SUB%%SUB%;%LC_UNDEFINED%")]);

        result["Path"].Should().Be(@"C:\100%;C:\new\bin");
        result["LC_PATH"].Should().Be(@"C:\100%;C:\new\liblib;%LC_UNDEFINED%");
    }

    [Fact]
    public void 循環参照は展開を打ち切る()
    {
        var result = EnvironmentVarsMerger.Merge([], [Kv("A", "%B%"), Kv("B", "%A%")]);
        result["A"].Should().Contain("%");
        result["B"].Should().Contain("%");
        var reversed = EnvironmentVarsMerger.Merge([], [Kv("B", "%A%"), Kv("A", "%B%")]);
        reversed.Should().BeEquivalentTo(result);
    }

    [Fact]
    public void REG_EXPAND_SZの埋め込み変数が展開される()
    {
        string systemRoot = Environment.GetEnvironmentVariable("SystemRoot")!;
        var result = EnvironmentVarsMerger.Merge(
            [],
            [Kv("MY_TEST_VAR", @"%SystemRoot%\foo")]);

        result["MY_TEST_VAR"].Should().Be(systemRoot + @"\foo");
    }
}
