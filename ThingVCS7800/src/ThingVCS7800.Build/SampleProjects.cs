using System.Text.Json;

namespace ThingVCS7800.WebStudio;

public static class SampleProjects
{
    public static IReadOnlyList<Project> Read(string index)
    {
        string fullIndex = Path.GetFullPath(index);
        string root = Path.GetDirectoryName(fullIndex)!;
        if (new FileInfo(fullIndex).Length > 8192) throw new InvalidDataException("Sample index exceeds 8 KiB");
        using var document = JsonDocument.Parse(File.ReadAllText(fullIndex));
        var entries = document.RootElement.GetProperty("samples");
        if (entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() is < 1 or > 128) throw new InvalidDataException("Expected 1–128 samples");
        var projects = new List<Project>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.EnumerateArray())
        {
            string relative = entry.GetString() ?? throw new InvalidDataException("Sample manifest path is required");
            string path = Path.GetFullPath(Path.Combine(root, relative));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path) != Project.ManifestName)
                throw new InvalidDataException("Sample manifest must be inside the sample root");
            if (!seen.Add(path)) throw new InvalidDataException("Duplicate sample manifest");
            string folder = Path.GetDirectoryName(path)!;
            projects.Add(new Project(Path.GetFileName(folder), folder));
        }
        return projects;
    }
}
