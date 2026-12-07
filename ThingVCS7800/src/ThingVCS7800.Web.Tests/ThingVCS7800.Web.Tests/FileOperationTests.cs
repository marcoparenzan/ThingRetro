using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Assistant;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class FileOperationTests
{
    [Theory]
    [InlineData("src", "src/main.asm", true)]
    [InlineData("src", "src2/main.asm", false)]
    [InlineData("src/main.asm", "src/main.asm.bak", false)]
    [InlineData("src", "src\\sub\\main.asm", true)]
    public void PathMatchingRespectsComponentBoundaries(string root, string path, bool expected) => Assert.Equal(expected, ProjectPathChanges.Affects(root, path));

    [Fact]
    public void FolderRenamePreservesRelativeSuffix()
    {
        Assert.Equal("code/sub/main.asm", ProjectPathChanges.Rename("src", "code", "src/sub/main.asm"));
        Assert.Equal("src2/main.asm", ProjectPathChanges.Rename("src", "code", "src2/main.asm"));
    }

    [Fact]
    public async Task RenameAndDeleteRespectDirtyStateAndConfirmation()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "test"));
        File.WriteAllText(Path.Combine(root, "test/main.asm"), "original");
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config)); context.Services.AddSingleton<WebComputerSite>();
            context.Services.AddSingleton<CaptureWriter>(); context.Services.AddSingleton<ImageImporter>(); context.Services.AddSingleton<ProjectCompiler>();
            context.Services.AddSingleton<MariaImageConverter>(); context.Services.AddSingleton<MariaPreviewBuilder>();
            context.Services.AddSingleton(new AssistantSettings(config));
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./js/editor.js"); var editor = module.SetupModule("create", _ => true);
            var confirmation = editor.Setup<bool>("confirmDelete", _ => true); confirmation.SetResult(false);
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            await cut.InvokeAsync(() => cut.FindComponent<FileTreeEntry>().Instance.OnOpen.InvokeAsync(new ProjectEntry("main.asm", "main.asm", false, [])));
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", true));
            cut.Find("button[title='Rename']").Click();
            cut.Find("aside form input").Input("renamed.asm");
            cut.Find("aside form").Submit();
            Assert.True(File.Exists(Path.Combine(root, "test/main.asm")));
            Assert.False(File.Exists(Path.Combine(root, "test/renamed.asm")));
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", false));
            cut.Find("aside form").Submit();
            Assert.True(File.Exists(Path.Combine(root, "test/renamed.asm")));
            Assert.Contains("renamed.asm", cut.Markup);
            cut.Find("button[title='Delete']").Click();
            Assert.True(File.Exists(Path.Combine(root, "test/renamed.asm")));
            confirmation.SetResult(true);
            cut.Find("button[title='Delete']").Click();
            Assert.False(File.Exists(Path.Combine(root, "test/renamed.asm")));
            Assert.Empty(cut.FindAll("button[title='Close']"));
        }
        finally { Directory.Delete(root, true); }
    }
}
