using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public sealed class AudioSampleBufferTests
{
    [Fact]
    public void OverflowDropsOldestAndReadWraps()
    {
        var buffer = new AudioSampleBuffer(4);
        buffer.Play([1, 2, 3]);
        short[] first = new short[2];
        Assert.Equal(2, buffer.Read(first));
        Assert.Equal(new short[] { 1, 2 }, first);
        buffer.Play([4, 5, 6, 7]);
        Assert.Equal(1, buffer.DroppedSamples);
        short[] last = new short[5];
        Assert.Equal(4, buffer.Read(last));
        Assert.Equal(new short[] { 4, 5, 6, 7, 0 }, last);
        Assert.Equal(0, buffer.Count);
    }

    [Fact]
    public void OversizedWriteKeepsNewestSamples()
    {
        var buffer = new AudioSampleBuffer(2);
        buffer.Play([1, 2, 3, 4, 5]);
        short[] samples = new short[2];
        Assert.Equal(3, buffer.DroppedSamples);
        Assert.Equal(2, buffer.Read(samples));
        Assert.Equal(new short[] { 4, 5 }, samples);
        buffer.Clear();
        Assert.Equal(0, buffer.Count);
        Assert.Equal(0, buffer.DroppedSamples);
    }

    [Fact]
    public void EmptyReadDoesNotConsumeSamples()
    {
        var buffer = new AudioSampleBuffer(2);
        buffer.Play([1]);
        Assert.Equal(0, buffer.Read(Span<short>.Empty));
        Assert.Equal(1, buffer.Count);
    }

    [Fact]
    public void RejectsInvalidCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioSampleBuffer(0));
    }
}
