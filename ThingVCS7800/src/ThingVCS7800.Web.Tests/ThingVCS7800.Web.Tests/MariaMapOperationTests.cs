using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public class MariaMapOperationTests
{
    static MariaTileSet Map()=>new(){Columns=2,Tiles=[new byte[8],new byte[8]],Cells=[new(0,0),new(1,1),new(1,2),new(0,3)]};
    [Fact]
    public void ResizePreservesCoordinatesAndUsesPenForNewCells()
    {
        var set=Map();Assert.False(MariaMapOperations.WouldCrop(set,3,2));
        MariaMapOperations.Resize(set,3,2,1,7);
        Assert.Equal(new MariaCell(1,2),set.Cells![3]);Assert.Equal(new MariaCell(1,7),set.Cells[2]);
        Assert.True(MariaMapOperations.WouldCrop(set,1,1));
        Assert.Throws<InvalidDataException>(()=>MariaMapOperations.Resize(set,32,1,0,0));
    }
    [Theory]
    [InlineData("mirror")]
    [InlineData("flip")]
    public void TransformTwiceRestoresMap(string operation)
    {
        var set=Map();var original=set.Cells!.ToArray();
        MariaMapOperations.Transform(set,operation,0,0);MariaMapOperations.Transform(set,operation,0,0);
        Assert.Equal(original,set.Cells);
    }
    [Fact]
    public void FillRespectsTileAndPaletteBoundaries()
    {
        var set=Map();set.Cells=[new(0,0),new(0,1),new(0,0),new(1,0)];
        MariaMapOperations.Paint(set,0,0,1,7,true);
        Assert.Equal(new MariaCell(1,7),set.Cells[2]);Assert.Equal(new MariaCell(0,1),set.Cells[1]);Assert.Equal(new MariaCell(1,0),set.Cells[3]);
    }
    [Fact]
    public async Task CropNeedsSecondClickAndUndoRestoresDimensions()
    {
        string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try
        {
            var project=new Project("resize",folder);project.WriteText("map.maria.json",Map().Json());
            using var context=new BunitContext();var cut=context.Render<MariaTileEditor>(p=>p.Add(x=>x.Project,project).Add(x=>x.File,"map.maria.json").Add(x=>x.Visible,true));
            cut.FindAll("button").Single(b=>b.TextContent.StartsWith("Tile ")).Click();
            cut.Find("input[aria-label='Map columns']").Change("1");cut.Find("input[aria-label='Map rows']").Change("1");
            cut.FindAll("button").Single(b=>b.TextContent=="Resize map").Click();
            await cut.InvokeAsync(()=>cut.Instance.Save());Assert.Equal(4,MariaTileSet.Parse(project.ReadText("map.maria.json")).Cells!.Count);
            cut.FindAll("button").Single(b=>b.TextContent=="Confirm crop cells").Click();
            await cut.InvokeAsync(()=>cut.Instance.Save());Assert.Single(MariaTileSet.Parse(project.ReadText("map.maria.json")).Cells!);
            cut.FindAll("button").Single(b=>b.TextContent.Contains("Undo")).Click();
            await cut.InvokeAsync(()=>cut.Instance.Save());Assert.Equal(4,MariaTileSet.Parse(project.ReadText("map.maria.json")).Cells!.Count);
        }
        finally{Directory.Delete(folder,true);}
    }
}
