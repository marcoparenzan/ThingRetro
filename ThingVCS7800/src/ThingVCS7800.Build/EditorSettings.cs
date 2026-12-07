using System.Text.Json;
using System.Text.RegularExpressions;

namespace ThingVCS7800.WebStudio;

/// <summary>Assembly filename conventions shared by builds and the Studio editor.</summary>
public sealed class EditorSettings
{
    public static EditorSettings Default { get; } = new([".asm", ".s", ".a65"], null);
    public IReadOnlyList<string> SourceExtensions { get; }
    public string? StartupFile { get; }

    EditorSettings(string[] extensions, string? startupFile)
    {
        SourceExtensions = Array.AsReadOnly(extensions);
        StartupFile = startupFile;
    }

    public bool IsSource(string path) => SourceExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public bool IsText(string path) => IsSource(path) || new[] { ".bas", ".inc", ".json", ".md", ".txt" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public string Language(string path) => Path.GetExtension(path).Equals(".bas", StringComparison.OrdinalIgnoreCase) ? "plaintext"
        : IsSource(path) || Path.GetExtension(path).Equals(".inc", StringComparison.OrdinalIgnoreCase) ? "asm6502"
        : Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) ? "json" : "plaintext";

    public static EditorSettings FromManifest(JsonElement root)
    {
        if (!root.TryGetProperty("editor", out var editor)) return Default;
        if (editor.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Manifest editor: expected object");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in editor.EnumerateObject())
            if (!seen.Add(property.Name) || property.Name is not ("sourceExtensions" or "startupFile"))
                throw new InvalidDataException("Manifest editor: unknown or duplicate setting " + property.Name);
        string[] extensions = Default.SourceExtensions.ToArray();
        if (editor.TryGetProperty("sourceExtensions", out var items))
        {
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() is < 1 or > 16)
                throw new InvalidDataException("Manifest editor.sourceExtensions: expected 1–16 extensions");
            extensions = items.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()! : "").ToArray();
            if (extensions.Any(extension => !Regex.IsMatch(extension, @"^\.[A-Za-z][A-Za-z0-9]{0,15}$")) || extensions.Distinct(StringComparer.OrdinalIgnoreCase).Count() != extensions.Length)
                throw new InvalidDataException("Manifest editor.sourceExtensions: use distinct dotted extensions such as .asm or .s");
            extensions = extensions.Select(extension => extension.ToLowerInvariant()).ToArray();
        }
        string? startup = null;
        if (editor.TryGetProperty("startupFile", out var file))
        {
            startup = file.ValueKind == JsonValueKind.String ? file.GetString()!.Replace('\\', '/') : "";
            if (string.IsNullOrWhiteSpace(startup) || startup.StartsWith('/') || startup.Contains(':') || startup.Split('/').Any(part => part is "" or "." or ".." || part.IndexOfAny(['\0', '*', '?', '"', '<', '>', '|']) >= 0))
                throw new InvalidDataException("Manifest editor.startupFile: expected a confined relative file path");
        }
        var settings = new EditorSettings(extensions, startup);
        if (startup is not null && !settings.IsText(startup)) throw new InvalidDataException("Manifest editor.startupFile: expected a text or recognized source file");
        return settings;
    }

    public static EditorSettings Load(IProjectFiles project)
    {
        if (!File.Exists(project.FullPath(Project.ManifestName))) return Default;
        string manifest = project.ReadText(Project.ManifestName);
        if (manifest.Length > 8192) throw new InvalidDataException("Manifest exceeds 8 KiB");
        ManifestSchema.Validate(manifest);
        using var document = JsonDocument.Parse(manifest);
        var settings = FromManifest(document.RootElement);
        if (settings.StartupFile is { } path && !File.Exists(project.FullPath(path)))
            throw new InvalidDataException("Manifest editor.startupFile does not exist: " + path);
        return settings;
    }

    public string SelectSource(IProjectFiles project, string? activeFile)
    {
        if (activeFile is not null && IsSource(activeFile))
        {
            string path = project.RelativePath(project.FullPath(activeFile));
            if (!File.Exists(project.FullPath(path))) throw new InvalidDataException("Active source does not exist: " + path);
            return path;
        }
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden, IgnoreInaccessible = false };
        var sources = Directory.EnumerateFiles(project.FullPath("."), "*", options)
            .Select(project.RelativePath).Where(path => !path.Split('/').Any(part => part.StartsWith('.')) && IsSource(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        return sources.Length switch
        {
            1 => sources[0],
            0 => throw new InvalidDataException("No recognized source found. Open a source file or specify source in thingvcs7800.json."),
            _ => throw new InvalidDataException("Ambiguous source selection: " + string.Join(", ", sources) + ". Open the intended source or specify source in thingvcs7800.json.")
        };
    }
}
