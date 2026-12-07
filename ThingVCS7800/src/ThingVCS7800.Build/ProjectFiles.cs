namespace ThingVCS7800.WebStudio;

public sealed record ProjectSummary(string Name, DateTime Changed, bool HasManifest);

// A file or folder of a project; Path is relative to the project folder, with '/'
public sealed record ProjectEntry(string Name, string Path, bool IsFolder, IReadOnlyList<ProjectEntry> Children);

// One line of the build log; File and Line point to the source of an error, when known
public sealed record BuildMessage(string Text, bool IsError = false, string? File = null, int Line = 0)
{
    public bool IsWarning => !IsError && Text.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase);
}

// Run: the Atari cartridge to start after a successful build
public sealed record BuildReport(bool Succeeded, IReadOnlyList<BuildMessage> Messages, string? Run)
{
    public RomDiagnostics? Diagnostics { get; init; }
}

public sealed class Project(string name, string folder) : IProjectFiles
{
    public const string ManifestName = "thingvcs7800.json";
    public const string StructureName = "_structure.md";   // the map of the project, for the user and for RalfAI
    public EditorSettings Editor => EditorSettings.Load(this);

    public string Name { get; } = name;
    public string Folder { get; } = Path.GetFullPath(folder);

    public static string ValidName(string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"\"{name}\" is not a valid name");
        return name;
    }

    // Every path from the browser goes through here: it must stay inside the project folder
    public string FullPath(string relative)
    {
        string full = Path.GetFullPath(Path.Combine(Folder, relative));
        if (full != Folder && !full.StartsWith(Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException($"{relative} is outside the project");
        return full;
    }

    public string RelativePath(string full) => Path.GetRelativePath(Folder, full).Replace('\\', '/');

    // Folders first, then files, alphabetically
    public ProjectEntry Tree() => Entry(new DirectoryInfo(Folder));

    ProjectEntry Entry(DirectoryInfo directory) => new(directory.Name, RelativePath(directory.FullName), true,
        directory.EnumerateDirectories().Where(d => !d.Name.StartsWith('.')).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Select(Entry)
            .Concat(directory.EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => new ProjectEntry(f.Name, RelativePath(f.FullName), false, [])))
            .ToList());

    public string ReadText(string path) => File.ReadAllText(FullPath(path));

    public byte[] ReadBytes(string path) => File.ReadAllBytes(FullPath(path));

    public void WriteText(string path, string text) => File.WriteAllText(FullPath(path), text);

    // In: the folder (relative) where to create it; returns the new path
    public string CreateFile(string inFolder, string fileName)
    {
        string full = FullPath(Path.Combine(inFolder, ValidName(fileName)));
        if (File.Exists(full) || Directory.Exists(full)) throw new IOException($"{fileName} already exists");
        string content = fileName.EndsWith(".sprites.maria.json", StringComparison.OrdinalIgnoreCase) ? new Graphics.MariaSpriteSheet().Json()
            : Editor.IsSource(fileName) && !fileName.EndsWith(".bas", StringComparison.OrdinalIgnoreCase) ? Templates.EmptyAsm(fileName) : "";
        File.WriteAllText(full, content);
        return RelativePath(full);
    }

    public string CreateFolder(string inFolder, string folderName)
    {
        string full = FullPath(Path.Combine(inFolder, ValidName(folderName)));
        if (File.Exists(full) || Directory.Exists(full)) throw new IOException($"{folderName} already exists");
        Directory.CreateDirectory(full);
        return RelativePath(full);
    }

    public string Rename(string path, string newName)
    {
        string from = FullPath(path);
        string to = FullPath(Path.Combine(Path.GetDirectoryName(path) ?? "", ValidName(newName)));
        if (from == Folder) throw new InvalidOperationException("The project folder cannot be renamed here");
        if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
        return RelativePath(to);
    }

    public void Delete(string path)
    {
        string full = FullPath(path);
        if (full == Folder) throw new InvalidOperationException("The project folder cannot be deleted here");
        if (Directory.Exists(full)) Directory.Delete(full, recursive: true); else File.Delete(full);
    }

    // With a manifest: its explicit source and A78 output win.
    // Without: build the active recognized source, or the unique discovered source.

    public BuildReport Build(string? activeFile)
    {
        return new ProjectCompiler().Build(this, activeFile);
    }
}
