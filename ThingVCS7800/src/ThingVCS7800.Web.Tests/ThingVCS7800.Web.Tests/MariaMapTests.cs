using Bunit;
using Microsoft.AspNetCore.Components.Web;
using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class MariaMapTests
{
    static MariaTileSet Map()
    {
        var tiles=new MariaTileSet {Columns=2,Tiles=[Enumerable.Repeat((byte)0xaa,8).ToArray()],Cells=[new(0,0),new(0,1)]};
        tiles.EnablePalettes();tiles.ActivePalette=1;tiles.SetColor(2,0x58);return tiles;
    }
    [Fact]
    public void PaletteRunsAreSeparateObjectsAndTileReferencesRepeat()
    {
        var tiles=Map();var layout=MariaDisplayLayout.Generate(tiles);
        Assert.Equal(31,layout.Lists.Bytes[1]);Assert.Equal((1<<5)|31,layout.Lists.Bytes[5]);
        Assert.Equal(4,layout.Lists.Bytes[7]);Assert.Equal(0,layout.Lists.Bytes[8]);
        Assert.Equal(Enumerable.Repeat((byte)0xaa,16),MariaAssetExporter.DisplayRows(tiles));
        Assert.Equal(2,MariaTileSet.Parse(tiles.Json()).Cells!.Count);
    }
    [Fact]
    public void BothCellPalettesRenderThroughCore()
    {
        using var session=new WebSession();session.Load(new MariaPreviewBuilder().Build(Map(),"map"),"map",false);
        for(int i=0;i<4;i++)session.Step();session.Present();
        foreach(byte color in new byte[]{0x86,0x58})
        {
            int argb=Maria.ApproximateArgb(color);
            Assert.Contains(Enumerable.Range(0,session.Frame.Length/4),i=>session.Frame[i*4]==(byte)(argb>>16)&&session.Frame[i*4+1]==(byte)(argb>>8)&&session.Frame[i*4+2]==(byte)argb);
        }
    }
    [Fact]
    public void InvalidTilesAndExcessivePaletteRunsAreRejected()
    {
        var tiles=Map();tiles.Cells![0]=new(4,0);Assert.Throws<InvalidDataException>(tiles.Validate);
        tiles=Map();tiles.Columns=9;tiles.Cells=Enumerable.Range(0,9).Select(i=>new MariaCell(0,i%2)).ToList();
        Assert.Throws<InvalidDataException>(()=>MariaDisplayLayout.Generate(tiles));
    }
    [Fact]
    public async Task EditorPaintsPalettePerCellAndUndoRestoresMap()
    {
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try
        {
            var project=new Project("map",folder);project.WriteText("map.maria.json",Map().Json());
            using var context=new BunitContext();var cut=context.Render<MariaTileEditor>(p=>p.Add(x=>x.Project,project).Add(x=>x.File,"map.maria.json").Add(x=>x.Visible,true));
            cut.FindAll("button").Single(b=>b.TextContent.StartsWith("Tile ")).Click();
            var canvas=cut.Find("div.select-none");canvas.MouseDown(new MouseEventArgs{OffsetX=16,OffsetY=16,Button=0});canvas.MouseUp();
            await cut.InvokeAsync(()=>cut.Instance.Save());
            Assert.Equal(1,MariaTileSet.Parse(project.ReadText("map.maria.json")).Cells![0].Palette);
            cut.FindAll("button").Single(b=>b.TextContent.Contains("Undo")).Click();await cut.InvokeAsync(()=>cut.Instance.Save());
            Assert.Equal(0,MariaTileSet.Parse(project.ReadText("map.maria.json")).Cells![0].Palette);
        }
        finally{Directory.Delete(folder,true);}
    }
}
