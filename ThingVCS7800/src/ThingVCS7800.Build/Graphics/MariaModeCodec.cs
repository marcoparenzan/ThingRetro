namespace ThingVCS7800.WebStudio.Graphics;

/// <summary>Byte packing and register-index decoding from Maria.WriteGraphicsByte / DecodePaletteIndex.
/// Transparent cells are evaluated before read-mode decoding, as in the core.</summary>
public static class MariaModeCodec
{
    public static readonly string[] Modes = ["160A", "320A", "160B", "320B", "320C", "320D"];
    public static bool Supported(string mode) => Modes.Contains(mode, StringComparer.Ordinal);
    public static bool WideWrite(string mode) => mode is "160B" or "320B" or "320D";
    public static int Width(string mode) => mode switch { "160A" or "320B" or "320D" => 4, "160B" => 2, "320A" or "320C" => 8, _ => throw new ArgumentException("Unknown MARIA mode") };
    public static int Codes(string mode) => mode switch { "160B" => 16, "320D" => 8, "160A" or "320B" => 4, "320A" or "320C" => 2, _ => throw new ArgumentException("Unknown MARIA mode") };
    public static int Scale(string mode) => mode.StartsWith("160", StringComparison.Ordinal) ? 2 : 1;
    public static int LineCells(string mode) => WideWrite(mode) ? 2 : 4;
    public static byte Control(string mode) => mode switch { "160A" or "160B" => 0x40, "320B" or "320C" => 0x42, "320A" or "320D" => 0x43, _ => throw new ArgumentException("Unknown MARIA mode") };

    public static int[] Decode(byte[] tile, string mode)
    {
        int width = Width(mode);
        if (tile.Length != 8) throw new ArgumentException("Tile must contain eight bytes");
        var pixels = new int[width * 8];
        for (int y = 0; y < 8; y++)
        {
            int data = tile[y];
            for (int x = 0; x < width; x++) pixels[y * width + x] = mode switch
            {
                "160A" => data >> (6 - x * 2) & 3,
                "320A" or "320C" => data >> (7 - x) & 1,
                "160B" => x == 0 ? (data & 12) | (data >> 6) : ((data & 3) << 2) | ((data >> 4) & 3),
                "320B" => ((data >> (7 - x) & 1) << 1) | (data >> (3 - x) & 1),
                "320D" => (x < 2 ? (data & 12) >> 1 : (data & 3) << 1) | (data >> (7 - x) & 1),
                _ => throw new ArgumentException("Unknown mode")
            };
        }
        return pixels;
    }
    public static byte[] Encode(int[] pixels, string mode)
    {
        int width = Width(mode), count = Codes(mode);
        if (pixels.Length != width * 8 || pixels.Any(p => p < 0 || p >= count)) throw new ArgumentException("Invalid pixel codes");
        var bytes = new byte[8];
        for (int y = 0; y < 8; y++)
        {
            int at = y * width, data = 0;
            if (mode == "320D")
            {
                if ((pixels[at] & 6) != (pixels[at + 1] & 6) || (pixels[at + 2] & 6) != (pixels[at + 3] & 6))
                    throw new ArgumentException("320D adjacent pixel pairs share two color bits");
                data = (pixels[at] & 6) << 1 | (pixels[at + 2] & 6) >> 1;
            }
            for (int x = 0; x < width; x++)
            {
                int p = pixels[at + x];
                data |= mode switch
                {
                    "160A" => p << (6 - x * 2),
                    "320A" or "320C" => p << (7 - x),
                    "160B" => x == 0 ? (p & 12) | ((p & 3) << 6) : ((p & 12) >> 2) | ((p & 3) << 4),
                    "320B" => ((p >> 1) << (7 - x)) | ((p & 1) << (3 - x)),
                    "320D" => (p & 1) << (7 - x),
                    _ => 0
                };
            }
            bytes[y] = (byte)data;
        }
        return bytes;
    }
    public static void Paint(int[] pixels, int index, int code, string mode)
    {
        if (index < 0 || index >= pixels.Length || code < 0 || code >= Codes(mode)) throw new ArgumentOutOfRangeException();
        pixels[index] = code;
        if (mode == "320D") pixels[index ^ 1] = (pixels[index ^ 1] & 1) | (code & 6);
    }
    public static int RegisterIndex(byte data, int x, int palette, string mode)
    {
        int width = Width(mode);
        if (x < 0 || x >= width || palette is < 0 or > 7) throw new ArgumentOutOfRangeException();
        bool doubled = (Control(mode) & 3) >= 2;
        int cellNumber = doubled ? x / 2 : x;
        int cell = WideWrite(mode)
            ? (palette << 2 & 16) | (cellNumber == 0 ? (data & 12) | (data >> 6) : ((data & 3) << 2) | ((data >> 4) & 3))
            : (palette << 2) | ((data >> (6 - cellNumber * 2)) & 3);
        if ((cell & 3) == 0) return 0;
        bool second = (x & 1) != 0;
        return (Control(mode) & 3) switch
        {
            2 => (cell & 16) | (second ? ((cell << 1) & 2) | ((cell >> 2) & 1) : (cell & 2) | ((cell >> 3) & 1)),
            3 => (cell & 28) | (second ? (cell << 1) & 2 : cell & 2),
            _ => cell
        };
    }
}
