namespace ThingMOS;

public readonly record struct Cpu6502State(byte A, byte X, byte Y, byte S, byte P, ushort PC);

public partial class MOS6502
{
    /// <summary>Copies visible registers without executing a cycle or reading the bus.</summary>
    public Cpu6502State InspectState() => new(A, X, Y, SP, Status, PC);
}
