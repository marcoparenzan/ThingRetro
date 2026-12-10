using System.Text.Json;

namespace ThingVCS7800.BrowserCheck.Tests;

public sealed class SnapshotAcceptanceTests : IDisposable
{
    readonly string project = Path.Combine(Path.GetTempPath(), "browsercheck-validation-" + Guid.NewGuid().ToString("N"));
    const string Asset = "captures/snapshot.maria.json";
    const string Report = "captures/snapshot.report.txt";
    const string ReportText = "Snapshot-derived\nBest effort\nExported 1 assets / 8 graphics bytes\nexpanded to direct graphics\n" + Asset;

    public SnapshotAcceptanceTests() => Directory.CreateDirectory(Path.Combine(project, "captures"));

    [Theory]
    [InlineData("Projects")]
    [InlineData("acceptance-projects-not-a-guid")]
    [InlineData("acceptance-projects-")]
    public void RejectsNonSmokeDirectories(string name) => Assert.Throws<ArgumentException>(() => SnapshotExportScenario.ValidateIsolation(Path.Combine(project, name)));

    [Fact]
    public void AcceptsSmokeGuidDirectory() => SnapshotExportScenario.ValidateIsolation(Path.Combine(project, "acceptance-projects-" + Guid.NewGuid().ToString("N")));

    [Fact]
    public void AcceptsByteExactAssetAndProvenanceReport()
    {
        Save(SnapshotExportScenario.Tile, ReportText);
        SnapshotExportScenario.ValidateFiles(project, Asset, Report);
    }

    [Fact]
    public void RejectsChangedCapturedBytes()
    {
        byte[] bytes = [.. SnapshotExportScenario.Tile]; bytes[0] ^= 1;
        Save(bytes, ReportText);
        Assert.Throws<InvalidDataException>(() => SnapshotExportScenario.ValidateFiles(project, Asset, Report));
    }

    [Fact]
    public void RejectsMissingReportProvenance()
    {
        Save(SnapshotExportScenario.Tile, "Best effort");
        Assert.Throws<InvalidDataException>(() => SnapshotExportScenario.ValidateFiles(project, Asset, Report));
    }

    [Fact]
    public void RejectsPathEscape()
    {
        Save(SnapshotExportScenario.Tile, ReportText);
        Assert.Throws<InvalidDataException>(() => SnapshotExportScenario.ValidateFiles(project, "../outside.maria.json", Report));
    }

    [Fact]
    public void RejectsMissingRealFiles() => Assert.Throws<FileNotFoundException>(() => SnapshotExportScenario.ValidateFiles(project, Asset, Report));

    [Fact]
    public void RejectsChangedPaletteLatches()
    {
        Save(SnapshotExportScenario.Tile, ReportText, [0, 0x37, 0x86, 0xCE]);
        Assert.Throws<InvalidDataException>(() => SnapshotExportScenario.ValidateFiles(project, Asset, Report));
    }

    void Save(byte[] tile, string report, byte[]? palette = null)
    {
        File.WriteAllText(Path.Combine(project, Asset), JsonSerializer.Serialize(new
        {
            version = 2, Mode = "160A", Columns = 1,
            Tiles = new[] { Convert.ToBase64String(tile) },
            Palettes = Enumerable.Repeat(Convert.ToBase64String(palette ?? [0, 0x36, 0x86, 0xCE]), 8).ToArray()
        }));
        File.WriteAllText(Path.Combine(project, Report), report);
    }

    public void Dispose() => Directory.Delete(project, true);
}
