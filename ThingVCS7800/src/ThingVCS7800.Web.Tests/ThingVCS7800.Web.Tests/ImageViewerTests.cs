using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class ImageViewerTests
{
    [Fact]
    public void PictureStructureAndBytesUseOriginalTabs()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "test.png"), Png.Write(new RgbImage(1, 1, [0xFF123456])));
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var cut = context.Render<ImageViewer>(p => p.Add(x => x.Project, new Project("test", folder)).Add(x => x.Path, "test.png").Add(x => x.Visible, true));
            Assert.StartsWith("data:image/png;base64,", cut.Find("img").GetAttribute("src"));
            Assert.False(cut.FindAll("button").Single(b => b.TextContent.Contains("Make Atari")).HasAttribute("disabled"));
            cut.FindAll("button").Single(b => b.TextContent == "Structure").Click();
            Assert.Contains("IHDR", cut.Markup);
            Assert.Contains("1x1", cut.Markup);
            cut.FindAll("button").Single(b => b.TextContent == "Bytes").Click();
            Assert.Single(cut.FindComponents<HexViewer>());
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void PngPixelsRoundTrip() => Assert.Equal(new uint[] { 0xFF123456, 0x80112233 }, Png.Read(Png.Write(new RgbImage(2, 1, [0xFF123456, 0x80112233]))).Pixels);

    [Fact]
    public void TruncatedChunkIsRejected()
    {
        var bytes = Png.Write(new RgbImage(1, 1));
        Array.Resize(ref bytes, 20);
        Assert.Throws<InvalidDataException>(() => Png.Read(bytes));
    }
}
