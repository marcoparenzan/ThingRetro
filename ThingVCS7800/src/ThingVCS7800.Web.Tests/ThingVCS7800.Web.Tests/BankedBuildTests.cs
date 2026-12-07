using System.Text.Json;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class BankedBuildTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    readonly Project project;
    public BankedBuildTests() { Directory.CreateDirectory(folder); project = new("banks", folder); }
    public void Dispose() => Directory.Delete(folder, true);
    void Prepare(int count, string mapper)
    {
        string[] sources = Enumerable.Range(0, count).Select(i => $"bank{i}.asm").ToArray();
        project.WriteText(Project.ManifestName, JsonSerializer.Serialize(new { target = "Atari7800", source = sources[^1], output = "game.a78", mapper, banks = sources }));
        for (int i = 0; i < count - 1; i++) project.WriteText(sources[i], $"* = $8000\n.byte {i + 40}\n");
        project.WriteText(sources[^1], "* = $c000\nreset:\n sei\n lda #1\n sta $8000\n lda $8000\n sta $2200\nloop:\n jmp loop\n");
    }
    [Theory]
    [InlineData(4, "SuperGame", 2)]
    [InlineData(8, "SuperGameRam", 6)]
    public void HeaderAndBankSwitchExecute(int count, string mapper, int flags)
    {
        Prepare(count, mapper);
        var report = new ProjectCompiler().Build(project, null);
        Assert.True(report.Succeeded, string.Join("\n", report.Messages.Select(m => m.Text)));
        var image = project.ReadBytes("game.a78");
        Assert.Equal(128 + count * 16384, image.Length);
        Assert.Equal(flags, image[54]);
        using var session = new WebSession(); session.Load(image, "banks", false); session.Step();
        Assert.Equal(41, session.Computer.Board.Read(0x2200));
    }
    [Fact]
    public void InvalidBankPreservesPreviousOutput()
    {
        Prepare(4, "SuperGame"); var compiler = new ProjectCompiler();
        Assert.True(compiler.Build(project, null).Succeeded);
        byte[] before = project.ReadBytes("game.a78");
        project.WriteText("bank1.asm", "* = $c000\n nop\n");
        Assert.False(compiler.Build(project, null).Succeeded);
        Assert.Equal(before, project.ReadBytes("game.a78"));
    }
}
