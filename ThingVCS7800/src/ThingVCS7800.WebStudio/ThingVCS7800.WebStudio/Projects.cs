using ThingMOS.Asm;


namespace ThingVCS7800.WebStudio;

// The projects of the studio: one folder each under the projects folder (Studio:ProjectsFolder in appsettings.json),
// with the sources, build manifest thingvcs7800.json, MARIA assets and built A78 cartridges.
// Ordinary folders are edited in place; point Studio:ProjectsFolder at their parent, or use OpenFolder.
public sealed class ProjectStore(IConfiguration configuration)
{
    public string Root { get; } = Path.GetFullPath(configuration["Studio:ProjectsFolder"] is { Length: > 0 } folder
        ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ThingVCS7800", "Projects"));

    Dictionary<string, string> Registrations()
    {
        string path = Path.Combine(Root, ".external-projects.json");
        return File.Exists(path) ? System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))! : new();
    }

    // Explicit local server folder registration; never copies or builds files.
    public Project ImportFolder(string name, string folder, string? source)
    {
        name = Project.ValidName(name);
        var project = OpenFolder(folder);
        var entries = Registrations();
        if (entries.ContainsKey(name) || Directory.Exists(Path.Combine(Root, name))) throw new IOException("Project name already exists");
        if (!string.IsNullOrWhiteSpace(source))
        {
            source = project.RelativePath(project.FullPath(source));
            if (!File.Exists(project.FullPath(source))) throw new IOException("Source file does not exist");
            if (!EditorSettings.Default.IsSource(source)) throw new ArgumentException("Choose an assembly source (.asm, .s, .a65)");
            string manifest = project.FullPath(Project.ManifestName);
            if (File.Exists(manifest)) throw new IOException("Manifest already exists: leave Source empty to keep its configuration");
            using var stream = new FileStream(manifest, FileMode.CreateNew, FileAccess.Write);
            System.Text.Json.JsonSerializer.Serialize(stream, new { target = "Atari7800", source, output = "game.a78", editor = new { startupFile = source } });
        }
        Directory.CreateDirectory(Root);
        entries.Add(name, project.Folder);
        string registry = Path.Combine(Root, ".external-projects.json");
        string temporary = registry + ".tmp";
        File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(entries));
        File.Move(temporary, registry, true);
        return new Project(name, project.Folder);
    }

    // Most recently changed first
    public IReadOnlyList<ProjectSummary> List()
    {
        Directory.CreateDirectory(Root);
        return new DirectoryInfo(Root).EnumerateDirectories()
            .Where(d => !d.Name.StartsWith('.'))
            .Select(d => new ProjectSummary(d.Name, LastChange(d), File.Exists(Path.Combine(d.FullName, Project.ManifestName))))
            .Concat(Registrations().Where(p => Directory.Exists(p.Value)).Select(p => new ProjectSummary(p.Key, LastChange(new DirectoryInfo(p.Value)), File.Exists(Path.Combine(p.Value, Project.ManifestName)))))
            .OrderByDescending(p => p.Changed)
            .ToList();
    }

    static DateTime LastChange(DirectoryInfo folder) =>
        folder.EnumerateFiles("*", SearchOption.AllDirectories).Select(f => f.LastWriteTime).DefaultIfEmpty(folder.LastWriteTime).Max();

    public Project Open(string name)
    {
        name = Project.ValidName(name);
        string folder = Registrations().GetValueOrDefault(name) ?? Path.Combine(Root, name);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException($"There is no project {name}");
        return new Project(name, folder);
    }

    // Explicit trusted server-side API; browser project names still go through Open's confined root.
    public Project OpenFolder(string folder)
    {
        string full = Path.GetFullPath(folder);
        if (!Directory.Exists(full)) throw new DirectoryNotFoundException($"There is no project folder {folder}");
        return new Project(new DirectoryInfo(full).Name, full);
    }

    // A new project: main.asm, a small program that starts with RUN, and the manifest that builds it
    public Project Create(string name, string template = "Empty")
    {
        string folder = Path.Combine(Root, Project.ValidName(name));
        if (Directory.Exists(folder)) throw new IOException($"The project {name} already exists");
        var files = Templates.Create(name, template);
        Directory.CreateDirectory(folder);
        foreach (var file in files) File.WriteAllText(Path.Combine(folder, file.Key), file.Value);
        return new Project(name, folder);
    }
}

