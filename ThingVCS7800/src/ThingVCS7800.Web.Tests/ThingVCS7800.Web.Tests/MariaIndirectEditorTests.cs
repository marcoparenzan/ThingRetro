using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;
public sealed class MariaIndirectEditorTests
{
    [Fact]
    public async Task IndirectControlsExportCharacterPagesAndUndo()
    {
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var project=new Project("map",root);
            var set=new MariaTileSet{Columns=2,Tiles=[new byte[8],Enumerable.Repeat((byte)0x55,8).ToArray()],Cells=[new(0,0),new(0,0)]};
            project.WriteText("map.maria.json",set.Json());
            using var context=new BunitContext();
            var cut=context.Render<MariaTileEditor>(p=>p.Add(x=>x.Project,project).Add(x=>x.File,"map.maria.json").Add(x=>x.Visible,true));
            cut.FindAll("button").First(b=>b.TextContent.StartsWith("Tile ",StringComparison.Ordinal)).Click();
            cut.Find("label[title*='Indirect'] input").Change(true);
            cut.Find("select").Change("2");
            await cut.InvokeAsync(()=>cut.Instance.Save());
            var saved=MariaTileSet.Parse(project.ReadText("map.maria.json"));Assert.True(saved.Indirect);Assert.Equal(2,saved.CharacterWidth);
            Assert.Equal(new byte[]{0,0},project.ReadBytes("map.map.bin"));Assert.Equal(2048,project.ReadBytes("map.chars.bin").Length);
            Assert.Contains("gfx_map_ctrl = $0050",project.ReadText("map.layout.inc"));
            cut.FindAll("button").First(b=>b.TextContent.Contains("Undo",StringComparison.Ordinal)).Click();
            await cut.InvokeAsync(()=>cut.Instance.Save());Assert.Equal(1,MariaTileSet.Parse(project.ReadText("map.maria.json")).CharacterWidth);
        }
        finally{Directory.Delete(root,true);}
    }
}
