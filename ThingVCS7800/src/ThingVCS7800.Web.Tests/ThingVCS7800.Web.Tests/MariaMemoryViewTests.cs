using Bunit;
using ThingVCS7800.WebStudio.Components.Memory;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaMemoryViewTests
{
    [Fact]
    public async Task BrowserSnapshotEnablesThreeViewsWithoutSendingMemoryBack()
    {
        using var context=new BunitContext();context.JSInterop.Mode=JSRuntimeMode.Loose;
        var dump=context.JSInterop.SetupModule("./js/memory-view.js");dump.SetupModule("create",_=>true);
        var module=context.JSInterop.SetupModule("./js/memory-maria.js");module.SetupModule("create",_=>true);
        var cut=context.Render<MemoryViewer>(p=>p.Add(x=>x.Visible,true));
        await cut.InvokeAsync(()=>cut.Instance.SnapshotTaken());
        Assert.Equal(3,cut.FindComponents<MemoryMariaView>().Count);
        cut.FindAll("button").First(b=>b.TextContent=="Graphics").Click();
        Assert.True(cut.FindComponents<MemoryMariaView>().Single(c=>c.Instance.Kind=="graphics").Instance.Active);
        cut.FindAll("button").First(b=>b.TextContent=="Display list").Click();
        Assert.True(cut.FindComponents<MemoryMariaView>().Single(c=>c.Instance.Kind=="dll").Instance.Active);
        foreach(var invocation in module.Invocations.Where(i=>i.Identifier=="create"))
            Assert.DoesNotContain(invocation.Arguments,a=>a is byte[] or short[]);
    }
    [Fact]
    public async Task AsMariaAndAddressLinksKeepSettingsAndControlsSynchronized()
    {
        using var context=new BunitContext();context.JSInterop.Mode=JSRuntimeMode.Loose;
        var module=context.JSInterop.SetupModule("./js/memory-maria.js");var renderer=module.SetupModule("create",_=>true);
        renderer.Setup<MemoryMariaView.ViewSettings>("fromMaria",_=>true).SetResult(new(0xd700,2,8,-256,7,242,"160A"));
        int selected=-1;
        var cut=context.Render<MemoryMariaView>(p=>p.Add(x=>x.Active,true).Add(x=>x.Kind,"graphics").Add(x=>x.OnInspectAddress,a=>selected=a));
        cut.Find("button").Click();
        Assert.Equal("D700",cut.Find("input").GetAttribute("value"));
        Assert.Equal("160A",cut.Find("select").GetAttribute("value"));
        await cut.InvokeAsync(()=>cut.Instance.InspectAddress(0xc400));Assert.Equal(0xc400,selected);
        await cut.InvokeAsync(()=>cut.Instance.Jump(0xc100));Assert.Equal("C100",cut.Find("input").GetAttribute("value"));
    }
}
