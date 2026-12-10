using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class SuperGameTemplateTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TemplateBuildsAndRuns(bool ram)
    {
        Directory.CreateDirectory(folder); var project = new Project("example", folder);
        foreach (var file in Templates.SuperGameExample(ram)) project.WriteText(file.Key, file.Value);
        var result = new ProjectCompiler().Build(project, null);
        Assert.True(result.Succeeded, string.Join("\n", result.Messages.Select(m => m.Text)));
        using var session = new WebSession(); session.Load(project.ReadBytes("game.a78"), "example", false);
        session.Step(); session.Present();
        Assert.Equal(0x86, session.Computer.Board.Read(0x2200));
        int color = Maria.ApproximateArgb(0x86);
        Assert.Contains(Enumerable.Range(0, session.Frame.Length / 4), i => session.Frame[i * 4] == (byte)(color >> 16) && session.Frame[i * 4 + 1] == (byte)(color >> 8) && session.Frame[i * 4 + 2] == (byte)color);
    }
}
