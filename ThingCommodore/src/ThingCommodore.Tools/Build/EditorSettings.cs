using System.Text.Json;
using System.Text.RegularExpressions;

namespace ThingCommodore.Build;

/// <summary>Assembly filename conventions; editor settings never select or reorder build outputs.</summary>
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

    // Keep the existing ACME .a alias and BASIC handling independent of assembly conventions.
    public bool IsSource(string path) => Path.GetExtension(path).Equals(".a", StringComparison.OrdinalIgnoreCase)
        || SourceExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public bool IsBuildSource(string path) => IsSource(path) || Path.GetExtension(path).Equals(".bas", StringComparison.OrdinalIgnoreCase);
    public bool IsText(string path) => IsSource(path) || new[] { ".bas", ".inc", ".json", ".md", ".txt", ".cfg" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    public string Language(string path) => Path.GetExtension(path).Equals(".bas", StringComparison.OrdinalIgnoreCase) ? "plaintext"
        : IsSource(path) || Path.GetExtension(path).Equals(".inc", StringComparison.OrdinalIgnoreCase) ? "asm6502"
        : Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) ? "json"
        : Path.GetExtension(path).Equals(".md", StringComparison.OrdinalIgnoreCase) ? "markdown" : "plaintext";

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

    public void ValidateStartupFile(string folder)
    {
        if (StartupFile is { } path && !File.Exists(Path.Combine(folder, path)))
            throw new InvalidDataException("Manifest editor.startupFile does not exist: " + path);
    }
}
