using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaTileTests
{
    [Fact]
    public void EveryByteRoundTripsThrough160APixels()
    {
        for (int b = 0; b < 256; b++)
        {
            byte[] tile = Enumerable.Repeat((byte)b, 8).ToArray();
            Assert.Equal(tile, MariaTileSet.Encode(MariaTileSet.Decode(tile)));
        }
        Assert.Equal(new[] { 0, 1, 2, 3 }, MariaTileSet.Decode([0x1B, 0, 0, 0, 0, 0, 0, 0])[..4]);
    }
    [Theory]
    [InlineData("mirror")]
    [InlineData("flip")]
    [InlineData("invert")]
    public void TransformTwiceRestoresPixels(string operation)
    {
        int[] pixels = Enumerable.Range(0, 32).Select(i => i % 4).ToArray();
        Assert.Equal(pixels, MariaTileSet.Transform(MariaTileSet.Transform(pixels, operation), operation));
    }
    [Fact]
    public void SlideWrapsAndFillStopsAtOtherColors()
    {
        int[] pixels = new int[32]; pixels[0] = 2;
        Assert.Equal(2, MariaTileSet.Transform(pixels, "slide", -1)[3]);
        for (int y = 0; y < 8; y++) pixels[y * 4 + 2] = 1;
        MariaTileSet.Fill(pixels, 0, 7, 3);
        Assert.Equal(3, pixels[28]); Assert.Equal(0, pixels[31]); Assert.Equal(1, pixels[30]);
    }
    [Fact]
    public void InvalidSetIsRejected() => Assert.Throws<InvalidDataException>(() => new MariaTileSet { Tiles = [new byte[7]] }.Json());
    [Fact]
    public async Task EditorMirrorsUndoesAndSavesJsonAndAssembly()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("test", folder);
            project.WriteText("test.maria.json", new MariaTileSet { Tiles = [[0x1B, 0, 0, 0, 0, 0, 0, 0]] }.Json());
            using var context = new BunitContext();
            var cut = context.Render<MariaTileEditor>(p => p.Add(x => x.Project, project).Add(x => x.File, "test.maria.json").Add(x => x.Visible, true));
            cut.FindAll("button").Single(b => b.TextContent.Contains("Mirror")).Click();
            cut.FindAll("button").Single(b => b.TextContent.Contains("Undo")).Click();
            // Save called by the existing project Save action, not a new toolbar.
            await cut.InvokeAsync(() => cut.Instance.Save());
            Assert.Equal((byte)0x1B, MariaTileSet.Parse(project.ReadText("test.maria.json")).Tiles[0][0]);
            Assert.Contains(".byte $1B", project.ReadText("test.inc"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
