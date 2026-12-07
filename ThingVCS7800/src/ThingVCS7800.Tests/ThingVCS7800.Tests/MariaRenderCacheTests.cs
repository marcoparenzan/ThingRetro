using ThingRetroEmu.Video;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public sealed class MariaRenderCacheTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CachedRenderMatchesOriginalFormulaForEveryColor(bool monochrome)
    {
        var chip = new Maria();
        for (int i = 0; i < Maria.FirstVisibleLine * Maria.DotsPerLine + 68; i++)
            chip.Tick();
        for (int color = 0; color < 256; color++)
        {
            chip.WriteRegister(0, (byte)color);
            chip.Tick();
        }
        var board = new Board();
        using var monitor = new BufferedMonitor();
        using var cable = new MonitorCable(board.Video, monitor);
        // Toggle at render time: this must not invalidate or rewrite the indexed framebuffer.
        chip.WriteRegister(28, monochrome ? (byte)0x80 : (byte)0);
        board.Present(chip);
        byte[] rgba = monitor.Rgba();
        for (int color = 0; color < 256; color++)
        {
            int expected = Maria.ApproximateArgb((byte)color, monochrome);
            int offset = color * 4;
            Assert.Equal((byte)(expected >> 16), rgba[offset]);
            Assert.Equal((byte)(expected >> 8), rgba[offset + 1]);
            Assert.Equal((byte)expected, rgba[offset + 2]);
            Assert.Equal(255, rgba[offset + 3]);
        }
    }

    [Fact]
    public void WarmedCommonRgbPresentationDoesNotAllocate()
    {
        var chip = new Maria();
        var board = new Board();
        using var monitor = new BufferedMonitor();
        using var cable = new MonitorCable(board.Video, monitor);
        for (int i = 0; i < 16; i++)
            board.Present(chip);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 8; i++)
            board.Present(chip);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }
}
