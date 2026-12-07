namespace ThingVCS7800.WebStudio.Components.Memory;

// Settings only: no memory, emulator or I/O references.
public sealed class MemoryInspectionOptions
{
    public string Inspection { get; set; } = "bytes";
    public string Mode { get; set; } = "160A";
    public bool DllFromRegisters { get; set; } = true;
    public int Lines { get; set; } = 242;
    public int Palette { get; set; }
    public int Width { get; set; } = 8;
    public int Height { get; set; } = 8;
    public int Stride { get; set; } = 8;

    public Dictionary<string, object?> Settings() => new()
    {
        ["inspection"] = Inspection, ["mode"] = Mode, ["dllFromRegisters"] = DllFromRegisters,
        ["lines"] = Math.Clamp(Lines, 1, 312), ["palette"] = Math.Clamp(Palette, 0, 7),
        ["width"] = Math.Clamp(Width, 1, 64), ["height"] = Math.Clamp(Height, 1, 256),
        ["stride"] = Math.Clamp(Stride, -65535, 65535),
    };
}
