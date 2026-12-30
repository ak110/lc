using Launcher.Core;
using Launcher.Win32;

namespace Launcher.UI;

internal sealed class CommandListIcons : IDisposable
{
    readonly Control owner;
    readonly ListView list;
    readonly ImageList images;
    readonly AsyncIconLoader loader;
    readonly bool redrawItems;
    readonly Dictionary<string, int> indices = new(StringComparer.OrdinalIgnoreCase);

    public CommandListIcons(Control owner, ListView list, ImageList images, AsyncIconLoader loader, bool redrawItems)
    {
        this.owner = owner;
        this.list = list;
        this.images = images;
        this.loader = loader;
        this.redrawItems = redrawItems;
        loader.IconLoaded += OnIconLoaded;
    }

    public int GetIndex(string? fileName) =>
        string.IsNullOrEmpty(fileName) ? -1 : indices.GetValueOrDefault(fileName, -1);

    public void Request(string? fileName, bool small, int iconSize)
    {
        if (!string.IsNullOrEmpty(fileName) && indices.TryAdd(fileName, -1))
        {
            loader.Load(fileName, small, fileName, iconSize);
        }
    }

    void OnIconLoaded(object? sender, IconLoadedEventArgs e)
    {
        IconReceiver.Receive(owner, loader, e, icon =>
        {
            string fileName = (string)e.Arg!;
            int index = GetIndex(fileName);
            if (index < 0)
            {
                images.Images.Add(icon);
                index = images.Images.Count - 1;
                indices[fileName] = index;
            }
            foreach (ListViewItem item in list.Items)
            {
                if (item.Tag is Command command
                    && string.Equals(command.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    item.ImageIndex = index;
                    if (redrawItems) list.RedrawItems(item.Index, item.Index, true);
                }
            }
        }, () => indices.Remove((string)e.Arg!));
    }

    public void Clear()
    {
        loader.Clear();
        indices.Clear();
        foreach (ListViewItem item in list.Items)
        {
            item.ImageIndex = -1;
        }
        images.Images.Clear();
    }

    public void Dispose()
    {
        loader.IconLoaded -= OnIconLoaded;
        loader.Dispose();
    }
}
