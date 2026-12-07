using System.Buffers.Binary;
using System.Security.Cryptography;
using ThingMOS;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public sealed class BrowserSnapshotTests
{
    [Fact]
    public void PayloadRoundTripsMemoryRegistersAndLittleEndianCpu()
    {
        using var machine = new BrowserMachine();
        byte[] rom = DevelopmentRoms.DirectObjects();
        machine.Load(rom, "demo.bin");
        machine.Computer.Board.Write(0x1800, 0x42);
        machine.Computer.Board.Write(0x0480, 0x58);
        machine.Computer.Board.Write(0x21, 0x86);
        var snapshot = machine.CaptureSnapshot();
        byte[] bytes = snapshot.ToBytes();
        var decoded = BrowserMemorySnapshot.FromBytes(bytes);
        Assert.Equal(BrowserMemorySnapshot.Size, bytes.Length);
        Assert.Equal(1, bytes[0]);
        Assert.Equal(rom[0], decoded.Memory[0xc000]);
        Assert.Equal(1, decoded.Valid[0xc000]);
        Assert.Equal(0x42, decoded.Memory[0x1800]);
        Assert.Equal(0x58, decoded.RiotRam[0]);
        Assert.Equal(0x58, decoded.Memory[0x0580]);
        Assert.Equal(0x86, decoded.MariaRegisters[1]);
        Assert.Equal(0, decoded.Valid[0x20]);
        Assert.Equal(0, decoded.Memory[0x20]);
        Assert.Equal(snapshot.Cpu, decoded.Cpu);
        Assert.Equal(snapshot.ToBytes(), decoded.ToBytes());
        Assert.Equal(snapshot.Cpu!.Value.PC,
            BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(BrowserMemorySnapshot.CpuOffset + 5)));
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(BrowserMemorySnapshot.BankOffset)));
        decoded.Memory[0x1800] = 0;
        Assert.Equal<byte?>(0x42, machine.Computer.Board.InspectRam(0x1800));
    }

    [Fact]
    public void CaptureDoesNotChangeMachineHashOrSubsequentExecution()
    {
        using var inspected = new BrowserMachine();
        using var reference = new BrowserMachine();
        foreach (var machine in new[] { inspected, reference })
        {
            machine.Load(DevelopmentRoms.DisplayListInterrupts(), "dli.bin");
            machine.Frame(25);
        }
        byte[] before = SHA256.HashData(inspected.CaptureMemory());
        long clocks = inspected.Computer.Board.MasterClocks;
        int queued = inspected.QueuedSamples;
        for (int i = 0; i < 3; i++)
            Assert.Equal(before, SHA256.HashData(inspected.CaptureMemory()));
        Assert.Equal(clocks, inspected.Computer.Board.MasterClocks);
        Assert.Equal(queued, inspected.QueuedSamples);
        // Also compare future execution; hidden pending CPU/DMA state must not have changed.
        inspected.Frame(40);
        reference.Frame(40);
        Assert.Equal(reference.CaptureMemory(), inspected.CaptureMemory());
        Assert.Equal(reference.FrameRgba(), inspected.FrameRgba());
        Assert.Equal(reference.Computer.Board.MasterClocks, inspected.Computer.Board.MasterClocks);
        Assert.Equal(reference.Computer.Board.Read(0x20), inspected.Computer.Board.Read(0x20));
    }

    [Fact]
    public void SuperGameReportsSelectedBankAndCurrentWindowWithoutSwitching()
    {
        using var machine = new BrowserMachine();
        var rom = new byte[65536];
        rom[2 * 16384] = 0x86;
        var cartridge = new SuperGameCartridge(rom, withRam: true);
        machine.Computer.Board.CartridgeSocket.Insert(cartridge);
        machine.Computer.Board.Write(0x8000, 2);
        machine.Computer.Board.Write(0x4000, 0x58);
        var snapshot = machine.CaptureSnapshot();
        Assert.Equal(2, snapshot.CartridgeBank);
        Assert.Equal(2, cartridge.SelectedBank);
        Assert.Equal(0x86, snapshot.Memory[0x8000]);
        Assert.Equal(0x58, snapshot.Memory[0x4000]);
        Assert.Equal(1, snapshot.Valid[0x4000]);
    }

    [Fact]
    public void PokeyRegistersAreUnavailableButWrappedRomAndBankAreVisible()
    {
        using var machine = new BrowserMachine();
        var rom = new byte[65536];
        rom[16384] = 0x58;
        var cartridge = new PokeyCartridge(rom, superGame: true);
        machine.Computer.Board.CartridgeSocket.Insert(cartridge);
        machine.Computer.Board.Write(0x8000, 1);
        var snapshot = machine.CaptureSnapshot();
        Assert.Equal(1, snapshot.CartridgeBank);
        Assert.Equal(0x58, snapshot.Memory[0x8000]);
        Assert.Equal(0, snapshot.Valid[0x4000]);
        Assert.Equal(0, snapshot.Valid[0x400a]);
        Assert.Equal(0, snapshot.Valid[0x7fff]);
        Assert.Equal(0, cartridge.OscillatorTicks);
    }

    sealed class UnknownCartridge : ICartridgePinout
    {
        public byte Read(ushort address) => throw new InvalidOperationException("Inspection must not call the bus.");
        public void Write(ushort address, byte value) { }
    }

    [Fact]
    public void UnknownChipAndMissingSocketsAreMarkedUnavailable()
    {
        using var machine = new BrowserMachine();
        machine.Computer.Board.CartridgeSocket.Insert(new UnknownCartridge());
        machine.Computer.Board.CpuSocket.Remove();
        machine.Computer.Board.MariaSocket.Remove();
        machine.Computer.Board.RiotSocket.Remove();
        var snapshot = BrowserMemorySnapshot.FromBytes(machine.CaptureMemory());
        Assert.Null(snapshot.Cpu);
        Assert.False(snapshot.MariaPresent);
        Assert.False(snapshot.RiotPresent);
        Assert.Equal(0, snapshot.Valid[0xc000]);
        Assert.Equal(0, snapshot.Valid[0x0480]);
        Assert.Null(snapshot.CartridgeBank);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("mask")]
    [InlineData("unavailable")]
    [InlineData("flags")]
    [InlineData("bank")]
    public void RejectsMalformedPayload(string kind)
    {
        using var machine = new BrowserMachine();
        byte[] bytes = machine.CaptureMemory();
        switch (kind)
        {
            case "version": bytes[0] = 2; break;
            case "mask": bytes[BrowserMemorySnapshot.ValidOffset] = 2; break;
            case "unavailable": bytes[BrowserMemorySnapshot.MemoryOffset + 0x20] = 1; break;
            case "flags": bytes[BrowserMemorySnapshot.FlagsOffset] = 0x80; break;
            case "bank": BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(BrowserMemorySnapshot.BankOffset), -2); break;
        }
        Assert.Throws<InvalidDataException>(() => BrowserMemorySnapshot.FromBytes(bytes));
    }

    [Fact]
    public void LightweightMariaCaptureIsDetachedAndDoesNotInspectTheCartridge()
    {
        using var machine = new BrowserMachine();
        machine.Computer.Board.CartridgeSocket.Insert(new UnknownCartridge());
        machine.Computer.Board.Write(0x21, 0x86);
        byte[] registers = machine.CaptureMariaRegisters();
        Assert.Equal(32, registers.Length);
        Assert.Equal(0x86, registers[1]);
        registers[1] = 0;
        Assert.Equal(0x86, machine.CaptureMariaRegisters()[1]);
        Assert.Equal(0, machine.Computer.Board.MasterClocks);
    }

    [Fact]
    public void RejectsTruncatedPayload()
    {
        Assert.Throws<InvalidDataException>(() => BrowserMemorySnapshot.FromBytes([]));
    }
}
