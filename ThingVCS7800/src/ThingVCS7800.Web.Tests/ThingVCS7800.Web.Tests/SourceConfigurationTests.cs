using Microsoft.Extensions.Configuration;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class SourceConfigurationTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly Project project;
    const string Program = "*=$c000\nreset:\n sei\n jmp reset\n";
    public SourceConfigurationTests() { Directory.CreateDirectory(folder); project = new("external", folder); }
    public void Dispose() => Directory.Delete(folder, true);
    static string Manifest(string editor, string source = "entry.s") => "{\"target\":\"Atari7800\",\"source\":\"" + source + "\",\"output\":\"game.a78\",\"editor\":" + editor + "}";

    [Theory]
    [InlineData("entry.s")]
    [InlineData("ENTRY.S")]
    [InlineData("entry.a65")]
    public void UniqueSourceBuildsWithoutMainAsm(string path)
    {
        project.WriteText(path, Program);
        var report = project.Build("notes.txt");
        Assert.True(report.Succeeded, string.Join("\n", report.Messages.Select(m => m.Text)));
        Assert.Contains(path, report.Messages[0].Text);
        Assert.False(File.Exists(project.FullPath("main.asm")));
    }

    [Fact]
    public void ActiveSourceWinsButNoMainAsmPreferenceExists()
    {
        project.WriteText("main.asm", "invalid");
        project.WriteText("entry.s", Program);
        var ambiguous = project.Build(null);
        Assert.False(ambiguous.Succeeded);
        Assert.Contains("Ambiguous", Assert.Single(ambiguous.Messages).Text);
        Assert.True(project.Build("entry.s").Succeeded);
        Assert.False(project.Build("missing.s").Succeeded);
    }

    [Fact]
    public void NoSourcesReportsActionableError()
    {
        var report = project.Build(null);
        Assert.Contains("No recognized source", Assert.Single(report.Messages).Text);
    }

    [Fact]
    public void NestedSourceAndSIncludesAreSupported()
    {
        project.CreateFolder(".", "code");
        project.WriteText("code/entry.s", Program + ".include \"data.a65\"\n");
        project.WriteText("code/data.a65", ".byte 1\n");
        Assert.True(project.Build("code/entry.s").Succeeded);
        Assert.False(project.Build(null).Succeeded); // two recognized files, no guessing at the entrypoint
    }

    [Fact]
    public void ManifestExplicitSBuildsExternalFolderInPlace()
    {
        project.WriteText(Project.ManifestName, Manifest("{\"startupFile\":\"entry.s\"}"));
        project.WriteText("entry.s", Program);
        project.WriteText("other.asm", "invalid");
        var store = new ProjectStore(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Studio:ProjectsFolder"] = Path.Combine(folder, "unused") }).Build());
        var external = store.OpenFolder(folder);
        Assert.Equal(project.Folder, external.Folder);
        Assert.Equal("entry.s", external.Editor.StartupFile);
        Assert.True(external.Build("other.asm").Succeeded);
        Assert.True(File.Exists(project.FullPath("game.a78")));
        Assert.False(Directory.Exists(store.Root));
        Assert.False(File.Exists(project.FullPath("main.asm")));
    }

    [Fact]
    public void CustomExtensionsReplaceDefaultsAndSelectEditorLanguage()
    {
        project.WriteText(Project.ManifestName, Manifest("{\"sourceExtensions\":[\".SRC\"],\"startupFile\":\"entry.src\"}", "entry.src"));
        project.WriteText("entry.src", Program);
        var settings = project.Editor;
        Assert.True(settings.IsSource("ENTRY.SRC"));
        Assert.False(settings.IsSource("entry.asm"));
        Assert.Equal("asm6502", settings.Language("entry.src"));
        Assert.Equal("asm6502", settings.Language("data.inc"));
        Assert.True(settings.IsText("old.bas"));
        Assert.Equal("plaintext", settings.Language("old.bas"));
        Assert.True(project.Build(null).Succeeded);
        project.WriteText(Project.ManifestName, Manifest("{\"sourceExtensions\":[\".src\"]}"));
        Assert.False(project.Build(null).Succeeded); // explicit .s is no longer recognized
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"sourceExtensions\":[]}")]
    [InlineData("{\"sourceExtensions\":\".s\"}")]
    [InlineData("{\"sourceExtensions\":[1]}")]
    [InlineData("{\"sourceExtensions\":[\"s\"]}")]
    [InlineData("{\"sourceExtensions\":[\".s\",\".S\"]}")]
    [InlineData("{\"sourceExtensions\":[\"../s\"]}")]
    [InlineData("{\"startupFile\":null}")]
    [InlineData("{\"startupFile\":\"\"}")]
    [InlineData("{\"startupFile\":\"../entry.s\"}")]
    [InlineData("{\"startupFile\":\"/entry.s\"}")]
    [InlineData("{\"startupFile\":\"C:/entry.s\"}")]
    [InlineData("{\"startupFile\":\"game.a78\"}")]
    [InlineData("{\"startup\":\"entry.s\"}")]
    [InlineData("{\"startupFile\":\"entry.s\",\"startupFile\":\"other.s\"}")]
    public void InvalidEditorConfigurationIsRejectedBySchemaAndBuild(string editor)
    {
        string manifest = Manifest(editor);
        Assert.Throws<InvalidDataException>(() => ManifestSchema.Validate(manifest));
        project.WriteText(Project.ManifestName, manifest);
        project.WriteText("entry.s", Program);
        Assert.False(project.Build(null).Succeeded);
        Assert.False(File.Exists(project.FullPath("game.a78")));
    }

    [Fact]
    public void MissingStartupFileIsClearError()
    {
        project.WriteText(Project.ManifestName, Manifest("{\"startupFile\":\"missing.s\"}"));
        project.WriteText("entry.s", Program);
        var report = project.Build(null);
        Assert.Contains("startupFile does not exist", Assert.Single(report.Messages).Text);
    }
}
