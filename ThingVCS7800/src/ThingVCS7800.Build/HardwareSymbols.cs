using System.Text.RegularExpressions;

namespace ThingVCS7800.WebStudio;

public sealed record HardwareSymbol(string Name, int Address, string Description);

public static partial class HardwareSymbols
{
    public static IReadOnlyList<HardwareSymbol> All { get; } = Parse(HardwareInclude.Text);
    public static IReadOnlyList<HardwareSymbol> Parse(string include) => Equate().Matches(include).Select(m =>
    {
        string name = m.Groups[1].Value;
        int address = Convert.ToInt32(m.Groups[2].Value, 16);
        string description = name switch
        {
            "BACKGRND" => "MARIA shared background color",
            "DPPH" => "MARIA display-list-list pointer high byte",
            "DPPL" => "MARIA display-list-list pointer low byte",
            "CTRL" => "MARIA DMA and read-mode control",
            "CHARBASE" => "MARIA indirect character graphics page",
            "WSYNC" => "Wait for the next scanline",
            "MSTAT" => "MARIA vertical blank status",
            "SWCHA" => "RIOT joystick direction port, active-low contacts",
            "SWCHB" => "RIOT console switch port",
            _ when name.StartsWith('P') => "MARIA palette color register",
            _ when name.StartsWith("AUD", StringComparison.Ordinal) => "TIA audio channel register",
            _ => "Atari 7800 hardware register"
        };
        return new HardwareSymbol(name, address, description);
    }).ToArray();

    [GeneratedRegex(@"(?m)^([A-Z][A-Z0-9]*)\s*=\s*\$([0-9A-Fa-f]{4})\s*$")]
    private static partial Regex Equate();
}
