using System.Text;

namespace ThingVCS7800.WebStudio.Graphics;

/// <summary>Exports address-independent data; the program still owns palette, DLL and bank placement.</summary>
public static class MariaAssetExporter
{
    public static byte[] DisplayRows(MariaTileSet tiles)
    {
        tiles.Validate();
        int rows = tiles.RowCount;
        int characterWidth = tiles.Indirect ? tiles.CharacterWidth : 1;
        byte[] result = new byte[rows * 8 * tiles.Columns * characterWidth];
        for (int line = 0; line < rows * 8; line++)
            for (int column = 0; column < tiles.Columns; column++)
            {
                int tile = tiles.CellAt(line / 8, column).Tile;
                for (int b = 0; b < characterWidth; b++)
                    if (tile >= 0 && tile + b < tiles.Tiles.Count) result[(line * tiles.Columns + column) * characterWidth + b] = tiles.Tiles[tile + b][line % 8];
            }
        return result;
    }

    public static string LayoutInclude(MariaTileSet tiles, string prefix)
    {
        tiles.Validate();
        if (string.IsNullOrEmpty(prefix) || !(char.IsAsciiLetter(prefix[0]) || prefix[0] == '_') || prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new ArgumentException("Asset prefix must be an assembly identifier.");
        int rows = tiles.RowCount;
        var text = new StringBuilder("; Generated MARIA layout metadata. No CPU addresses or DLL are inferred.\n");
        void Constant(string name, int value) => text.AppendLine($"{prefix}_{name} = ${value:X4}");
        Constant("tile_count", tiles.Tiles.Count);
        Constant("columns", tiles.Columns);
        Constant("scanlines", rows * 8);
        int characterWidth = tiles.Indirect ? tiles.CharacterWidth : 1;
        Constant("row_stride", tiles.Columns * characterWidth);
        Constant("display_pixels", tiles.Columns * tiles.CellDisplayWidth);
        Constant("rows_bytes", rows * 8 * tiles.Columns * characterWidth);
        Constant("indirect", tiles.Indirect ? 1 : 0);
        Constant("cwidth", characterWidth);
        Constant("ctrl", MariaModeCodec.Control(tiles.Mode) | (tiles.Indirect && characterWidth == 2 ? 0x10 : 0));
        Constant("wide_write", MariaModeCodec.WideWrite(tiles.Mode) ? 1 : 0);
        Constant("palette", tiles.ActivePalette);
        Constant("palette_bits", tiles.ActivePalette << 5);
        for (int i = 0; i < 4; i++) Constant($"color{i}", tiles.CurrentColors[i]);
        for (int p = 0; p < 8; p++)
            for (int c = 1; c < 4; c++) Constant($"palette{p}_color{c}", (tiles.Palettes is null ? tiles.Colors : tiles.Palettes[p])[c]);
        text.AppendLine("; .rows.bin: scanline-major bytes, incomplete tile rows padded with zero.");
        text.AppendLine("; .bin: tile-major bytes, eight bytes per tile.");
        text.AppendLine("; Place .rows.bin in ROM; build direct display-list objects yourself.");
        text.AppendLine("; Split rows wider than the display-list object limit; preserve holey-DMA constraints.");
        return text.ToString();
    }

    public static string Prefix(string file)
    {
        string value = Path.GetFileName(file).Replace(".maria.json", "", StringComparison.OrdinalIgnoreCase);
        return "gfx_" + new string(value.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());
    }
}
