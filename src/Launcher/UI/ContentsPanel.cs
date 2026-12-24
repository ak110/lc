namespace Launcher.UI;

public class ContentsPanel : Panel
{
    protected override Point ScrollToControl(Control activeControl)
    {
        // 押した瞬間に動かすと、離す位置から項目が外れてクリックにならない。 pyfltr: allow-comment
        return MouseButtons == MouseButtons.None ? base.ScrollToControl(activeControl) : DisplayRectangle.Location;
    }
}
