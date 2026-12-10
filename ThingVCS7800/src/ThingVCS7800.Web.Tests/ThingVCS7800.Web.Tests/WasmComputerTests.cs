using Bunit;
using AtariApp = ThingVCS7800.WebComputer.App;

namespace ThingVCS7800.Web.Tests;

public sealed class WasmComputerTests
{
    static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ThingRetro.slnx")))
                directory = directory.Parent;
            return directory?.FullName ?? throw new DirectoryNotFoundException();
        }
    }

    [Fact]
    public void ActualWasmPageRetainsOriginalMonitorLayoutWithoutCommodoreDevices()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var module = context.JSInterop.SetupModule("./js/computer.js");
        var controller = module.SetupModule("create", _ => true);
        controller.Setup<string>("status", _ => true).SetResult("Ready");
        var page = context.Render<AtariApp>();
        Assert.Equal("ThingVCS7800", page.Find("header img").GetAttribute("alt"));
        Assert.Equal("320", page.Find("canvas#screen").GetAttribute("width"));
        Assert.Equal("242", page.Find("canvas#screen").GetAttribute("height"));
        Assert.Single(page.FindAll("main > nav"));
        Assert.Contains("Ready", page.Markup);
        Assert.Empty(page.FindAll("#drive, #disk, #tape, #printer"));
        Assert.Equal(2, page.FindAll("select[id^='joystick-']").Count);
        Assert.Single(page.FindAll("#sound"));
    }

    [Fact]
    public void PauseButtonUsesThePerInstanceBrowserController()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var module = context.JSInterop.SetupModule("./js/computer.js");
        var controller = module.SetupModule("create", _ => true);
        controller.Setup<string>("status", _ => true).SetResult("Paused");
        var page = context.Render<AtariApp>();
        page.FindAll("button").Single(button => button.TextContent == "Pause emulation").Click();
        Assert.Contains(page.FindAll("button"), button => button.TextContent == "Resume");
        var invocation = Assert.Single(controller.Invocations, call => call.Identifier == "pause");
        Assert.Equal(true, invocation.Arguments[0]);
    }

    [Fact]
    public void WasmStylesheetIsCopiedByteForByteFromThing64()
    {
        string original = Path.Combine(Root, "Thing64/src/Thing64.WebComputer/wwwroot/css/app.css");
        string port = Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer/wwwroot/css/app.css");
        Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(port));
    }

    [Fact]
    public void AudioWorkletBodyIsOriginalExceptProcessorName()
    {
        string original = File.ReadAllText(Path.Combine(Root, "Thing64/src/Thing64.WebComputer/wwwroot/js/audio-worklet.js"));
        string port = File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer/wwwroot/js/audio-worklet.js"));
        Assert.Equal(original[(original.IndexOf('\n') + 1)..].Replace("\r\n", "\n"),
            port[(port.IndexOf('\n') + 1)..].Replace("thingvcs7800-speaker", "thing64-speaker").Replace("\r\n", "\n"));
    }

    [Fact]
    public void BrowserModuleGuardsPeerAndOriginAndDisposesListeners()
    {
        string js = File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer/wwwroot/js/computer.js"));
        Assert.Contains("event.origin !== location.origin || event.source !== this.host", js);
        Assert.Contains("export class ComputerController", js);
        Assert.Contains("this.listeners.abort()", js);
        Assert.Contains("cancelAnimationFrame", js);
        Assert.Contains("getInt16(i * 2, true)", js);
        Assert.DoesNotContain("thing64.sound", js);
    }
}
