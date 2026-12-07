using Bunit;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaPalettePickerTests
{
    [Fact]
    public void PickerHas256ColorsAndReportsTheSelectedByte()
    {
        using var context = new BunitContext();
        byte? selected = null;
        bool closed = false;
        var cut = context.Render<MariaPalettePicker>(p => p.Add(x => x.Selected, (byte)0x86)
            .Add(x => x.OnSelect, (byte value) => selected = value).Add(x => x.OnClose, () => closed = true));
        Assert.Equal(256, cut.FindAll("button[aria-label]").Count);
        cut.Find("button[aria-label='Atari color FF']").Click();
        Assert.Equal((byte)255, selected);
        cut.FindAll("button").First(b => b.TextContent == "Close").Click();
        Assert.True(closed);
        Assert.Contains("approximate", cut.Markup);
    }
}
