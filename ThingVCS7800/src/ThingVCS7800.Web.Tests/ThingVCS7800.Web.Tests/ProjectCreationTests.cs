using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class ProjectCreationTests
{
    [Theory]
    [InlineData("Empty")]
    [InlineData("Display")]
    [InlineData("SuperGame")]
    [InlineData(null)]
    public void ExistingCreateButtonUsesTemplateChoice(string? template)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            using var context = new BunitContext();
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = root }).Build();
            context.Services.AddSingleton(new ProjectStore(config));
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./js/project-create.js");
            var chooser = module.SetupModule("create", _ => true);
            chooser.Setup<string?>("choose", _ => true).SetResult(template);
            var cut = context.Render<Home>();
            cut.Find("input").Input("example");
            cut.Find("form").Submit();
            cut.WaitForAssertion(() => Assert.Equal(template is not null, Directory.Exists(Path.Combine(root, "example"))));
            if (template is not null)
            {
                Assert.True(File.Exists(Path.Combine(root, "example", "atari7800.inc")));
                var result = new ProjectStore(config).Open("example").Build(null);
                Assert.True(result.Succeeded, string.Join("\n", result.Messages.Select(m => m.Text)));
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
