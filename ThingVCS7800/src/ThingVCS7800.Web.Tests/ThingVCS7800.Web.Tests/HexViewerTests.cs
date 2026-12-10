using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class HexViewerTests
{
    [Fact]
    public void A78IsInspectedWithoutInvokingStrictCartridgeLoader()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            byte[] bytes = new byte[128 + 16384];
            bytes[0] = 1;
            System.Text.Encoding.ASCII.GetBytes("ATARI7800").CopyTo(bytes, 1);
            bytes[53] = 0xFF; bytes[54] = 0xFF;
            File.WriteAllBytes(Path.Combine(folder, "unknown.a78"), bytes);
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var cut = context.Render<HexViewer>(p => p.Add(x => x.Project, new Project("test", folder)).Add(x => x.Path, "unknown.a78").Add(x => x.Visible, true));
            Assert.Contains("A78 v1, flags $FFFF", cut.Markup);
            Assert.Contains("1 ROM segments", cut.Markup);
            Assert.Contains("16512 bytes", cut.Markup);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void PrgExtensionDoesNotInventACommodoreLoadAddress()
    {
        string folder = Path.Combine(@"D:\Dev\BuildArtifacts\tmp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "data.prg"), [0x01, 0x08, 0xA5]);
            using var context = new BunitContext();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var cut = context.Render<HexViewer>(p => p
                .Add(x => x.Project, new Project("test", folder))
                .Add(x => x.Path, "data.prg")
                .Add(x => x.Visible, true));
            Assert.Contains("3 bytes", cut.Markup);
            Assert.DoesNotContain("loaded at", cut.Markup);
            Assert.DoesNotContain("load address byte", cut.Markup);
            Assert.Equal("offset", cut.Find("input").GetAttribute("placeholder"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void MissingFileIsShownAsAnErrorInsteadOfThrowing()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = context.Render<HexViewer>(p => p.Add(x => x.Project, new Project("test", Path.GetTempPath())).Add(x => x.Path, Guid.NewGuid()+".bin").Add(x => x.Visible, true));
        Assert.Contains("text-red-300", cut.Markup);
        Assert.Contains("0 bytes", cut.Markup);
    }
}
