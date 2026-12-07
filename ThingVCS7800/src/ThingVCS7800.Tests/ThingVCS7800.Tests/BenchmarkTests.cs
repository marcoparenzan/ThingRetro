using ThingVCS;
using ThingVCS7800.Bench;

namespace ThingVCS7800.Tests;

public sealed class BenchmarkTests
{
    [Fact]
    public void MetricsUseTheDeclaredNominalRate()
    {
        var result = new BenchmarkResult("test", 600, 2, 1000, 2000, 0, 0, 0, 0, 60);
        Assert.Equal(300, result.FramesPerSecond);
        Assert.Equal(5, result.RealTimeRatio);
        Assert.Equal(500, result.TicksPerSecond);
    }

    [Theory]
    [InlineData(false, 60, 237896)]
    [InlineData(true, 50, 283296)]
    public void MeasuresTwoFramesAfterWarmup(bool pal, int rate, long masterClocks)
    {
        var result = FrameBenchmark.Run("backdrop", DevelopmentRoms.Backdrop(), false, 2, pal);
        Assert.Equal(2, result.Frames);
        Assert.Equal(rate, result.NominalFrameRate);
        Assert.Equal(masterClocks, result.MasterClocks);
        Assert.True(result.Ticks > 0);
        Assert.True(result.Seconds > 0);
    }

    [Fact]
    public void RejectsEmptyFrameRun()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FrameBenchmark.Run("test", [], false, 0));
    }
}
