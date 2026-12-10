using System.Buffers.Binary;
using ThingMOS;

namespace ThingVCS7800.A7800;

/// <summary>Detached version-1 browser inspection payload. Offsets and integers are fixed and little endian.</summary>
public sealed record BrowserMemorySnapshot(byte[] Memory, byte[] Valid, byte[] MariaRegisters, byte[] RiotRam,
    bool MariaPresent, bool RiotPresent, Cpu6502State? Cpu, int? CartridgeBank)
{
    public const byte CurrentVersion = 1;
    public byte Version => CurrentVersion;
    public const int MemoryOffset = 1;
    public const int ValidOffset = MemoryOffset + 65536;
    public const int MariaOffset = ValidOffset + 65536;
    public const int RiotOffset = MariaOffset + 32;
    public const int FlagsOffset = RiotOffset + 128;
    public const int CpuOffset = FlagsOffset + 1;
    public const int BankOffset = CpuOffset + 7;
    public const int Size = BankOffset + 4;

    public byte[] ToBytes()
    {
        if (Memory.Length != 65536 || Valid.Length != 65536 || MariaRegisters.Length != 32 || RiotRam.Length != 128)
            throw new InvalidDataException("Invalid snapshot array sizes.");
        ValidateMemory(Memory, Valid);
        if (CartridgeBank is < 0)
            throw new InvalidDataException("Invalid cartridge bank.");
        var bytes = new byte[Size];
        bytes[0] = Version;
        Memory.CopyTo(bytes, MemoryOffset);
        Valid.CopyTo(bytes, ValidOffset);
        MariaRegisters.CopyTo(bytes, MariaOffset);
        RiotRam.CopyTo(bytes, RiotOffset);
        bytes[FlagsOffset] = (byte)((Cpu.HasValue ? 1 : 0) | (MariaPresent ? 2 : 0) | (RiotPresent ? 4 : 0));
        if (Cpu is { } cpu)
        {
            bytes[CpuOffset] = cpu.A;
            bytes[CpuOffset + 1] = cpu.X;
            bytes[CpuOffset + 2] = cpu.Y;
            bytes[CpuOffset + 3] = cpu.S;
            bytes[CpuOffset + 4] = cpu.P;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(CpuOffset + 5), cpu.PC);
        }
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(BankOffset), CartridgeBank ?? -1);
        return bytes;
    }

    public static BrowserMemorySnapshot FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size || bytes[0] != CurrentVersion)
            throw new InvalidDataException("Unknown snapshot version or size.");
        byte flags = bytes[FlagsOffset];
        int bank = BinaryPrimitives.ReadInt32LittleEndian(bytes[BankOffset..]);
        if ((flags & ~7) != 0 || bank < -1)
            throw new InvalidDataException("Invalid snapshot flags or bank.");
        byte[] memory = bytes.Slice(MemoryOffset, 65536).ToArray();
        byte[] valid = bytes.Slice(ValidOffset, 65536).ToArray();
        ValidateMemory(memory, valid);
        Cpu6502State? cpu = (flags & 1) == 0 ? null : new(bytes[CpuOffset], bytes[CpuOffset + 1],
            bytes[CpuOffset + 2], bytes[CpuOffset + 3], bytes[CpuOffset + 4],
            BinaryPrimitives.ReadUInt16LittleEndian(bytes[(CpuOffset + 5)..]));
        return new(memory, valid, bytes.Slice(MariaOffset, 32).ToArray(), bytes.Slice(RiotOffset, 128).ToArray(),
            (flags & 2) != 0, (flags & 4) != 0, cpu, bank == -1 ? null : bank);
    }

    static void ValidateMemory(byte[] memory, byte[] valid)
    {
        for (int address = 0; address < memory.Length; address++)
        {
            if (valid[address] > 1 || (valid[address] == 0 && memory[address] != 0))
                throw new InvalidDataException("Unavailable memory must be zero with a binary validity mask.");
        }
    }
}
