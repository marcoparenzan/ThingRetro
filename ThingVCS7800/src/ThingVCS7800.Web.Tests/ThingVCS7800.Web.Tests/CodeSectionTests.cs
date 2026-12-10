using System.Text.Json;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public class CodeSectionTests:IDisposable
{
    readonly string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    readonly Project project;
    public CodeSectionTests(){Directory.CreateDirectory(folder);project=new("code",folder);}
    public void Dispose()=>Directory.Delete(folder,true);
    void Setup(string module)
    {
        project.WriteText("b0.asm","*=$8000\n.fill 16384,$ff\n");
        project.WriteText("b1.asm","*=$8000\n.byte 0\n");project.WriteText("b2.asm","*=$8000\n.byte 0\n");
        project.WriteText("fixed.asm","*=$c000\nreset:\n lda #0\n sta $2400\n sta $8000\n.farcall routine\nloop:\n jmp loop\n");
        project.WriteText("routine.asm",module);
        project.WriteText(Project.ManifestName,JsonSerializer.Serialize(new{target="Atari7800",source="fixed.asm",output="game.a78",mapper="SuperGame",banks=new[]{"b0.asm","b1.asm","b2.asm","fixed.asm"},codeSections=new[]{new{name="logic",source="routine.asm",alignment=256}}}));
    }
    [Fact]
    public void AutoBankSkipsFullBankAndFarcallExecutesRelocatedRoutine()
    {
        Setup(".export routine\nroutine:\n lda #$58\n sta $2200\n rts\n");
        var report=new ProjectCompiler().Build(project,null);
        Assert.True(report.Succeeded,string.Join("\n",report.Messages.Select(m=>m.Text)));
        Assert.Contains(report.Messages,m=>m.Text.Contains("Code logic: bank 1, $8100"));
        using var session=new WebSession();session.Load(project.ReadBytes("game.a78"),"code",false);session.Step();
        Assert.Equal(0x58,session.Computer.Board.Read(0x2200));Assert.Equal(0,session.Computer.Board.Read(0x2400));
    }
    [Fact]
    public void SourceErrorPointsAtOriginalModuleAndPreservesRom()
    {
        Setup(".export routine\nroutine:\n rts\n");var compiler=new ProjectCompiler();Assert.True(compiler.Build(project,null).Succeeded);
        byte[] before=project.ReadBytes("game.a78");
        project.WriteText("routine.asm",".export routine\nroutine:\n lda #missing\n");var report=compiler.Build(project,null);
        Assert.False(report.Succeeded);var error=Assert.Single(report.Messages);Assert.Equal("routine.asm",error.File);Assert.Equal(3,error.Line);Assert.Equal(before,project.ReadBytes("game.a78"));
    }
    [Fact]
    public void ExplicitOriginInRelocatableModuleIsRejected()
    {
        Setup("*=$8000\n.export routine\nroutine:\n rts\n");Assert.False(new ProjectCompiler().Build(project,null).Succeeded);
    }
}
