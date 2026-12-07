using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class CaptureTests
{
    static string Image(int width = 320) => "data:image/png;base64," + Convert.ToBase64String(Png.Write(new RgbImage(width, 242)));

    [Fact]
    public void CaptureSavesExactPngWithUniqueNames()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("capture", folder);
            var writer = new CaptureWriter();
            string data = Image();
            var a = writer.Save(project, data);
            var b = writer.Save(project, data);
            Assert.NotEqual(a.RelativePath, b.RelativePath);
            Assert.StartsWith("captures/", a.RelativePath);
            Assert.Equal(Convert.FromBase64String(data.Split(',')[1]), project.ReadBytes(a.RelativePath));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("data:image/png;base64,invalid")]
    [InlineData("data:text/html;base64,AAAA")]
    public void InvalidCaptureDoesNotCreateFiles(string data)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Assert.Throws<InvalidDataException>(() => new CaptureWriter().Save(new Project("test", folder), data));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void UnexpectedDimensionsAreRejected() => Assert.Throws<InvalidDataException>(() => new CaptureWriter().Save(new Project("test", Path.GetTempPath()), Image(1)));

    [Fact]
    public async Task PanelShowsCaptureAndClearsPreviewList()
    {
        using var context = new BunitContext();
        int requested = 0;
        string? opened = null;
        var cut = context.Render<CapturePanel>(p => p.Add(x => x.Visible, true).Add(x => x.OnCapture, () => requested++).Add(x => x.OnOpen, path => opened = path));
        cut.FindAll("button").Single(b => b.TextContent.Contains("Capture")).Click();
        Assert.Equal(1, requested);
        await cut.InvokeAsync(() => cut.Instance.Add(new ScreenCapture("test.png", "captures/test.png", Image(), 320, 242)));
        Assert.Single(cut.FindAll("img"));
        cut.FindAll("button").Single(b => b.TextContent == "test.png").Click();
        Assert.Equal("captures/test.png", opened);
        Assert.Equal("test.png", cut.Find("a[download]").GetAttribute("download"));
        cut.FindAll("button").Single(b => b.TextContent == "Clear").Click();
        Assert.Empty(cut.FindAll("img"));
    }
}
