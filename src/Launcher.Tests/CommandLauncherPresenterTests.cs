using System.Globalization;
using FluentAssertions;
using Launcher.Core;
using Xunit;

namespace Launcher.Tests;

public sealed class CommandLauncherPresenterTests
{
    private readonly Config _config = new Config { CommandIgnoreCase = true };

    private static CommandList CreateCommandList(params string[] names)
    {
        var list = new CommandList();
        foreach (var name in names)
        {
            list.Commands.Add(new Command { Name = name, FileName = $"{name}.exe" });
        }
        return list;
    }

    #region ProcessTextChange

    [Fact]
    public void ProcessTextChange_空入力はEmpty()
    {
        var commandList = CreateCommandList("notepad", "calc");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("");

        result.State.Should().Be(InputState.Empty);
        result.MatchedCommands.Should().HaveCount(2);
        result.CompletionText.Should().BeNull();
    }

    [Fact]
    public void ProcessTextChange_前方一致はPrefixMatchで補完テキストあり()
    {
        var commandList = CreateCommandList("notepad", "calc");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("note");

        result.State.Should().Be(InputState.PrefixMatch);
        result.CompletionText.Should().Be("notepad");
        result.SelectionStart.Should().Be(4);
        result.SelectionLength.Should().Be(3);
    }

    [Fact]
    public void ProcessTextChange_完全一致はPrefixMatchで補完なし()
    {
        var commandList = CreateCommandList("notepad");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("notepad");

        result.State.Should().Be(InputState.PrefixMatch);
        result.CompletionText.Should().BeNull();
    }

    [Fact]
    public void ProcessTextChange_部分一致はPartialMatch()
    {
        var commandList = CreateCommandList("notepad");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("pad");

        result.State.Should().Be(InputState.PartialMatch);
        result.MatchedCommands.Should().HaveCount(1);
        result.CompletionText.Should().BeNull();
    }

    [Fact]
    public void ProcessTextChange_不一致はNoMatch()
    {
        var commandList = CreateCommandList("notepad");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("xyz");

        result.State.Should().Be(InputState.NoMatch);
        result.MatchedCommands.Should().BeEmpty();
    }

    [Fact]
    public void ProcessTextChange_大文字小文字無視で前方一致()
    {
        var commandList = CreateCommandList("Notepad");
        var presenter = new CommandLauncherPresenter(() => commandList, () => _config);

        var result = presenter.ProcessTextChange("note");

        result.State.Should().Be(InputState.PrefixMatch);
        result.CompletionText.Should().Be("notepad");
    }

    #endregion

    [Theory]
    [InlineData(InputState.Empty, 0, false, InputModifiers.None, "設定", "隠す")]
    [InlineData(InputState.NoMatch, 0, false, InputModifiers.None, "追加", "消去")]
    [InlineData(InputState.PrefixMatch, 0, false, InputModifiers.Control, "ｺﾏﾝﾄﾞ", "消去")]
    [InlineData(InputState.PrefixMatch, 0, false, InputModifiers.Shift, "ﾌｫﾙﾀﾞ", "消去")]
    [InlineData(InputState.PrefixMatch, 0, false, InputModifiers.None, "実行", "消去")]
    [InlineData(InputState.PartialMatch, 0, false, InputModifiers.None, "実行", "消去")]
    [InlineData(InputState.Empty, 1, true, InputModifiers.None, "実行", "隠す")]
    [InlineData(InputState.Empty, 1, false, InputModifiers.None, "追加", "隠す")]
    public void ボタンは入力欄と一覧の操作に対応する(InputState state, int focus, bool selected,
        InputModifiers modifiers, string accept, string cancel)
    {
        var command = new Command { Name = "test" };
        var first = state == InputState.NoMatch ? null : command;
        var result = CommandLauncherPresenter.DetermineAction(state, focus, first, selected ? command : null, modifiers);
        var texts = CommandLauncherPresenter.GetButtonTexts(state, result.Action);
        texts.Button1Text.Should().Be(accept);
        texts.Button2Text.Should().Be(cancel);
    }

    #region DetermineAction

    [Fact]
    public void DetermineAction_Empty_Focus0はShowConfig()
    {
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.Empty, lastFocus: 0, null, null, InputModifiers.None);

        result.Action.Should().Be(MainAction.ShowConfig);
        result.TargetCommand.Should().BeNull();
    }

    [Fact]
    public void DetermineAction_コマンドなしはAddCommand()
    {
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.NoMatch, lastFocus: 0, null, null, InputModifiers.None);

        result.Action.Should().Be(MainAction.AddCommand);
    }

    [Fact]
    public void DetermineAction_コマンドあり_デフォルトはExecute()
    {
        var cmd = new Command { Name = "test" };
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.PrefixMatch, lastFocus: 0, cmd, null, InputModifiers.None);

        result.Action.Should().Be(MainAction.Execute);
        result.TargetCommand.Should().Be(cmd);
    }

    [Fact]
    public void DetermineAction_コマンドあり_CtrlはEditCommand()
    {
        var cmd = new Command { Name = "test" };
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.PrefixMatch, lastFocus: 0, cmd, null, InputModifiers.Control);

        result.Action.Should().Be(MainAction.EditCommand);
        result.TargetCommand.Should().Be(cmd);
    }

    [Fact]
    public void DetermineAction_コマンドあり_ShiftはOpenDirectory()
    {
        var cmd = new Command { Name = "test" };
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.PrefixMatch, lastFocus: 0, cmd, null, InputModifiers.Shift);

        result.Action.Should().Be(MainAction.OpenDirectory);
        result.TargetCommand.Should().Be(cmd);
    }

    [Fact]
    public void DetermineAction_リストビューフォーカス時はselectedCommandを使用()
    {
        var first = new Command { Name = "first" };
        var selected = new Command { Name = "selected" };
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.PrefixMatch, lastFocus: 1, first, selected, InputModifiers.None);

        result.Action.Should().Be(MainAction.Execute);
        result.TargetCommand.Should().Be(selected);
    }

    [Fact]
    public void DetermineAction_リストビューフォーカス_選択なしはAddCommand()
    {
        var result = CommandLauncherPresenter.DetermineAction(
            InputState.PrefixMatch, lastFocus: 1, null, null, InputModifiers.None);

        result.Action.Should().Be(MainAction.AddCommand);
    }

    #endregion

    [Fact]
    public void トルコ語カルチャでも大文字小文字を無視する()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var presenter = new CommandLauncherPresenter(() => CreateCommandList("info"), () => _config);
            presenter.ProcessTextChange("INF").State.Should().Be(InputState.PrefixMatch);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
