using ThingVCS7800.Bench;

namespace ThingVCS7800.Tests;

public sealed class BenchmarkDiagnosticsTests
{
    [Fact]
    public void CpuAccountingIsSeparateFromWallThroughput()
    {
        var result = new BenchmarkResult("fixture", 600, 4, 1000, 2000, 0, 0, 0, 0, 60, 2);
        Assert.Equal(150, result.FramesPerSecond);
        Assert.Equal(2.5, result.RealTimeRatio);
        Assert.Equal(.5, result.CpuCoresUsed);
        Assert.Equal(300, result.FramesPerCpuSecond);
    }

    [Fact]
    public void ZeroCpuTimeIsNotAThroughputClaim()
    {
        var result = new BenchmarkResult("fixture", 2, .001, 1, 4, 0, 0, 0, 0, 60, 0);
        Assert.Null(result.FramesPerCpuSecond);
    }

    [Fact]
    public void CpuAccountingMayIncludeMultipleRuntimeThreads()
    {
        var result = new BenchmarkResult("fixture", 600, 1, 1, 4, 0, 0, 0, 0, 60, 2);
        Assert.Equal(2, result.CpuCoresUsed);
    }

    [Fact]
    public void ParsesExplicitLocalRunOptions()
    {
        var options = BenchmarkOptions.Parse(["--pal", "--repeat=3", "--only=Summer", "--output=run.txt"]);
        Assert.True(options.Pal);
        Assert.Equal(3, options.Repetitions);
        Assert.Equal("Summer", options.Only);
        Assert.Equal("run.txt", options.Output);
    }

    [Fact]
    public void ExportsTheCoreSyntheticFixtureOnlyOnExplicitRequest()
    {
        var options = BenchmarkOptions.Parse(["--export-demo=demo.bin"]);
        Assert.Equal("demo.bin", options.ExportDemo);
        Assert.Null(BenchmarkOptions.Parse([]).ExportDemo);
    }

    [Theory]
    [InlineData("--export-demo=")]
    [InlineData("--repeat=0")]
    [InlineData("--repeat=6")]
    [InlineData("--repeat=abc")]
    [InlineData("--only=")]
    [InlineData("--output=")]
    [InlineData("--invalid")]
    public void RejectsInvalidOptions(string option)
    {
        Assert.Throws<ArgumentException>(() => BenchmarkOptions.Parse([option]));
    }
}
