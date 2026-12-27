using System.Runtime.CompilerServices;

namespace Launcher.UI;

public static class TabControlHelper
{
    public static int HitTest(TabControl tabs, Point clientPosition)
    {
        for (int i = 0; i < tabs.TabCount; i++)
        {
            if (tabs.GetTabRect(i).Contains(clientPosition)) return i;
        }
        return -1;
    }

    static readonly ConditionalWeakTable<TabControl, StrongBox<int>> WheelRemainders = new();

    public static void SelectByWheel(TabControl tabs, int delta)
    {
        int count = tabs.TabCount;
        if (count <= 1)
        {
            WheelRemainders.Remove(tabs);
            return;
        }

        var remainder = WheelRemainders.GetOrCreateValue(tabs);
        long total = (long)remainder.Value + delta;
        long steps = Math.DivRem(total, SystemInformation.MouseWheelScrollDelta, out long rest);
        remainder.Value = (int)rest;
        if (steps != 0)
            tabs.SelectedIndex = (int)((tabs.SelectedIndex - steps % count + count) % count);
    }
}
