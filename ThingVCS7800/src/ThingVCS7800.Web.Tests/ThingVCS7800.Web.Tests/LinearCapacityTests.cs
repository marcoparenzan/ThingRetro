using System.Buffers.Binary;
using ThingVCS7800.Web;
using Xunit;

namespace ThingVCS7800.Web.Tests;

public class LinearCapacityTests
{
    [Theory]
    [InlineData(16384, 0xc000)]
    [InlineData(32768, 0x8000)]
    public void CapacitySetsHeaderOriginAndVector(int size, int origin)
    {
        var image = new StudioCompiler().Build($"* = ${origin:X4}\nreset:\n nop\n", "Capacity", size);
        Assert.Equal(size + 128, image.Length);
        Assert.Equal((uint)size, BinaryPrimitives.ReadUInt32BigEndian(image.AsSpan(49)));
        Assert.Equal(0xea, image[128]);
        Assert.Equal(0xff, image[129]);
        Assert.Equal(origin, BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(image.Length - 4)));
        Assert.Equal(0, image[53]);
        Assert.Equal(0, image[54]);
    }

    [Theory]
    [InlineData(8192, 0xe000)]
    [InlineData(32768, 0xc000)]
    [InlineData(16384, 0x8000)]
    public void RejectsUnsupportedCapacityOrOrigin(int size, int origin) =>
        Assert.Throws<ArgumentException>(() => new StudioCompiler().Build($"* = ${origin:X4}\n nop\n", "Invalid", size));
}
