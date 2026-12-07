using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class ProjectEditorTests
{
    [Fact]
    public async Task DirtyStateUndoAndSaveFollowEditorNotifications()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "test"));
        File.WriteAllText(Path.Combine(root, "test/main.asm"), "original");
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config));
            context.Services.AddSingleton<WebComputerSite>();
            context.Services.AddSingleton<CaptureWriter>();
            context.Services.AddSingleton<ImageImporter>();
            context.Services.AddSingleton<ProjectCompiler>();
            context.Services.AddSingleton(new ThingVCS7800.WebStudio.Assistant.AssistantSettings(config));
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaImageConverter>();
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaPreviewBuilder>();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./js/editor.js");
            var editor = module.SetupModule("create", _ => true);
            editor.Setup<string>("text", _ => true).SetResult("saved source");
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            await cut.FindComponent<FileTreeEntry>().InvokeAsync(() => cut.FindComponent<FileTreeEntry>().Instance.OnOpen.InvokeAsync(new ProjectEntry("main.asm", "main.asm", false, [])));
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", true));
            Assert.Contains("●", cut.Markup);
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", false));
            Assert.DoesNotContain("●", cut.Markup);
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", true));
            await cut.InvokeAsync(() => cut.Instance.Command("save"));
            Assert.Equal("saved source", File.ReadAllText(Path.Combine(root, "test/main.asm")));
            Assert.DoesNotContain("●", cut.Markup);
            await cut.InvokeAsync(() => cut.Instance.Changed("../unknown.asm", true));
            Assert.DoesNotContain("●", cut.Markup);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task CancelCloseKeepsDirtyTabOpen()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "test"));
        File.WriteAllText(Path.Combine(root, "test/main.asm"), "original");
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config));
            context.Services.AddSingleton<WebComputerSite>();
            context.Services.AddSingleton<CaptureWriter>();
            context.Services.AddSingleton<ImageImporter>();
            context.Services.AddSingleton<ProjectCompiler>();
            context.Services.AddSingleton(new ThingVCS7800.WebStudio.Assistant.AssistantSettings(config));
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaImageConverter>();
            context.Services.AddSingleton<ThingVCS7800.WebStudio.Graphics.MariaPreviewBuilder>();
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./js/editor.js");
            var editor = module.SetupModule("create", _ => true);
            editor.Setup<bool>("confirmClose", _ => true).SetResult(false);
            var cut = context.Render<ProjectPage>(p => p.Add(x => x.Name, "test"));
            await cut.FindComponent<FileTreeEntry>().InvokeAsync(() => cut.FindComponent<FileTreeEntry>().Instance.OnOpen.InvokeAsync(new ProjectEntry("main.asm", "main.asm", false, [])));
            await cut.InvokeAsync(() => cut.Instance.Changed("main.asm", true));
            cut.Find("button[title='Close']").Click();
            Assert.Contains("●", cut.Markup);
            Assert.Single(cut.FindAll("button[title='Close']"));
            Assert.Equal("original", File.ReadAllText(Path.Combine(root, "test/main.asm")));
        }
        finally { Directory.Delete(root, true); }
    }
}
