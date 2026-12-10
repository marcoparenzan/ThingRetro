using Bunit;
using ThingVCS7800.WebStudio.Components.Memory;

namespace ThingVCS7800.Web.Tests;

public sealed class MemoryDumpInspectionTests
{
    [Fact]
    public void KeepsGeometryAndByteControlsWhileOfferingAtariInspection()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = context.Render<MemoryDump>(p => p.Add(x => x.Active, true));
        Assert.Contains("w-64", cut.Find("aside").ClassName);
        Assert.Contains("min-h-0", cut.Find("div").ClassName);
        Assert.Equal(4, cut.Find("select[aria-label='MARIA inspection']").Children.Length);
        Assert.DoesNotContain("PETSCII", cut.Markup);
        Assert.DoesNotContain("VIC", cut.Markup);
        Assert.False(cut.Find("button").HasAttribute("disabled"));
        cut.Find("select[aria-label='MARIA inspection']").Change("palettes");
        Assert.Contains("Detached MARIA register latches", cut.Markup);
        Assert.True(cut.Find("button").HasAttribute("disabled"));
        cut.Find("select[aria-label='MARIA inspection']").Change("dll");
        Assert.Equal("312", cut.Find("input[aria-label='DLL scanline budget']").GetAttribute("max"));
        Assert.Contains("64 objects", cut.Markup);
        cut.Find("select[aria-label='MARIA inspection']").Change("graphics");
        Assert.Equal(6, cut.Find("select[aria-label='Graphics mode']").Children.Length);
        cut.Find("select[aria-label='Graphics mode']").Change("320D");
        cut.Find("input[aria-label='Graphics stride']").Change(-256);
        Assert.Equal("320D", cut.Find("select[aria-label='Graphics mode']").GetAttribute("value"));
        Assert.Contains("unavailable, not zero", cut.Markup);
        cut.Find("select[aria-label='MARIA inspection']").Change("bytes");
        Assert.False(cut.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void HiddenViewRetainsControlsAndDoesNotReadIo()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = context.Render<MemoryDump>();
        Assert.Contains("hidden", cut.Find("div").ClassName);
        Assert.Contains("I/O and unknown chips are unavailable", cut.Markup);
        Assert.Empty(context.JSInterop.Invocations);
    }
}
