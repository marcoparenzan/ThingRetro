using ThingVCS7800.WebStudio;
using ThingMOS.Asm;

namespace ThingVCS7800.Web.Tests;

public sealed class BuildLibraryTests
{
    [Fact]
    public void PipelineHasNoAspNetDependency()
    {
        var assembly = typeof(ProjectCompiler).Assembly;
        Assert.Equal("ThingVCS7800.Build", assembly.GetName().Name);
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.Equal(assembly, typeof(ThingVCS7800.Web.CartridgeBuilder).Assembly);
        Assert.Equal(assembly, typeof(ThingVCS7800.WebStudio.Graphics.MariaPreviewBuilder).Assembly);
    }

    [Fact]
    public void IncludeAssemblesAndUsesBoardAddresses()
    {
        var result = Assembler.Assemble(HardwareInclude.Text + "\n* = $c000\nreset:\nlda #$86\nsta BACKGRND\njmp reset\n");
        Assert.Equal(0x20, result.Symbols["BACKGRND"]);
        Assert.Equal(0x2c, result.Symbols["DPPH"]);
        Assert.Equal(0x30, result.Symbols["DPPL"]);
        Assert.Equal(0x3c, result.Symbols["CTRL"]);
        Assert.Equal(0x280, result.Symbols["SWCHA"]);
    }

    [Fact]
    public void FilesystemInterfaceBuildsOutsideStudio()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, Project.ManifestName), Templates.Manifest("test"));
            File.WriteAllText(Path.Combine(folder, "main.asm"), ".include \"atari7800.inc\"\n* = $c000\nreset:\nlda #$86\nsta BACKGRND\njmp reset\n");
            File.WriteAllText(Path.Combine(folder, "atari7800.inc"), HardwareInclude.Text);
            IProjectFiles files = new Project("test", folder);
            var result = new ProjectCompiler().Build(files, null);
            Assert.True(result.Succeeded, string.Join("\n", result.Messages.Select(m => m.Text)));
            Assert.Equal(16512, File.ReadAllBytes(Path.Combine(folder, "game.a78")).Length);
        }
        finally { Directory.Delete(folder, true); }
    }
}
