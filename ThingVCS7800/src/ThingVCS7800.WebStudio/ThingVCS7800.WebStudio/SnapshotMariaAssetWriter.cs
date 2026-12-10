using System.Text;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.WebStudio;

public sealed class SnapshotMariaAsset
{
    public string Json { get; set; } = "";
}
public sealed class SnapshotMariaExtraction
{
    public List<SnapshotMariaAsset> Assets { get; set; } = [];
    public string Report { get; set; } = "";
}
public sealed record SnapshotMariaSaved(IReadOnlyList<string> Assets, string ReportPath);

// Browser-derived payload is untrusted: validate all assets before creating any output.
public static class SnapshotMariaAssetWriter
{
    public static SnapshotMariaSaved Save(Project project, SnapshotMariaExtraction extraction)
    {
        if (extraction.Assets is null || extraction.Assets.Count > 16 || extraction.Report is null || extraction.Report.Length > 16384)
            throw new InvalidDataException("Oversized snapshot extraction");
        var encoded = new List<byte[]>();
        int graphicsBytes = 0;
        foreach (var asset in extraction.Assets)
        {
            if (asset?.Json is null || asset.Json.Length > 8192) throw new InvalidDataException("Invalid snapshot asset payload");
            var tiles = MariaTileSet.Parse(asset.Json);
            if (tiles.Tiles.Count > 32 || tiles.Columns != tiles.Tiles.Count || tiles.Cells is not null || tiles.Indirect || tiles.Palettes is null)
                throw new InvalidDataException("Snapshot assets must be one direct eight-row object with captured palettes");
            graphicsBytes += tiles.Tiles.Count * 8;
            if (graphicsBytes > 4096) throw new InvalidDataException("Snapshot graphics byte bound exceeded");
            encoded.Add(Encoding.UTF8.GetBytes(tiles.Json()));
        }
        string prefix = $"captures/snapshot-maria-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}";
        var paths = new List<string>();
        for (int i = 0; i < encoded.Count; i++) paths.Add($"{prefix}-{i + 1:D2}.maria.json");
        string reportPath = prefix + ".report.txt";
        string report = extraction.Report + "\n\nSaved assets:\n" + string.Join('\n', paths);
        Directory.CreateDirectory(Path.GetDirectoryName(project.FullPath(reportPath))!);
        var created = new List<string>();
        try
        {
            for (int i = 0; i < paths.Count; i++) WriteNew(paths[i], encoded[i]);
            WriteNew(reportPath, Encoding.UTF8.GetBytes(report));
        }
        catch
        {
            // Roll back only files successfully created by this invocation, never existing files.
            foreach (string path in created) File.Delete(project.FullPath(path));
            throw;
        }
        return new(paths, reportPath);

        void WriteNew(string path, byte[] bytes)
        {
            using var file = new FileStream(project.FullPath(path), FileMode.CreateNew, FileAccess.Write);
            created.Add(path);
            file.Write(bytes);
        }
    }
}
