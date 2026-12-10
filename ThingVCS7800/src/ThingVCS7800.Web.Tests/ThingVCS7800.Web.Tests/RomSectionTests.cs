using System.Text.Json;
using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class RomSectionTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    readonly Project project;
    public RomSectionTests() { Directory.CreateDirectory(folder); project=new("sections",folder); }
    public void Dispose()=>Directory.Delete(folder,true);
    void Banks(string fixedCode)
    {
        for (int i=0;i<3;i++) project.WriteText($"b{i}.asm","*=$8000\n.byte $ff\n");
        project.WriteText("fixed.asm",fixedCode);
    }
    [Fact]
    public void AutoAllocatedBinaryUsesBankConstantAndPreservesEmittedFf()
    {
        Banks(".import data\n*=$c000\nreset:\n lda #data_bank\n sta $8000\n lda data\n sta $2200\nloop:\n jmp loop\n");
        File.WriteAllBytes(project.FullPath("data.bin"),[0x58]);
        project.WriteText(Project.ManifestName,JsonSerializer.Serialize(new {target="Atari7800",source="fixed.asm",output="game.a78",mapper="SuperGame",banks=new[]{"b0.asm","b1.asm","b2.asm","fixed.asm"},sections=new[]{new {name="data",file="data.bin",bank=1,alignment=16}}}));
        var report=new ProjectCompiler().Build(project,null);
        Assert.True(report.Succeeded,string.Join("\n",report.Messages.Select(m=>m.Text)));
        Assert.Equal(0x58,project.ReadBytes("game.a78")[128+16384+16]);
        using var session=new WebSession();session.Load(project.ReadBytes("game.a78"),"sections",false);session.Step();
        Assert.Equal(0x58,session.Computer.Board.Read(0x2200));
    }
    [Fact]
    public void GraphicsAreGeneratedLinkedAndRendered()
    {
        Banks(".import scene_dll\n.import scene_graphics\n*=$c000\nreset:\n lda #scene_graphics_bank\n sta $8000\n lda #$86\n sta $22\n lda #>scene_dll\n sta $2c\n lda #<scene_dll\n sta $30\n lda #$40\n sta $3c\nloop:\n jmp loop\n");
        project.WriteText("scene.maria.json",new MariaTileSet {Tiles=[Enumerable.Repeat((byte)0xaa,8).ToArray()]}.Json());
        project.WriteText(Project.ManifestName,JsonSerializer.Serialize(new {target="Atari7800",source="fixed.asm",output="game.a78",mapper="SuperGame",banks=new[]{"b0.asm","b1.asm","b2.asm","fixed.asm"},graphics=new[]{new {name="scene",asset="scene.maria.json",placement=new MariaPlacement(GraphicsAddress:0x8100,FixedBank:3,GraphicsBank:1,Holey:1)}}}));
        var compiler=new ProjectCompiler();var report=compiler.Build(project,null);
        Assert.True(report.Succeeded,string.Join("\n",report.Messages.Select(m=>m.Text)));
        using var session=new WebSession();session.Load(project.ReadBytes("game.a78"),"graphics",false);
        for(int i=0;i<4;i++)session.Step();session.Present();int color=Maria.ApproximateArgb(0x86);
        Assert.Contains(Enumerable.Range(0,session.Frame.Length/4),i=>session.Frame[i*4]==(byte)(color>>16)&&session.Frame[i*4+1]==(byte)(color>>8)&&session.Frame[i*4+2]==(byte)color);
        byte[] before=project.ReadBytes("game.a78");
        project.WriteText("fixed.asm","*=$c000\nreset:\n jmp reset\n*=$c100\n.byte $ff\n");
        Assert.False(compiler.Build(project,null).Succeeded);Assert.Equal(before,project.ReadBytes("game.a78"));
    }
    [Fact]
    public void AllocatorReservesTrampolinesAndVectors()
    {
        bool[][] emitted=Enumerable.Range(0,4).Select(_=>new bool[16384]).ToArray();
        Assert.Throws<InvalidDataException>(()=>RomSectionAllocator.Allocate([new("x",3,[1],0xf000)],emitted,true));
        Assert.Throws<InvalidDataException>(()=>RomSectionAllocator.Allocate([new("x",3,[1],0xfffa)],emitted,false));
        Assert.Throws<InvalidDataException>(()=>RomSectionAllocator.Allocate([new("x",1,[1],0x8000),new("y",1,[2],0x8000)],emitted,false));
    }
}
