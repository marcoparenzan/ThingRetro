namespace ThingVCS7800.WebStudio.Graphics;

public sealed record MariaPlacement(int DllAddress = 0xC100, int ListsAddress = 0xC400,
    int GraphicsAddress = 0xCA00, int FixedBank = 0, int GraphicsBank = 0, int Holey = 0);
public sealed record MariaSegment(int Address, int Bank, byte[] Bytes);
public sealed record MariaDisplayLayout(MariaSegment Dll, MariaSegment Lists, MariaSegment Graphics, MariaPlacement Placement)
{
    public static MariaPlacement DefaultPlacement(MariaTileSet tiles, int bank = 0)
    {
        tiles.Validate();
        if (tiles.Indirect) return new(GraphicsAddress: 0xD000, FixedBank: bank, GraphicsBank: bank);
        bool wide = MariaModeCodec.WideWrite(tiles.Mode);
        int extra = Enumerable.Range(0, tiles.RowCount).Sum(row => Math.Max(0, Runs(tiles,row).Count-1) * (wide ? 40 : 32));
        if (wide) extra += tiles.RowCount * 8; // Extended headers have one extra byte per displayed line.
        int graphics = (0xC400 + 242*6 + extra + 255) & ~255;
        return new(GraphicsAddress:graphics,FixedBank:bank,GraphicsBank:bank);
    }
    static List<(int X,int Width,int Palette)> Runs(MariaTileSet tiles, int row)
    {
        var runs = new List<(int X,int Width,int Palette)>();
        for (int x=0;x<tiles.Columns;)
        {
            int start=x, palette=tiles.CellAt(row,x).Palette;
            while (++x<tiles.Columns && tiles.CellAt(row,x).Palette==palette) { }
            runs.Add((start,x-start,palette));
        }
        if (runs.Count>8) throw new InvalidDataException("At most eight palette runs per map row; reduce palette changes");
        return runs;
    }
    // One-line zones: avoids inferring the game's zone paging/DLI strategy.
    public static MariaDisplayLayout Generate(MariaTileSet tiles, MariaPlacement? placement = null, bool linear = false)
    {
        tiles.Validate(); var p = placement ?? DefaultPlacement(tiles);
        if (tiles.Indirect) return MariaIndirectLayout.Generate(tiles, p, linear);
        int rows = tiles.RowCount;
        if (tiles.Columns > 31 || rows > 30) throw new InvalidDataException("Layout supports at most 31 columns and 30 tile rows; no cropping");
        if (p.Holey is < 0 or > 3 || p.FixedBank is < 0 or > 7 || p.GraphicsBank is < 0 or > 7)
            throw new InvalidDataException("Invalid holey flags or bank index");
        if (p.DllAddress < 0xC000 || p.ListsAddress < 0xC000)
            throw new InvalidDataException("DLL and lists must be in the explicitly selected fixed $C000 bank");
        if (p.GraphicsAddress < 0x8000 || p.GraphicsAddress > 0xFFF9 ||
            (p.GraphicsAddress >= 0xC000 && p.GraphicsBank != p.FixedBank) ||
            (p.GraphicsAddress < 0xC000 && p.GraphicsBank == p.FixedBank && !linear) ||
            (linear && (p.FixedBank != 0 || p.GraphicsBank != 0)))
            throw new InvalidDataException("Graphics bank must match its fixed or switchable CPU window");
        byte[] dll = new byte[242 * 3];
        var lists = new List<byte>();
        byte[] source = MariaAssetExporter.DisplayRows(tiles);
        var graphics = new List<byte>();
        int windowEnd = p.GraphicsAddress < 0xC000 && !linear ? 0xC000 : 0xFFFA;
        bool Hole(int address) => ((p.Holey & 2) != 0 && (address & 0x9000) == 0x9000) || ((p.Holey & 1) != 0 && (address & 0x8800) == 0x8800);
        for (int line = 0; line < 242; line++)
        {
            int list = p.ListsAddress + lists.Count;
            dll[line * 3] = (byte)(p.Holey << 5);
            dll[line * 3 + 1] = (byte)(list >> 8); dll[line * 3 + 2] = (byte)list;
            if (line >= rows * 8) { lists.AddRange(new byte[6]); continue; }
            int address = p.GraphicsAddress + graphics.Count;
            while (address + tiles.Columns <= windowEnd && Enumerable.Range(address, tiles.Columns).Any(Hole))
            { graphics.Add(0); address++; }
            if (address + tiles.Columns > windowEnd) throw new InvalidDataException("Graphics cannot fit its bank without holey-DMA suppression");
            foreach (var run in Runs(tiles,line/8))
            {
                int pointer=address+run.X;
                int position = run.X * MariaModeCodec.LineCells(tiles.Mode);
                if (MariaModeCodec.WideWrite(tiles.Mode))
                    lists.AddRange([(byte)pointer, 0xC0, (byte)(pointer >> 8), (byte)((run.Palette << 5) | (32 - run.Width)), (byte)position]);
                else lists.AddRange([(byte)pointer,(byte)((run.Palette<<5)|(32-run.Width)),(byte)(pointer>>8),(byte)position]);
            }
            lists.AddRange([0,0]);
            for (int x = 0; x < tiles.Columns; x++) graphics.Add(source[line * tiles.Columns + x]);
        }
        var layout = new MariaDisplayLayout(new(p.DllAddress,p.FixedBank,dll), new(p.ListsAddress,p.FixedBank,lists.ToArray()), new(p.GraphicsAddress,p.GraphicsBank,graphics.ToArray()),p);
        MariaSegment[] segments = [layout.Dll, layout.Lists, layout.Graphics];
        foreach (var segment in segments)
        {
            int end = segment.Address < 0xC000 && !linear ? 0xC000 : 0xFFFA;
            if ((long)segment.Address + segment.Bytes.Length > end) throw new InvalidDataException("Segment crosses bank boundary or reserved vectors");
        }
        for (int i = 0; i < segments.Length; i++) for (int j = i + 1; j < segments.Length; j++)
            if (segments[i].Bank == segments[j].Bank && segments[i].Address < segments[j].Address + segments[j].Bytes.Length && segments[j].Address < segments[i].Address + segments[i].Bytes.Length)
                throw new InvalidDataException("MARIA segments overlap in the same bank");
        return layout;
    }
}
