using ThingVCS;
using ThingVCS7800.Bench;

namespace ThingVCS7800.Tests;

public sealed class MariaDmaAllocationTests
{
    [Theory]
    [InlineData("direct", false)]
    [InlineData("indirect", false)]
    [InlineData("160B", false)]
    [InlineData("320C", false)]
    [InlineData("DLI", false)]
    [InlineData("direct", true)]
    [InlineData("DLI", true)]
    public void CompletedDmaLinesReuseTheIteratorWithoutAllocating(string fixture, bool pal)
    {
        byte[] rom = fixture switch
        {
            "direct" => DevelopmentRoms.DirectObjects(),
            "indirect" => DevelopmentRoms.IndirectObjects(),
            "160B" => DevelopmentRoms.WriteModeObjects(),
            "320C" => DevelopmentRoms.WriteModeObjects(3),
            "DLI" => DevelopmentRoms.DisplayListInterrupts(activeLines: pal ? 292 : 242),
            _ => throw new ArgumentException(fixture)
        };
        // The connected RGB/audio path and 30-frame warm-up match the performance benchmark.
        var result = FrameBenchmark.Run(fixture, rom, false, 3, pal);
        Assert.Equal(0, result.AllocatedBytes);
    }
}
