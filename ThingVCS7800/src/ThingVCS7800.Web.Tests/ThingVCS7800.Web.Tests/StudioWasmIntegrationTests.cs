using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class StudioWasmIntegrationTests
{
    sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        public BunitContext Context { get; } = new();
        public BunitJSModuleInterop Editor { get; }
        public Fixture(bool published)
        {
            Directory.CreateDirectory(Path.Combine(Root, "projects/test"));
            File.WriteAllBytes(Path.Combine(Root, "projects/test/game.a78"), [1, 2, 3]);
            string site = Path.Combine(Root, "site");
            if (published)
            {
                Directory.CreateDirectory(site);
                File.WriteAllText(Path.Combine(site, "index.html"), "published computer");
            }
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Studio:ProjectsFolder"] = Path.Combine(Root, "projects")
            }).Build();
            Context.Services.AddSingleton(new ProjectStore(config));
            Context.Services.AddSingleton(new WebComputerSite(site));
            Context.Services.AddSingleton<CaptureWriter>();
            Context.Services.AddSingleton<ImageImporter>();
            Context.Services.AddSingleton<ProjectCompiler>();
            Context.Services.AddSingleton(new ThingVCS7800.WebStudio.Assistant.AssistantSettings(config));
            Context.Services.AddSingleton<MariaImageConverter>();
            Context.Services.AddSingleton<MariaPreviewBuilder>();
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = Context.JSInterop.SetupModule("./js/editor.js");
            Editor = module.SetupModule("create", _ => true);
            Editor.Setup<int>("snapshotRam", _ => true).SetResult(65536);
            var memory = Context.JSInterop.SetupModule("./js/memory-view.js");
            memory.SetupModule("create", _ => true);
        }
        public void Dispose()
        {
            Context.Dispose();
            Directory.Delete(Root, true);
        }
    }

    [Fact]
    public void MissingPublishShowsExactCommandWithoutServerIframe()
    {
        using var fixture = new Fixture(false);
        var page = fixture.Context.Render<ProjectPage>(parameters => parameters.Add(p => p.Name, "test"));
        page.Find("div[title^='The Atari 7800 is off']").Click();
        Assert.Empty(page.FindAll("iframe#computer"));
        Assert.Contains("is not published", page.Markup);
        Assert.Contains("dotnet publish ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer -c Release", page.Markup);
        Assert.DoesNotContain("server-side emulation", page.Markup);
    }

    [Fact]
    public void PublishedComputerUsesSameOriginEmbeddedUrl()
    {
        using var fixture = new Fixture(true);
        var page = fixture.Context.Render<ProjectPage>(parameters => parameters.Add(p => p.Name, "test"));
        page.Find("div[title^='The Atari 7800 is off']").Click();
        Assert.Equal("computer/?embedded", page.Find("iframe#computer").GetAttribute("src"));
    }

    [Fact]
    public async Task RunPassesNameAndBinaryBytesRatherThanBase64()
    {
        using var fixture = new Fixture(true);
        var page = fixture.Context.Render<ProjectPage>(parameters => parameters.Add(p => p.Name, "test"));
        await page.InvokeAsync(() => page.Instance.RunAsync("game.a78"));
        var call = Assert.Single(fixture.Editor.Invocations, invocation => invocation.Identifier == "run");
        Assert.Equal("game.a78", call.Arguments[0]);
        Assert.Equal(new byte[] { 1, 2, 3 }, Assert.IsType<byte[]>(call.Arguments[1]));
    }

    [Fact]
    public async Task ClosedOwnWindowRestoresEmbeddedComputer()
    {
        using var fixture = new Fixture(true);
        var page = fixture.Context.Render<ProjectPage>(parameters => parameters.Add(p => p.Name, "test"));
        page.Find("div[title^='The Atari 7800 is off']").Click();
        page.Find("button[title='Move the Atari 7800 to a window of its own']").Click();
        Assert.Empty(page.FindAll("iframe#computer"));
        await page.InvokeAsync(page.Instance.ComputerWindowClosed);
        Assert.Single(page.FindAll("iframe#computer"));
    }

    [Fact]
    public void BrowserMemoryAcknowledgementMountsViewerWithoutServerSnapshotArray()
    {
        using var fixture = new Fixture(true);
        var page = fixture.Context.Render<ProjectPage>(parameters => parameters.Add(p => p.Name, "test"));
        page.Find("div[title^='The Atari 7800 is off']").Click();
        page.FindAll("button").Single(button => button.TextContent.Contains("Memory")).Click();
        page.Find("button[title='Take the memory of the running Atari 7800 again']").Click();
        Assert.Single(fixture.Editor.Invocations, invocation => invocation.Identifier == "snapshotRam");
        Assert.Contains("snapshot of", page.Markup);
    }
}
