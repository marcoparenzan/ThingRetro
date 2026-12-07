using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class ProjectTemplateTests
{
    [Theory]
    [InlineData("Empty")]
    [InlineData("Display")]
    [InlineData("SuperGame")]
    public void TemplateBuildsAndProducesLabels(string template)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var files = Templates.Create("example", template);
            ManifestSchema.Validate(files[Project.ManifestName]);
            Assert.Contains("atari7800.inc", files.Keys);
            Assert.Contains("README.md", files.Keys);
            Assert.Contains(Project.StructureName, files.Keys);
            foreach (var file in files) File.WriteAllText(Path.Combine(folder, file.Key), file.Value);
            var result = new ProjectCompiler().Build(new Project("example", folder), null);
            Assert.True(result.Succeeded, string.Join("\n", result.Messages.Select(m => m.Text)));
            Assert.True(File.Exists(Path.Combine(folder, "game.labels")));
            if (template == "Display") Assert.Contains(".bank0_display_dll", File.ReadAllText(Path.Combine(folder, "game.labels")));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void UnknownTemplateIsRejected() => Assert.Throws<ArgumentException>(() => Templates.Create("example", "Unknown"));

    [Fact]
    public void LabelsKeepBankIdentity()
    {
        string text = SymbolLabels.Format([new("routine", 1, 0x8000), new("other", 0, 0x8000)]);
        Assert.Equal("al C:8000 .bank0_other\nal C:8000 .bank1_routine\n", text);
    }
}
