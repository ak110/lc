using FluentAssertions;
using Launcher.Updater;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class UpdateFormTests
{
    [WindowsUiFact]
    public void 更新プロセスを起動した後は終了準備に失敗しても終了する() => UiAcceptance.Run(() =>
    {
        bool exited = false;
        using var form = new UpdateForm(new GitHubRelease(),
            prepareShutdown: () => throw new InvalidOperationException("終了準備の失敗"),
            startUpdate: (_, _) => Task.CompletedTask,
            exit: () => exited = true);

        UiAcceptance.InspectDialog(form, () =>
        {
            form.AcceptButton!.PerformClick();
            exited.Should().BeTrue();
        });
    });

    [WindowsUiFact]
    public void 更新プロセスの起動前に失敗したら案内して終了準備をせずに続行する() => UiAcceptance.Run(() =>
    {
        bool shutdown = false;
        using var form = new UpdateForm(new GitHubRelease(),
            prepareShutdown: () => shutdown = true,
            startUpdate: (_, _) => Task.FromException(new IOException("ダウンロードの失敗")),
            exit: () => shutdown = true);

        UiAcceptance.CloseMessageBox(() =>
            UiAcceptance.InspectDialog(form, () => form.AcceptButton!.PerformClick()));

        shutdown.Should().BeFalse();
        form.DialogResult.Should().Be(DialogResult.Cancel);
    });
}
