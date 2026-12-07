using Bunit;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio.Components.Pages;

namespace ThingVCS7800.Web.Tests;

public sealed class MemoryViewerTests
{
    [Fact]
    public void SnapshotIsDetachedAndContainsRamAliasesButNoIo()
    {
        using var session = new WebSession();
        session.Computer.Board.Write(0x2040, 0xA5);
        long clocks = session.Computer.Board.MasterClocks;
        var snapshot = session.SnapshotRam();
        Assert.Equal(65536, snapshot.Length);
        Assert.Equal((byte)0xA5, snapshot[0x2040]);
        Assert.Equal(snapshot[0x2040], snapshot[0x0040]);
        Assert.Null(snapshot[0x0020]);
        Assert.Null(snapshot[0x0284]);
        Assert.Equal(clocks, session.Computer.Board.MasterClocks);
        session.Computer.Board.Write(0x2040, 0x12);
        Assert.Equal((byte)0xA5, snapshot[0x2040]);
    }

    [Fact]
    public void SnapshotAndCloseButtonsWorkWithoutVicViews()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        int snapshots = 0, closes = 0;
        var cut = context.Render<MemoryViewer>(p => p.Add(x => x.Visible, true).Add(x => x.OnSnapshot, () => snapshots++).Add(x => x.OnClose, () => closes++));
        foreach (string label in new[] { "Charset", "Sprites", "Screen", "Bitmap" })
            Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent == label);
        Assert.Contains(cut.FindAll("button"), b => b.TextContent == "Bytes" && !b.HasAttribute("disabled"));
        cut.FindAll("button").First(b => b.TextContent.Contains("Snapshot")).Click();
        Assert.Equal(1, snapshots);
        cut.FindAll("button").Single(b => b.TextContent.Contains("Close")).Click();
        Assert.Equal(1, closes);
    }
}
