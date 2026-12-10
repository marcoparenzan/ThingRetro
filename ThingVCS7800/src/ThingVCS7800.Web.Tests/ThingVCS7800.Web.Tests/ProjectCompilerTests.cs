using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class ProjectCompilerTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly Project project;
    readonly ProjectCompiler compiler = new();
    public ProjectCompilerTests() { Directory.CreateDirectory(folder); project = new("test", folder); }
    const string Program = "*=$c000\nreset:\n sei\n jmp reset\n";
    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void ManifestSelectsSourceAndOutputAndIncludesGeneratedTiles()
    {
        project.WriteText("thingvcs7800.json", "{\"target\":\"Atari7800\",\"source\":\"entry.asm\",\"output\":\"custom.a78\"}");
        project.WriteText("entry.asm", Program + ".include \"tiles.inc\"\n");
        project.WriteText("tiles.inc", new MariaTileSet().Assembly());
        project.WriteText("other.asm", "invalid");
        var report = compiler.Build(project, "other.asm");
        Assert.True(report.Succeeded, string.Join("\n", report.Messages.Select(m => m.Text)));
        Assert.Equal("custom.a78", report.Run);
        Assert.Equal(128 + 16384, project.ReadBytes("custom.a78").Length);
        Assert.False(File.Exists(project.FullPath("game.a78")));
    }
    [Fact]
    public void ErrorsPointToIncludedFileAndOriginalLine()
    {
        project.WriteText("main.asm", Program + ".include \"error.inc\"\n");
        project.WriteText("error.inc", "; comment\n lda #undefined_symbol\n");
        var report = compiler.Build(project, null);
        Assert.False(report.Succeeded);
        var error = Assert.Single(report.Messages);
        Assert.Equal("error.inc", error.File); Assert.Equal(2, error.Line);
    }
    [Fact]
    public void FailedBuildPreservesPreviousCartridge()
    {
        project.WriteText("main.asm", Program);
        Assert.True(compiler.Build(project, null).Succeeded);
        byte[] before = project.ReadBytes("game.a78");
        project.WriteText("main.asm", ".include \"main.asm\"");
        Assert.False(compiler.Build(project, null).Succeeded);
        Assert.Equal(before, project.ReadBytes("game.a78"));
    }
    [Theory]
    [InlineData(".include \"../outside.inc\"")]
    [InlineData(".include \"file.bin\"")]
    [InlineData(".include \"main.asm\"")]
    public void UnsafeOrCyclicIncludesAreRejected(string include)
    {
        project.WriteText("main.asm", Program + include);
        Assert.False(compiler.Build(project, null).Succeeded);
        Assert.False(File.Exists(project.FullPath("game.a78")));
    }
    [Fact]
    public void IncludesResolveRelativeToTheirOwnFolder()
    {
        Directory.CreateDirectory(project.FullPath("gfx"));
        project.WriteText("main.asm", Program + ".include \"gfx/one.inc\"");
        project.WriteText("gfx/one.inc", ".include \"two.inc\"");
        project.WriteText("gfx/two.inc", ".byte $1B");
        Assert.True(compiler.Build(project, null).Succeeded);
    }
}
