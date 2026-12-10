using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class LinearLinkerTests
{
    [Theory]
    [InlineData(16384,0xc000)]
    [InlineData(32768,0x8000)]
    public void BinarySectionRelocatesAndExecutes(int capacity,int origin)
    {
        string source=$".import table\n*=${origin:X4}\nreset:\n lda table\n sta $2200\n lda #table_bank\n sta $2201\nloop:\n jmp loop\n";
        var linked=LinearLinker.Link(source,"linear",capacity,[new("table",0,[0x58],Alignment:256)]);
        Assert.Equal(origin+256,Assert.Single(linked.Sections).Address);
        using var session=new WebSession(); session.Load(linked.Image,"linear",false);session.Step();
        Assert.Equal(0x58,session.Computer.Board.Read(0x2200));Assert.Equal(0,session.Computer.Board.Read(0x2201));
    }
    [Fact]
    public void GraphicsCanUseLowerHalfOf32KLinearRom()
    {
        var tiles=new MariaTileSet();
        var layout=MariaDisplayLayout.Generate(tiles,new(GraphicsAddress:0x8100),linear:true);
        RomSection[] segments=[new("scene_dll",0,layout.Dll.Bytes,layout.Dll.Address),new("scene_lists",0,layout.Lists.Bytes,layout.Lists.Address),new("scene_graphics",0,layout.Graphics.Bytes,layout.Graphics.Address)];
        var linked=LinearLinker.Link("*=$8000\nreset:\n jmp reset\n","scene",32768,segments);
        Assert.Equal(layout.Graphics.Bytes,linked.Image.Skip(128+256).Take(layout.Graphics.Bytes.Length));
        Assert.Throws<InvalidDataException>(()=>LinearLinker.Link("*=$c000\nreset:\n jmp reset\n","small",16384,segments));
    }
    [Fact]
    public void CodeVectorsAndOtherBanksCannotBeOverwritten()
    {
        const string source="*=$c000\nreset:\n jmp reset\n";
        Assert.Throws<InvalidDataException>(()=>LinearLinker.Link(source,"collision",16384,[new("x",0,[1],0xc000)]));
        Assert.Throws<InvalidDataException>(()=>LinearLinker.Link(source,"vectors",16384,[new("x",0,[1],0xfffa)]));
        Assert.Throws<InvalidDataException>(()=>LinearLinker.Link(source,"bank",16384,[new("x",1,[1])]));
    }
}
