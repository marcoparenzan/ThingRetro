using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.Web;

namespace ThingVCS7800.Web.Tests;

public sealed class AtariBrandingTests
{
    [Fact]
    public void ComputerShowsAtariBrandingAndNoCommodorePeripherals()
    {
        using var context = new BunitContext();
        context.Services.AddScoped<WebSession>();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var module = context.JSInterop.SetupModule("./_content/ThingVCS7800.Web/monitor.js");
        module.SetupModule("create", _ => true);
        var cut = context.Render<ComputerSurface>();
        Assert.Equal("ThingVCS7800", cut.Find("header img").GetAttribute("alt"));
        Assert.EndsWith("thingvcs7800-logo.svg", cut.Find("header img").GetAttribute("src"));
        foreach (string forbidden in new[] { "1541", "1581", "Disk .d64", "Tape .tap", "Printer", "KERNAL", "RUN/STOP" }) Assert.DoesNotContain(forbidden, cut.Markup);
        Assert.Empty(cut.FindAll("#drive, #drive81, #printer, #tape, #disk"));
        Assert.Contains("Ctrl / Shift", cut.Markup);
    }
}
