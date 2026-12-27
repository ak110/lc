namespace Launcher.Infrastructure;

public static class PathHelper
{
    public static string ExpandRegisteredPath(string registeredPath)
    {
        string expanded = Environment.ExpandEnvironmentVariables(registeredPath);
        // PathNormalizeは区切り文字を変えてURIを壊すため、URIには使わない。 pyfltr: allow-comment
        return IsNonFileUri(expanded) ? expanded : PathNormalize(expanded);
    }

    public static bool IsNonFileUri(string path) =>
        Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile;

    public static string PathNormalize(string path)
    {
        path = Environment.ExpandEnvironmentVariables(path);
        for (int i = 0; i < path.Length; i++)
        {
            if (!char.IsSurrogate(path[i])) continue;
            if (!char.IsSurrogatePair(path, i))
                throw new ArgumentException("パスに不完全なサロゲートペアがあります。", nameof(path));
            i++;
        }
        path = path
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimEnd(Path.DirectorySeparatorChar);
        if (path.Length == 2 && path[1] == Path.VolumeSeparatorChar)
        {
            path = $"{path}{Path.DirectorySeparatorChar}";
        }
        return path;
    }
    public static bool EqualsPath(string path1, string path2)
    {
        return string.Equals(
            PathNormalize(path1), PathNormalize(path2), StringComparison.OrdinalIgnoreCase);
    }
}
