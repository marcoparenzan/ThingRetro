using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.WebStudio;

public sealed record ScreenCapture(string Name, string RelativePath, string DataUrl, int Width, int Height);

// Saves the displayed monitor image, not inferred MARIA character/tile data.
public sealed class CaptureWriter
{
    const string Prefix = "data:image/png;base64,";
    public ScreenCapture Save(Project project, string dataUrl)
    {
        if (!dataUrl.StartsWith(Prefix, StringComparison.Ordinal) || dataUrl.Length > 700_000)
            throw new InvalidDataException("Invalid or oversized monitor capture");
        byte[] png;
        try { png = Convert.FromBase64String(dataUrl[Prefix.Length..]); }
        catch (FormatException ex) { throw new InvalidDataException("Invalid capture encoding", ex); }
        var image = Png.Read(png);
        if (image.Width != 320 || image.Height is < 1 or > 312)
            throw new InvalidDataException("Capture dimensions do not match the Atari monitor");
        string name = $"screen-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.png";
        string relative = "captures/" + name;
        string full = project.FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using (var file = new FileStream(full, FileMode.CreateNew, FileAccess.Write)) file.Write(png);
        return new(name, relative, Prefix + Convert.ToBase64String(png), image.Width, image.Height);
    }
}
