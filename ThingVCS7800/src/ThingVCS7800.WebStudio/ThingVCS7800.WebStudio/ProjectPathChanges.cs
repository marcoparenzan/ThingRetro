namespace ThingVCS7800.WebStudio;

// Tree operations match path components, never coincidental string prefixes.
public static class ProjectPathChanges
{
    static string Normalize(string path) => path.Replace('\\', '/').TrimEnd('/');
    public static bool Affects(string root, string path)
    {
        root = Normalize(root); path = Normalize(path);
        return root.Length > 0 && (path.Equals(root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase));
    }
    public static string Rename(string oldRoot, string newRoot, string path)
    {
        oldRoot = Normalize(oldRoot); newRoot = Normalize(newRoot); path = Normalize(path);
        return Affects(oldRoot, path) ? newRoot + path[oldRoot.Length..] : path;
    }
}
