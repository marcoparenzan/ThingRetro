using Bunit;
using ThingVCS7800.WebStudio;
using ThingVCS7800.WebStudio.Graphics;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;
public sealed class MariaSpriteEditorTests
{
    [Fact]
    public async Task DuplicateAnimateSaveAndUndoUseOriginalGalleryControls()
    {
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var project=new Project("test",root);project.WriteText("hero.sprites.maria.json",new MariaSpriteSheet().Json());
            using var context=new BunitContext();context.JSInterop.Mode=JSRuntimeMode.Loose;
            var module=context.JSInterop.SetupModule("./js/sprite-editor.js");module.SetupModule("create",_=>true);
            var cut=context.Render<MariaSpriteEditor>(p=>p.Add(x=>x.Project,project).Add(x=>x.File,"hero.sprites.maria.json").Add(x=>x.Visible,true));
            cut.FindAll("button").First(b=>b.TextContent.Contains("Duplicate")).Click();
            cut.Find("form input").Input("hero_second");cut.Find("form").Submit();
            cut.FindAll("button").First(b=>b.TextContent.Contains("＋ Animation")).Click();
            cut.Find("form input").Input("walk");cut.Find("form").Submit();
            await cut.InvokeAsync(()=>cut.Instance.Save());
            var sheet=MariaSpriteSheet.Parse(project.ReadText("hero.sprites.maria.json"));
            Assert.Equal(2,sheet.Sprites.Count);Assert.Single(sheet.Animations);Assert.Equal(1,sheet.Animations[0].Frames[0]);
            Assert.True(File.Exists(project.FullPath("hero.1.dma.bin")));
            Assert.True(File.Exists(project.FullPath("hero.1.display.json")));
            Assert.Contains("walk_count",project.ReadText("hero.inc"));
            cut.FindAll("button").First(b=>b.TextContent.Contains("Undo")).Click();
            await cut.InvokeAsync(()=>cut.Instance.Save());Assert.Empty(MariaSpriteSheet.Parse(project.ReadText("hero.sprites.maria.json")).Animations);
        }
        finally{Directory.Delete(root,true);}
    }
}
