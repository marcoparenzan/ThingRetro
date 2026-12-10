using System.Text.RegularExpressions;

namespace ThingVCS7800.Web.Tests;

// Source-contract checks, not screenshot tests: the Thing64 originals remain the layout authority.
public sealed class StudioLayoutParityTests
{
    static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "Thing64", "src"))) dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
        }
    }
    static string Original(string file) => File.ReadAllText(Path.Combine(Root, "Thing64/src/Thing64.WebStudio/Components", file));
    static string Port(string file) => File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/Components", file));
    static string Normalize(string text)
    {
        text = Regex.Replace(text, @"(?:_content/ThingVCS7800.Web/)?img/thing(?:64|vcs7800)-(logo|chip)[^""\s]*\.(?:png|svg)", "img/brand-$1");
        return Regex.Replace(text.Replace("ThingVCS7800", "Thing64").Replace("thingvcs7800", "thing64"), @"\s+", " ").Trim();
    }

    [Theory]
    [InlineData("Layout/MainLayout.razor")]
    [InlineData("Pages/Home.razor")]
    public void LayoutAndProjectHomeAreCopiedFromThing64(string file)
    {
        string Markup(string text)
        {
            if (file != "Pages/Home.razor") return text;
            // DI/disposal and event logic do not render DOM. Preserve the entire original visible markup.
            text = text.Split("@code", 2)[0];
            // Deliberate new import controls; compare all original markup around them.
            text = Regex.Replace(text, @"\s*<details class=""mt-5"">[\s\S]*?</details>", "");
            return Regex.Replace(text, @"(?m)^@(inject|implements) [^\r\n]+\r?\n", "");
        }
        Assert.Equal(Normalize(Markup(Original(file))), Normalize(Markup(Port(file))));
    }

    [Theory]
    [InlineData("HexViewer")]
    [InlineData("ImageViewer")]
    [InlineData("AssistantPanel")]
    public void ViewerRetainsEveryOriginalClassExpression(string viewer)
    {
        const string pattern = "class=\"([^\"]*)\"";
        Assert.Equal(Regex.Matches(Original($"Pages/{viewer}.razor"), pattern).Select(m => m.Value), Regex.Matches(Port($"Pages/{viewer}.razor"), pattern).Select(m => m.Value));
    }

    [Theory]
    [InlineData("absolute inset-0 flex flex-col overflow-hidden")]
    [InlineData("flex flex-wrap items-center gap-2 border-b border-night-800 bg-night-950 px-3 py-2 text-xs text-night-200")]
    [InlineData("flex min-h-0 flex-1")]
    [InlineData("w-64 shrink-0 overflow-y-auto border-r border-night-800 bg-night-950 p-2 text-xs")]
    [InlineData("min-w-0 flex-1 overflow-auto p-4")]
    [InlineData("relative inline-block select-none")]
    public void SpriteEditorRetainsThing64StructuralGeometry(string classes)
    {
        Assert.Contains(classes, Original("Pages/SpriteEditor.razor"));
        Assert.Contains(classes, Port("Pages/MariaSpriteEditor.razor"));
    }

    [Fact]
    public void MemoryDumpUsesOriginalHostAndPanelClasses()
    {
        const string pattern = "class=\"([^\"]*)\"";
        Assert.Equal(Regex.Matches(Original("Memory/MemoryDump.razor"), pattern).Select(m => m.Value), Regex.Matches(Port("Memory/MemoryDump.razor"), pattern).Select(m => m.Value));
        string js = File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/memory-view.js"));
        Assert.DoesNotContain("window.thing64Mem", js);
        Assert.Contains("export class MemoryDumpRenderer", js);
        Assert.Contains("Selection contains unavailable bytes", js);
    }

    [Fact]
    public void AtariMemoryRendererDoesNotDecodeCommodoreRoms()
    {
        string js = File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/memory-view.js"));
        Assert.DoesNotContain("s.kernal", js);
        Assert.DoesNotContain("s.basic", js);
        Assert.DoesNotContain("snap.port", js);
        Assert.DoesNotContain("vicCharset", js);
        Assert.DoesNotContain("bitmapImage", js);
        Assert.DoesNotContain("copyCharset", js);
        Assert.DoesNotContain("PALETTE", js);
        Assert.Contains("characters: 'ascii'", js);
        Assert.Contains("snap?.ram[address] >= 0", js);
    }

    [Fact]
    public void AtariViewersDoNotExposeCommodoreCharacterEncodings()
    {
        string hex = Port("Pages/HexViewer.razor");
        string dump = Port("Memory/MemoryDump.razor");
        string renderer = File.ReadAllText(Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js/memory-view.js"));
        foreach (string text in new[] { hex, dump, renderer })
        {
            Assert.DoesNotContain("petscii", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("screenCode", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("value=\"screen\"", text);
        }
        Assert.Contains("value=\"ascii\"", hex);
        Assert.Contains("value=\"ascii\"", dump);
    }

    [Fact]
    public void MonacoRegistersAndUsesTheAtariTheme()
    {
        string folder = Path.Combine(Root, "ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/wwwroot/js");
        string definition = File.ReadAllText(Path.Combine(folder, "asm6502.js"));
        string editor = File.ReadAllText(Path.Combine(folder, "editor.js"));
        Assert.Contains("defineTheme('thingvcs7800'", definition);
        Assert.Contains("theme:'thingvcs7800'", editor);
        Assert.DoesNotContain("'thing64'", definition);
        Assert.DoesNotContain("'thing64'", editor);
    }

    [Fact]
    public void ThemeAndFontTokensAreIdentical()
    {
        const string pattern = @"--(?:color|font)-[^;]+;";
        Assert.Equal(Regex.Matches(Original("App.razor"), pattern).Select(m => m.Value), Regex.Matches(Port("App.razor"), pattern).Select(m => m.Value));
    }

    [Theory]
    [InlineData("flex w-64 shrink-0 flex-col border-r border-night-800 bg-night-950 text-sm text-night-100")]
    [InlineData("flex min-w-0 flex-1 flex-col bg-night-900")]
    [InlineData("h-36 shrink-0 overflow-auto border-t border-night-800 bg-night-950 px-3 py-2 font-mono text-xs")]
    public void ProjectPanelGeometryRemainsOriginal(string classes)
    {
        Assert.Contains(classes, Original("Pages/ProjectPage.razor"));
        Assert.Contains(classes, Port("Pages/ProjectPage.razor"));
    }
}
