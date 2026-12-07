using Bunit;
using Microsoft.AspNetCore.Components.Web;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Components.Pages;
using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaModeEditorTests
{
    [Theory]
    [InlineData("160A")]
    [InlineData("160B")]
    [InlineData("320A")]
    [InlineData("320B")]
    [InlineData("320C")]
    [InlineData("320D")]
    public async Task EditorPaintsAndExportsEveryMode(string mode)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var project = new Project("test", folder);
            project.WriteText("tiles.maria.json", new MariaTileSet { Mode = mode }.Json());
            using var context = new BunitContext();
            var cut = context.Render<MariaTileEditor>(p => p.Add(x => x.Project, project).Add(x => x.File, "tiles.maria.json").Add(x => x.Visible, true));
            var drawing = cut.Find("div.select-none");
            drawing.MouseDown(new MouseEventArgs { OffsetX = 1, OffsetY = 1, Button = 0 });
            drawing.MouseUp();
            await cut.InvokeAsync(() => cut.Instance.Save());
            var saved = MariaTileSet.Parse(project.ReadText("tiles.maria.json"));
            Assert.Equal(mode, saved.Mode);
            Assert.Equal(2, saved.Version);
            Assert.NotEqual(0, saved.Tiles[0][0]);
            Assert.Equal(saved.Tiles[0], project.ReadBytes("tiles.bin"));
            Assert.True(File.Exists(project.FullPath("tiles.dll.bin")));
            cut.FindAll("button").First(b => b.TextContent.Contains("Undo")).Click();
            await cut.InvokeAsync(() => cut.Instance.Save());
            Assert.All(MariaTileSet.Parse(project.ReadText("tiles.maria.json")).Tiles[0], b => Assert.Equal(0, b));
        }
        finally { Directory.Delete(folder, true); }
    }
}
