using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class BinaryImportTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly Project project;
    public BinaryImportTests() { Directory.CreateDirectory(folder); project = new("binary", folder); }
    public void Dispose() => Directory.Delete(folder, true);
    [Fact]
    public void ImportsBytesRelativeToInclude()
    {
        Directory.CreateDirectory(Path.Combine(folder, "gfx"));
        project.WriteText("main.asm", "*=$c000\nreset:\n nop\n.include \"gfx/data.inc\"\n");
        project.WriteText("gfx/data.inc", ".incbin \"tiles.bin\"\n");
        byte[] data = Enumerable.Range(0,256).Select(i => (byte)i).ToArray();
        File.WriteAllBytes(project.FullPath("gfx/tiles.bin"), data);
        var result = new ProjectCompiler().Build(project, null);
        Assert.True(result.Succeeded, string.Join("\n", result.Messages.Select(m => m.Text)));
        Assert.Equal(data, project.ReadBytes("game.a78").Skip(129).Take(256));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(4097)]
    public void RejectsEmptyAndOversizedBinary(int length)
    {
        project.WriteText("main.asm", "*=$c000\n.incbin \"data.bin\"\n");
        File.WriteAllBytes(project.FullPath("data.bin"), new byte[length]);
        var result = new ProjectCompiler().Build(project, null);
        Assert.False(result.Succeeded);
        Assert.Equal("main.asm", Assert.Single(result.Messages).File);
        Assert.False(File.Exists(project.FullPath("game.a78")));
    }
    [Fact]
    public void RejectsEscape()
    {
        project.WriteText("main.asm", "*=$c000\n.incbin \"../outside.bin\"\n");
        Assert.False(new ProjectCompiler().Build(project, null).Succeeded);
    }
}
