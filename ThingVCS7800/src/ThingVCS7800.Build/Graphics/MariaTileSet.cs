using System.Text.Json;

namespace ThingVCS7800.WebStudio.Graphics;

public sealed record MariaCell(int Tile, int Palette);
public sealed class MariaTileSet
{
    public List<MariaCell>? Cells { get; set; }
    public bool Indirect { get; set; }
    public int CharacterWidth { get; set; } = 1;
    [System.Text.Json.Serialization.JsonIgnore]
    public int CellDisplayWidth => DisplayWidth * (Indirect ? CharacterWidth : 1);
    [System.Text.Json.Serialization.JsonIgnore]
    public int RowCount => ((Cells?.Count ?? Tiles.Count) + Columns - 1) / Columns;
    public MariaCell CellAt(int row, int column)
    {
        int index = row * Columns + column;
        return Cells is null ? new(index < Tiles.Count ? index : -1, ActivePalette)
            : index < Cells.Count ? Cells[index] : new(-1, ActivePalette);
    }
    public void EnableMap()
    {
        Validate(); EnablePalettes();
        Cells ??= Enumerable.Range(0, Tiles.Count).Select(i => new MariaCell(i, ActivePalette)).ToList();
    }
    [System.Text.Json.Serialization.JsonPropertyName("version")]
    public int Version { get; set; } = 2;
    public string Mode { get; set; } = "160A";
    public int Width => MariaModeCodec.Width(Mode);
    public int CodeCount => MariaModeCodec.Codes(Mode);
    public int DisplayWidth => Width * MariaModeCodec.Scale(Mode);
    public int Columns { get; set; } = 1;
    public byte[] Colors { get; set; } = [0x00, 0x36, 0x86, 0xCE];
    // Null preserves the legacy single-palette file format.
    public List<byte[]>? Palettes { get; set; }
    public int ActivePalette { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public byte[] CurrentColors => Palettes is null ? Colors : Palettes[ActivePalette];
    public void EnablePalettes()
    {
        Validate();
        Palettes ??= Enumerable.Range(0, 8).Select(_ => (byte[])Colors.Clone()).ToList();
    }
    public void SetColor(int index, byte value)
    {
        Validate();
        if (index is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(index));
        CurrentColors[index] = value;
        if (index == 0)
        {
            Colors[0] = value;
            if (Palettes is not null) foreach (var palette in Palettes) palette[0] = value;
        }
    }
    public List<byte[]> Tiles { get; set; } = [new byte[8]];
    public void Validate()
    {
        if (Version is not (1 or 2) || !MariaModeCodec.Supported(Mode) || Columns is < 1 or > 256 || Colors is not { Length: 4 } || Tiles is null || Tiles.Count is < 1 or > 256 || Tiles.Any(t => t is not { Length: 8 }))
            throw new InvalidDataException("Expected a supported MARIA mode, version 1/2, four palette bytes and 1–256 eight-byte tiles");
        if (Cells is not null && (Cells.Count is < 1 or > 930 || Cells.Any(c => c is null || c.Tile < 0 || c.Tile >= Tiles.Count || c.Palette is < 0 or > 7)))
            throw new InvalidDataException("Map requires 1–930 cells with valid tile and palette indices");
        if (CharacterWidth is not (1 or 2) || (Indirect && (Cells is null || Cells.Any(c => c.Tile + CharacterWidth > Tiles.Count))))
            throw new InvalidDataException("Indirect maps require valid character references and CWIDTH 1/2; two-byte characters need the next tile byte");
        if (ActivePalette is < 0 or > 7 || (Palettes is null && ActivePalette != 0) ||
            (Palettes is not null && (Palettes.Count != 8 || Palettes.Any(p => p is not { Length: 4 } || p[0] != Colors[0]))))
            throw new InvalidDataException("Expected eight palettes with a shared background and active index 0–7");
    }
    public static MariaTileSet Parse(string json)
    {
        if (json.Length > 65536) throw new InvalidDataException("Graphics asset exceeds 64 KiB");
        var result = JsonSerializer.Deserialize<MariaTileSet>(json) ?? throw new InvalidDataException("Empty graphics asset");
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("version", out _)) result.Version = 1;
        result.Validate(); return result;
    }
    public string Json() { Validate(); Version = 2; return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }); }
    public static int[] Decode(byte[] tile, string mode = "160A") => MariaModeCodec.Decode(tile, mode);
    public static byte[] Encode(int[] pixels, string mode = "160A") => MariaModeCodec.Encode(pixels, mode);
    public static int[] Transform(int[] pixels, string operation, int dx = 0, int dy = 0, string mode = "160A")
    {
        _ = Encode(pixels, mode);
        int width = MariaModeCodec.Width(mode), max = MariaModeCodec.Codes(mode) - 1;
        if (mode == "320D" && operation == "slide") dx *= 2; // Shift paired color attributes together.
        var result = new int[width * 8];
        for (int y = 0; y < 8; y++) for (int x = 0; x < width; x++)
        {
            int sx = operation == "mirror" ? width - 1 - x : operation == "slide" ? (x - dx % width + width) % width : x;
            int sy = operation == "flip" ? 7 - y : operation == "slide" ? (y - dy % 8 + 8) % 8 : y;
            result[y * width + x] = operation == "invert" ? max - pixels[sy * width + sx] : operation == "clear" ? 0 : pixels[sy * width + sx];
        }
        return result;
    }
    public static void Fill(int[] pixels, int x, int y, int color, string mode = "160A")
    {
        _ = Encode(pixels, mode);
        int width = MariaModeCodec.Width(mode), count = MariaModeCodec.Codes(mode);
        if (x < 0 || x >= width || y is < 0 or >= 8 || color < 0 || color >= count) throw new ArgumentOutOfRangeException();
        int old = pixels[y * width + x]; if (old == color) return;
        var queue = new Queue<(int X, int Y)>(); queue.Enqueue((x, y));
        while (queue.TryDequeue(out var p))
        {
            if (p.X < 0 || p.X >= width || p.Y is < 0 or >= 8 || pixels[p.Y * width + p.X] != old) continue;
            MariaModeCodec.Paint(pixels, p.Y * width + p.X, color, mode);
            queue.Enqueue((p.X - 1, p.Y)); queue.Enqueue((p.X + 1, p.Y)); queue.Enqueue((p.X, p.Y - 1)); queue.Enqueue((p.X, p.Y + 1));
        }
    }
    public byte ColorForIndex(int index)
    {
        if ((index & 3) == 0) return Colors[0];
        return (Palettes is null ? Colors : Palettes[index / 4])[index & 3];
    }
    public byte PixelColor(byte data, int x, int palette) => ColorForIndex(MariaModeCodec.RegisterIndex(data, x, palette, Mode));
    public byte CodeColor(int code)
    {
        var pixels = Enumerable.Repeat(code, Width * 8).ToArray();
        return PixelColor(Encode(pixels, Mode)[0], 0, ActivePalette);
    }
    public string Preview(int tile)
    {
        Validate(); var image = new RgbImage(DisplayWidth, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < DisplayWidth; x++)
            image[x, y] = (uint)ThingVCS.Maria.ApproximateArgb(PixelColor(Tiles[tile][y], x / MariaModeCodec.Scale(Mode), ActivePalette));
        return "data:image/png;base64," + Convert.ToBase64String(Png.Write(image));
    }
    public string MapPreview()
    {
        Validate(); var image = new RgbImage(Columns * CellDisplayWidth, RowCount * 8);
        for (int row = 0; row < RowCount; row++) for (int column = 0; column < Columns; column++)
        {
            var cell = CellAt(row, column);
            for (int y = 0; y < 8; y++) for (int x = 0; x < CellDisplayWidth; x++)
                image[column * CellDisplayWidth + x, row * 8 + y] = (uint)ThingVCS.Maria.ApproximateArgb(cell.Tile < 0 ? Colors[0] : PixelColor(Tiles[cell.Tile + x / DisplayWidth][y], x % DisplayWidth / MariaModeCodec.Scale(Mode), cell.Palette));
        }
        return "data:image/png;base64," + Convert.ToBase64String(Png.Write(image));
    }
    public string Assembly() => $"; MARIA {Mode}: {Width} pixels per byte. Configure palette and DLL in the program.\n" + string.Join("\n", Tiles.Select((t, i) => $"tile_{i:D3}:\n    .byte " + string.Join(",", t.Select(b => $"${b:X2}")))) + "\n";
}
