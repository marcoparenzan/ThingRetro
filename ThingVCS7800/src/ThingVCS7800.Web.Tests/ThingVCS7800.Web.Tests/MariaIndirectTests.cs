using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaIndirectTests
{
    static MariaTileSet Map(string mode,int width)
    {
        var set=new MariaTileSet {Mode=mode,Columns=2,Tiles=[Enumerable.Repeat((byte)0x55,8).ToArray(),Enumerable.Repeat((byte)0xaa,8).ToArray()],Cells=[new(0,0),new(width==2?0:1,7)],Indirect=true,CharacterWidth=width};
        set.EnablePalettes();for(int p=0;p<8;p++)for(int c=1;c<4;c++)set.Palettes![p][c]=(byte)(p*16+c*2);
        return set;
    }
    [Theory]
    [InlineData("160A",1)][InlineData("160A",2)]
    [InlineData("160B",1)][InlineData("160B",2)]
    [InlineData("320A",1)][InlineData("320A",2)]
    [InlineData("320B",1)][InlineData("320B",2)]
    [InlineData("320C",1)][InlineData("320C",2)]
    [InlineData("320D",1)][InlineData("320D",2)]
    public void CharacterWidthAndPalettesRenderInRealMaria(string mode,int width)
    {
        var set=Map(mode,width);var layout=MariaDisplayLayout.Generate(set);
        Assert.Equal(2048,layout.Graphics.Bytes.Length);
        Assert.Equal(7,layout.Dll.Bytes[0]&15);
        Assert.True((layout.Lists.Bytes[1]&0x20)!=0);
        using var session=new WebSession();session.Load(new MariaPreviewBuilder().Build(set,"indirect"),"indirect",false);
        for(int frame=0;frame<4;frame++)session.Step();
        var maria=Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip);Assert.Equal(0,maria.TruncatedLines);
        for(int cell=0;cell<2;cell++)for(int x=0;x<set.CellDisplayWidth;x++)
        {
            var mapCell=set.Cells![cell];int tile=mapCell.Tile+x/set.DisplayWidth;
            byte expected=set.PixelColor(set.Tiles[tile][0],x%set.DisplayWidth/MariaModeCodec.Scale(mode),mapCell.Palette);
            Assert.Equal(expected,maria.Framebuffer.Span[5*Maria.Width+cell*set.CellDisplayWidth+x]);
        }
    }
    [Fact]
    public void CharacterPagesAreReversedAndMapCodesReferenceTheTiles()
    {
        var set=Map("160A",1);set.Tiles[0]=Enumerable.Range(1,8).Select(i=>(byte)i).ToArray();
        var layout=MariaDisplayLayout.Generate(set);
        Assert.Equal(1,layout.Graphics.Bytes[7*256]);Assert.Equal(8,layout.Graphics.Bytes[0]);
        Assert.Contains("gfx_cwidth = $0001",MariaAssetExporter.LayoutInclude(set,"gfx"));
        Assert.Equal((byte)0,layout.Lists.Bytes[12]);Assert.Equal((byte)1,layout.Lists.Bytes[13]);
    }
    [Fact]
    public void UnsafePagesAndInvalidTwoBytePensAreRejected()
    {
        var set=Map("160A",2);
        Assert.Throws<InvalidDataException>(()=>MariaDisplayLayout.Generate(set,new(GraphicsAddress:0xd001)));
        Assert.Throws<InvalidDataException>(()=>MariaDisplayLayout.Generate(set,new(GraphicsAddress:0x9000,GraphicsBank:1,Holey:2)));
        Assert.Throws<InvalidDataException>(()=>MariaMapOperations.Paint(set,0,0,1,0,false));
        Assert.Equal(0,set.Cells![0].Tile);
    }
    [Fact]
    public void IndirectGraphicsLinksIntoTheFinalLinearRom()
    {
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var project=new Project("indirect",root);project.WriteText("atari7800.inc",HardwareInclude.Text);project.WriteText("map.maria.json",Map("160A",2).Json());
            project.WriteText(Project.ManifestName,"""
                {"target":"Atari7800","source":"main.asm","output":"game.a78","graphics":[{"name":"screen","asset":"map.maria.json"}]}
                """);
            project.WriteText("main.asm","""
                .include "atari7800.inc"
                .import screen_dll
                .import screen_graphics
                * = $c000
                reset:
                    sei
                    cld
                    ldx #$ff
                    txs
                    lda #$86
                    sta P0C1
                    lda #<screen_dll
                    sta DPPL
                    lda #>screen_dll
                    sta DPPH
                    lda #>screen_graphics
                    sta CHARBASE
                    lda #$50
                    sta CTRL
                loop:
                    jmp loop
                """);
            var result=new ProjectCompiler().Build(project,null);Assert.True(result.Succeeded,string.Join("\n",result.Messages.Select(m=>m.Text)));
            Assert.True(result.Diagnostics!.LayoutMatches);
            using var session=new WebSession();session.Load(project.ReadBytes("game.a78"),"linked",false);for(int i=0;i<4;i++)session.Step();
            Assert.Equal((byte)0x86,Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip).Framebuffer.Span[5*Maria.Width]);
        }
        finally{Directory.Delete(root,true);}
    }
}
