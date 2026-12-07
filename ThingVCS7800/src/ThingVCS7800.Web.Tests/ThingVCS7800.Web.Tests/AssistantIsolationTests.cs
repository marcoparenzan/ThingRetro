#if !RALFAI_ASSISTANT
using Bunit;
using Microsoft.Extensions.Configuration;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Assistant;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class AssistantIsolationTests
{
    sealed class Host : IStudioHost
    {
        public Task RunAsync(string path) => Task.CompletedTask;
        public Task FilesChangedAsync(IReadOnlyCollection<string> paths) => Task.CompletedTask;
        public Task<bool> HasUnsavedChangesAsync(string path) => Task.FromResult(false);
    }
    [Fact]
    public void DefaultStudioHasNoRalfAiOrImageSharpAssemblyReferences()
    {
        var references = typeof(Project).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(references, a => a.Name?.StartsWith("RalfAI") == true || a.Name?.StartsWith("SixLabors") == true);
    }
    [Fact]
    public void ConfigurationCannotEnableExcludedAssistant()
    {
        string configFile = Path.GetTempFileName();
        try
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Assistant:ConfigPath"] = configFile }).Build();
            var settings = new AssistantSettings(config);
            Assert.False(settings.EnabledInBuild);
            Assert.False(settings.Available);
        }
        finally { File.Delete(configFile); }
    }
    [Fact]
    public void DisabledPanelRetainsHeaderAndComposerGeometry()
    {
        using var context = new BunitContext();
        var cut = context.Render<AssistantPanel>(p => p.Add(x => x.Project, new Project("test", Path.GetTempPath())).Add(x => x.Host, new Host()));
        Assert.Contains("w-96", cut.Find("#assistant-panel").ClassName);
        Assert.Contains("border-t border-night-800 p-2", cut.Find("form").ClassName);
        Assert.True(cut.Find("#assistant-send").HasAttribute("disabled"));
        Assert.Contains("disabled in this build", cut.Markup);
    }
}
#endif
