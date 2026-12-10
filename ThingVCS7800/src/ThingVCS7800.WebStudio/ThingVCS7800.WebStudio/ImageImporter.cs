using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.WebStudio;

public sealed class ImageImporter
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public string Import(Project project, string folder, string name, byte[] bytes)
    {
        if (name != Path.GetFileName(name) || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Import a PNG file with a plain file name");
        Project.ValidName(name);
        if (bytes.Length is 0 or > MaxBytes) throw new InvalidDataException("PNG import limit is 4 MiB");
        // Validate and decode before any file is created; original PNG bytes are preserved.
        _ = Png.Read(bytes);
        string path = string.IsNullOrEmpty(folder) ? name : folder.Replace('\\', '/') + "/" + name;
        string full = project.FullPath(path);
        if (!Directory.Exists(Path.GetDirectoryName(full))) throw new DirectoryNotFoundException("Select an existing project folder");
        using (var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write)) output.Write(bytes);
        return project.RelativePath(full);
    }
}
