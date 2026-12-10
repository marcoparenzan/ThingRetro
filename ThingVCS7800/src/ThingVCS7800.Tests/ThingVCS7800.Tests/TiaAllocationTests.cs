using ThingVCS;

namespace ThingVCS7800.Tests;

public sealed class TiaAllocationTests
{
    [Fact]
    public void ReadingTwoChannelAudioDoesNotAllocate()
    {
        var audio = new TiaAudio();
        audio.WriteRegister(0x19, 15);
        audio.WriteRegister(0x1a, 3);
        double total = 0;
        for (int i = 0; i < 1000; i++)
            total += audio.AudioLevel;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 4096; i++)
            total += audio.AudioLevel;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.InRange(total, 3057.59, 3057.61);
    }
}
