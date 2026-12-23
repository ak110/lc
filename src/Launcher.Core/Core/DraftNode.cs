namespace Launcher.Core;

public sealed class DraftNode
{
    readonly Dictionary<object, DraftNode> children = [];

    public object? Value { get; set; }

    public DraftNode Child(object key)
    {
        if (!children.TryGetValue(key, out var child))
        {
            children[key] = child = new DraftNode();
        }
        return child;
    }

    public void Move(object from, object to)
    {
        if (children.Remove(from, out var child)) children[to] = child;
    }

    public void Discard()
    {
        Value = null;
        children.Clear();
    }
}
