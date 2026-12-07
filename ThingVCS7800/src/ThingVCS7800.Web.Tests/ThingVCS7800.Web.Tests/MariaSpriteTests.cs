using ThingVCS7800.WebStudio.Graphics;
using ThingVCS7800.Web;
using ThingVCS;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaSpriteTests
{
    [Theory]
    [InlineData("160A")][InlineData("160B")][InlineData("320A")][InlineData("320B")][InlineData("320C")][InlineData("320D")]
    public void VariableGeometryRoundTripsAndPreviewRuns(string mode)
    {
        var sheet = new MariaSpriteSheet();
        sheet.Sprites[0] = new() { Mode = mode, WidthBytes = 3, Height = 9, Data = Enumerable.Range(0,27).Select(i=>(byte)(i*9)).ToArray() };
        byte[] original = (byte[])sheet.Sprites[0].Data.Clone();
        sheet.Encode(0,sheet.Decode(0)); Assert.Equal(original,sheet.Sprites[0].Data);
        Assert.Equal(original,MariaSpriteSheet.Parse(sheet.Json()).Sprites[0].Data);
        sheet.Transform(0,"mirror");sheet.Transform(0,"mirror");Assert.Equal(original,sheet.Sprites[0].Data);
        var tiles = sheet.TileSet(0);
        Assert.Equal(3,tiles.Columns); Assert.Equal(2,tiles.RowCount);
        using var session = new WebSession();
        session.Load(new MariaPreviewBuilder().Build(tiles,"sprite"),"sprite",false);
        for(int i=0;i<4;i++)session.Step();
        Assert.Equal(0,Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip).TruncatedLines);
    }

    [Fact]
    public void DeletionReindexesAnimationFramesWithoutInventingReferences()
    {
        var sheet=new MariaSpriteSheet {Sprites=[new(){Name="a"},new(){Name="b"},new(){Name="c"}],Animations=[new(){Name="walk",Frames=[0,1,2,1],Speed=2}]};
        Assert.Equal(1,sheet.Animations[0].FrameAt(2));
        sheet.Delete(1);sheet.Validate();Assert.Equal(new[]{0,1},sheet.Animations[0].Frames);
        Assert.Equal(0,sheet.Animations[0].FrameAt(4));
    }

    [Fact]
    public void ClipboardUsesExactGeometryAndExistingPalette()
    {
        var sheet=new MariaSpriteSheet();
        sheet.Sprites[0].Data=Enumerable.Repeat((byte)0x55,32).ToArray();
        var png=Convert.FromBase64String(sheet.Preview(0).Split(',')[1]);
        var image=Png.Read(png); MariaSpriteImages.Paste(sheet,0,image);
        Assert.Equal(Enumerable.Repeat((byte)0x55,32),sheet.Sprites[0].Data);
        Assert.Throws<InvalidDataException>(()=>MariaSpriteImages.Paste(sheet,0,new RgbImage(1,1)));
    }

    [Fact]
    public void FillUsesOriginalBoundariesAnd320DPairsRemainEncodable()
    {
        var sheet = new MariaSpriteSheet();
        sheet.Paint(0,0,0,1,true);
        Assert.All(sheet.Decode(0), pixel => Assert.Equal(1,pixel));
        sheet.Paint(0,2,2,2);
        sheet.Paint(0,0,0,3,true);
        Assert.Equal(2,sheet.Decode(0)[2*sheet.Sprites[0].PixelWidth+2]);
        sheet.Sprites[0].Mode="320D";sheet.Sprites[0].Data=new byte[32];
        sheet.Paint(0,0,0,7,true);
        Assert.All(sheet.Decode(0), pixel=>Assert.Equal(7,pixel));
        Assert.Throws<ArgumentOutOfRangeException>(()=>sheet.Paint(0,-1,0,1));
    }

    [Fact]
    public void InvalidNamesDataAndAnimationSpeedAreRejected()
    {
        var sheet=new MariaSpriteSheet();sheet.Sprites[0].Name="../invalid";Assert.Throws<InvalidDataException>(sheet.Validate);
        sheet.Sprites[0].Name="valid";sheet.Animations=[new(){Speed=0}];Assert.Throws<InvalidDataException>(sheet.Validate);
    }
}
