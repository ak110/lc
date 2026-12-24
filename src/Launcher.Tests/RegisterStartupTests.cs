using System.Runtime.InteropServices;
using FluentAssertions;
using Launcher.Core;
using Launcher.UI;
using Xunit;

namespace Launcher.Tests;

[Collection("UI受入")]
public sealed class RegisterStartupTests : IDisposable
{
    const string NextItem = "comboBox3";

    readonly DirectoryInfo root = Directory.CreateTempSubdirectory("lc-shortcut-");

    public void Dispose() => root.Delete(recursive: true);

    // ボタンは、共有の登録・削除がbutton1・2、現在のユーザーがbutton3・4、「送る」がbutton5・6である。 pyfltr: allow-comment
    [Theory]
    [InlineData("button1", true, "", "button2", Keys.Space)]
    [InlineData("button2", true, "Common", "button1", Keys.Enter)]
    [InlineData("button2", true, "Common,User", NextItem, Keys.Space)]
    [InlineData("button3", true, "", "button4", Keys.Enter)]
    [InlineData("button3", false, "", "button4", Keys.Space)]
    [InlineData("button4", true, "User", "button3", Keys.Space)]
    [InlineData("button4", true, "Common,User", NextItem, Keys.Enter)]
    [InlineData("button5", true, "", "button6", Keys.Space)]
    [InlineData("button5", false, "User", "button6", Keys.Enter)]
    [InlineData("button5", true, "Common,User", "button6", Keys.Space)]
    [InlineData("button6", true, "SendTo", "button5", Keys.Enter)]
    [InlineData("button6", true, "Common,User,SendTo", "button5", Keys.Space)]
    public void 登録や削除をキーで続けて押しても別の対象は変わらない(
        string pressed, bool commonWritable, string registered, string expectedFocus, Keys key) => UiAcceptance.Run(() =>
    {
        string common = Path.Combine(root.FullName, "Common");
        string user = root.CreateSubdirectory("User").FullName;
        string sendTo = root.CreateSubdirectory("SendTo").FullName;
        // 存在しないフォルダーは、書き込めない共有のスタートアップと同じ扱いになる。 pyfltr: allow-comment
        if (commonWritable) Directory.CreateDirectory(common);
        using var form = new ConfigForm(new Config(), new ButtonLauncherData(), new DraftNode());
        var shortcuts = (RegisterStartup)form.Controls.Find("registerStartup1", true).Single();
        shortcuts.Folders = new ShortcutFolders(() => common, () => user, () => sendTo);
        foreach (string name in registered.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string file = name == "SendTo" ? shortcuts.SendToName! : shortcuts.BaseName!;
            File.WriteAllText(Path.Combine(root.FullName, name, file + ".lnk"), "");
        }

        UiAcceptance.InspectDialog(form, () =>
        {
            string pressedFolder = pressed switch { "button1" or "button2" => "Common", "button3" or "button4" => "User", _ => "SendTo" };
            string[] others = Others();
            bool wasRegistered = IsRegistered();
            var button = shortcuts.Controls[pressed]!;
            button.Focus().Should().BeTrue();

            Press(key);
            IsRegistered().Should().Be(!wasRegistered, "押したボタンの対象は切り替わる");
            Control.FromHandle(GetFocus())!.Name.Should().Be(expectedFocus);

            Press(key);
            Others().Should().Equal(others);

            bool IsRegistered() => Directory.EnumerateFiles(Path.Combine(root.FullName, pressedFolder)).Any();
            string[] Others() => [.. root.EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(file => file.Directory!.Name != pressedFolder).Select(file => file.FullName).Order(StringComparer.Ordinal)];
        });
    });

    static void Press(Keys key)
    {
        nint window = GetFocus();
        var message = Message.Create(window, WM_KEYDOWN, (nint)key, 0);
        if (Control.FromHandle(window)!.PreProcessMessage(ref message)) return;
        SendMessage(window, WM_KEYDOWN, (nint)key, 0);
        SendMessage(window, WM_KEYUP, (nint)key, 0);
    }

    const int WM_KEYDOWN = 0x0100;
    const int WM_KEYUP = 0x0101;

    [DllImport("user32.dll")]
    static extern nint GetFocus();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
