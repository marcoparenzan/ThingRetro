using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Assistant;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class AssistantTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly Project project;
    sealed class Host : IStudioHost
    {
        public bool Dirty;
        public string? Running;
        public Task RunAsync(string path) { Running = path; return Task.CompletedTask; }
        public Task FilesChangedAsync(IReadOnlyCollection<string> paths) => Task.CompletedTask;
        public Task<bool> HasUnsavedChangesAsync(string path) => Task.FromResult(Dirty);
    }
    public AssistantTests() { Directory.CreateDirectory(folder); project = new("test", folder); }
    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public async Task AssistantRefusesUnsavedWritesAndRuns()
    {
        var host = new Host { Dirty = true };
        var context = new AtariAgentContext(project, host, null!);
        Assert.Contains("Refused", await context.WriteFile("main.asm", "text"));
        Assert.False(File.Exists(project.FullPath("main.asm")));
        Assert.Contains("refused", await context.Run());
        Assert.Null(host.Running);
    }
    [Fact]
    public async Task AssistantBuildsBeforeRunningAndCannotWriteOutsideProject()
    {
        var host = new Host();
        var context = new AtariAgentContext(project, host, null!);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => context.WriteFile("../outside.asm", "text"));
        await Assert.ThrowsAsync<InvalidDataException>(() => context.WriteFile(".ralfai/config.json", "text"));
        await context.WriteFile("main.asm", ThingVCS7800.Web.StudioCompiler.Template);
        Assert.Contains("Running", await context.Run());
        Assert.Equal("game.a78", host.Running);
        Assert.Equal(128 + 16384, project.ReadBytes("game.a78").Length);
    }
    [Fact]
    public void MissingProviderShowsOriginalPanelButDisablesSending()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var config = new ConfigurationBuilder().Build();
        context.Services.AddSingleton(new AssistantSettings(config));
        var cut = context.Render<AssistantPanel>(p => p.Add(x => x.Project, project).Add(x => x.Host, new Host()));
        Assert.Contains("RalfAI is not configured", cut.Markup);
        Assert.True(cut.Find("#assistant-send").HasAttribute("disabled"));
        Assert.Contains("w-96", cut.Find("#assistant-panel").ClassName);
    }
    [Fact]
    public void AttachmentsUseUniqueNamesInsideProject()
    {
        var a = Attachments.Save(project, "../note.txt", "hello"u8.ToArray());
        var b = Attachments.Save(project, "../note.txt", "hello"u8.ToArray());
        Assert.NotEqual(a.Path, b.Path);
        Assert.StartsWith(".ralfai/attachments/", a.Path);
        Assert.Equal("hello", project.ReadText(a.Path));
    }
}
