using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Launcher.Win32;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class LauncherDialogTests
{
    [Fact]
    public void フォルダーのボタンからキーで一覧とサブメニューを開く() => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config { TrayIcon = false, HotKey = "", HideFirst = true });
        string folder = Directory.CreateDirectory(data.BaseName + ".folder").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "R&D"));
        using var host = new ApplicationHostForm(data.BaseName);
        var tab = new ButtonTab { Name = "Tools" };
        tab.SetButton(0, 0, new ButtonEntry { Name = "R&D", FileName = folder });
        host.ButtonLauncherData.Tabs = [tab];
        using var menu = new ContextMenuStrip();
        using var launcher = new ButtonLauncherForm(host, menu);
        launcher.Show();
        var grid = launcher.Controls.OfType<TabControl>().Single().SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
        var button = (Button)grid.GetControlFromPosition(0, 0)!;
        button.Focus().Should().BeTrue();
        UiAcceptance.PressMouse(button, loseCapture: true);
        UiAcceptance.PreProcessShortcut(button, Keys.Alt | Keys.Down);
        ContextMenuStrip? popup = null;
        SpinWait.SpinUntil(() =>
        {
            Application.DoEvents();
            popup = UiAcceptance.VisibleMenu(button);
            return popup is not null;
        }, TimeSpan.FromSeconds(5)).Should().BeTrue();
        var item = (ToolStripMenuItem)popup!.Items[0];
        item.Selected.Should().BeTrue();
        UiAcceptance.PreProcessShortcut(popup, Keys.Enter);
        item.DropDown.Visible.Should().BeTrue();
        popup.Close();
        host.Close();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 親のTopMostに従うダイアログで同名のコマンドをファイル名で選んで割り当てる(bool topMost) => UiAcceptance.Run(() =>
    {
        using var data = new UiHostData(new Config
        {
            TrayIcon = false,
            HotKey = "",
            WindowHideNoActive = false,
            ButtonLauncherActivation = ButtonLauncherActivation.LeftThenRight,
        });
        using var host = new ApplicationHostForm(data.BaseName);
        try
        {
            host.CommandList.Commands.Add(new Command { Name = "割当コマンド", FileName = "a.exe" });
            const string secondPath = @"C:\Users\Example\AppData\Local\Programs\Example Editor\resources\app\bin\b.exe";
            var command = new Command { Name = "割当コマンド", FileName = secondPath };
            host.CommandList.Commands.Add(command);
            host.ButtonLauncherData.IsLocked = true;
            var launcher = host.OwnedForms.OfType<ButtonLauncherForm>().Single();
            launcher.TopMost = topMost;
            launcher.ShowLauncher();
            var tabs = launcher.Controls.OfType<TabControl>().Single();
            var grid = tabs.SelectedTab!.Controls.OfType<TableLayoutPanel>().Single();
            var button = grid.Controls.OfType<Button>().First();
            var menu = button.ContextMenuStrip!;
            void OpenSelection(Action<Form, ListView> operate)
            {
                Exception? failure = null;
                using var timer = new System.Windows.Forms.Timer { Interval = 10 };
                timer.Tick += (_, _) =>
                {
                    var dialog = Application.OpenForms.Cast<Form>().SingleOrDefault(form => form.Text == "コマンドの選択");
                    if (dialog is null) return;
                    timer.Stop();
                    try
                    {
                        dialog.TopMost.Should().Be(topMost);
                        dialog.Owner.Should().BeSameAs(launcher);
                        operate(dialog, dialog.Controls.OfType<ListView>().Single());
                        dialog.DialogResult.Should().NotBe(DialogResult.None);
                    }
                    catch (Exception ex) when ((failure = ex) is not null)
                    {
                        dialog.Close();
                    }
                };
                menu.Show(button, Point.Empty);
                timer.Start();
                menu.Items.Cast<ToolStripItem>().Single(item => item.Text == "コマンドから割り当て(&A)").PerformClick();
                if (failure is not null) throw new InvalidOperationException("コマンドの選択に失敗した", failure);
            }

            OpenSelection((dialog, list) =>
            {
                list.Columns[1].Width.Should().BePositive();
                list.Items.Cast<ListViewItem>().Select(item => item.Text).Should().Equal(command.Name, command.Name);
                list.Items[0].SubItems[1].Text.Should().Be("a.exe");
                list.Items[1].SubItems[1].Text.Should().StartWith("b.exe");
                CheckUnselected(dialog, list);
                list.Items[0].Selected = true;
                list.Items[0].Selected = false;
                CheckUnselected(dialog, list);
                list.Items[1].Selected = true;
                if (topMost) UiAcceptance.PreProcessShortcut(list, Keys.Enter);
                else dialog.AcceptButton!.PerformClick();
            });
            button.Text.Should().Be(command.Name);
            host.ButtonLauncherData.Tabs.Single().Buttons.Single().FileName.Should().Be(secondPath);

            host.CommandList.Commands.Clear();
            OpenSelection((dialog, list) =>
            {
                list.Items.Count.Should().Be(0);
                CheckUnselected(dialog, list);
                if (topMost) UiAcceptance.PreProcessShortcut(list, Keys.Escape);
                else dialog.CancelButton!.PerformClick();
                dialog.DialogResult.Should().Be(DialogResult.Cancel);
            });
            button.Text.Should().Be(command.Name);
            host.ButtonLauncherData.Tabs.Single().Buttons.Single().FileName.Should().Be(secondPath);
        }
        finally
        {
            host.Close();
        }
    });

    static void CheckUnselected(Form dialog, ListView list)
    {
        var assign = (Button)dialog.AcceptButton!;
        assign.PerformClick();
        dialog.DialogResult.Should().Be(DialogResult.None);
        UiAcceptance.PreProcessShortcut(list, Keys.Enter);
        dialog.DialogResult.Should().Be(DialogResult.None);
        assign.Enabled.Should().BeFalse();
    }

    [Fact]
    public void 設定画面の両ホットキーは全修飾キーの組合せを保存する() => UiAcceptance.Run(() =>
    {
        KeyTable.Modifiers[] modifiers = [KeyTable.Modifiers.Ctrl, KeyTable.Modifiers.Alt, KeyTable.Modifiers.Shift, KeyTable.Modifiers.Win];
        for (int bits = 0; bits < 16; bits++)
        {
            using var form = new ConfigForm(new Config(), new ButtonLauncherData(), new DraftNode());
            KeyTable.Modifiers expected = 0;
            UiAcceptance.InspectDialog(form, () =>
            {
                ((ComboBox)form.Controls.Find("comboBox1", true).Single()).SelectedItem = "Space";
                ((ComboBox)form.Controls.Find("comboBoxM", true).Single()).SelectedItem = "M";
                for (int index = 0; index < modifiers.Length; index++)
                {
                    bool selected = (bits & (1 << index)) != 0;
                    if (selected) expected |= modifiers[index];
                    ((CheckBox)form.Controls.Find($"checkBox{index + 1}", true).Single()).Checked = selected;
                    ((CheckBox)form.Controls.Find($"checkBoxM{index + 1}", true).Single()).Checked = selected;
                }
                form.AcceptButton!.PerformClick();
            });
            var launcher = KeyTable.GetKeyWithModifiers(form.Config.HotKey);
            var memo = KeyTable.GetKeyWithModifiers(form.Config.MemoHotKey);
            launcher.Key.Should().Be(KeyTable.GetKey("Space"));
            memo.Key.Should().Be(KeyTable.GetKey("M"));
            launcher.Modifiers.Should().Be(expected);
            memo.Modifiers.Should().Be(expected);
        }
    });
}
