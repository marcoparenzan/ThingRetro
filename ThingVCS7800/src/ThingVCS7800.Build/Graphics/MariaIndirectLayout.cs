namespace ThingVCS7800.WebStudio.Graphics;

/// <summary>Eight-line zones, indirect extended headers, character bytes on eight reversed scanline pages.
/// Map bytes are stored after each display-list terminator within the list segment.</summary>
public static class MariaIndirectLayout
{
    public static MariaDisplayLayout Generate(MariaTileSet tiles, MariaPlacement p, bool linear)
    {
        tiles.Validate();
        if (!tiles.Indirect || tiles.Cells is null || tiles.Columns > 31 || tiles.RowCount > 30 || tiles.Columns * tiles.CharacterWidth * MariaModeCodec.LineCells(tiles.Mode) > 160)
            throw new InvalidDataException("Indirect map exceeds the map/line-RAM bounds");
        if (p.Holey is < 0 or > 3 || p.FixedBank is < 0 or > 7 || p.GraphicsBank is < 0 or > 7 || (p.GraphicsAddress & 255) != 0 || p.GraphicsAddress < 0x8000 || p.DllAddress < 0xC000 || p.ListsAddress < 0xC000)
            throw new InvalidDataException("Indirect graphics requires an aligned CHARBASE and fixed-bank DLL/lists");
        if ((p.GraphicsAddress >= 0xC000 && p.GraphicsBank != p.FixedBank) || (!linear && p.GraphicsAddress < 0xC000 && p.GraphicsBank == p.FixedBank) || (linear && (p.FixedBank != 0 || p.GraphicsBank != 0)))
            throw new InvalidDataException("Indirect graphics bank disagrees with CPU window");
        bool Hole(int address) => ((p.Holey & 2) != 0 && (address & 0x9000) == 0x9000) || ((p.Holey & 1) != 0 && (address & 0x8800) == 0x8800);
        byte[] graphics = new byte[8 * 256];
        for (int tile=0;tile<tiles.Tiles.Count;tile++) for(int y=0;y<8;y++)
        {
            int offset=(7-y)*256+tile;
            if(Hole(p.GraphicsAddress+offset))throw new InvalidDataException("Indirect CHARBASE pages intersect holey-DMA suppression; choose another aligned placement");
            graphics[offset]=tiles.Tiles[tile][y];
        }
        var lists = new List<byte>(); var dll = new List<byte>();
        for (int row=0;row<tiles.RowCount;row++)
        {
            int dl=p.ListsAddress+lists.Count;
            var runs=new List<(int Start,int Count,int Palette)>();
            for(int column=0;column<tiles.Columns;)
            {
                int start=column,palette=tiles.CellAt(row,column).Palette;
                while(++column<tiles.Columns && tiles.CellAt(row,column).Palette==palette){}
                runs.Add((start,column-start,palette));
            }
            if(runs.Count>8)throw new InvalidDataException("Indirect map supports at most eight palette runs per row");
            int map=dl+runs.Count*5+2;
            dll.AddRange([(byte)((p.Holey<<5)|7),(byte)(dl>>8),(byte)dl]);
            foreach(var run in runs)
            {
                int pointer=map+run.Start;
                int position=run.Start*tiles.CharacterWidth*MariaModeCodec.LineCells(tiles.Mode);
                lists.AddRange([(byte)pointer,(byte)(MariaModeCodec.WideWrite(tiles.Mode)?0xE0:0x60),(byte)(pointer>>8),(byte)((run.Palette<<5)|(32-run.Count)),(byte)position]);
            }
            lists.AddRange([0,0]);
            for(int column=0;column<tiles.Columns;column++)
            {
                var cell=tiles.CellAt(row,column);
                if(cell.Tile<0)throw new InvalidDataException("Indirect map must be rectangular; fill every cell");
                lists.Add((byte)cell.Tile);
            }
        }
        // Cover the remaining 242-line viewport with blank eight-line zones (last zone is two lines).
        int blank=p.ListsAddress+lists.Count;lists.AddRange([0,0]);
        for(int remaining=242-tiles.RowCount*8;remaining>0;remaining-=8)
            dll.AddRange([(byte)(Math.Min(remaining,8)-1),(byte)(blank>>8),(byte)blank]);
        var layout=new MariaDisplayLayout(new(p.DllAddress,p.FixedBank,dll.ToArray()),new(p.ListsAddress,p.FixedBank,lists.ToArray()),new(p.GraphicsAddress,p.GraphicsBank,graphics),p);
        MariaSegment[] segments=[layout.Dll,layout.Lists,layout.Graphics];
        foreach(var segment in segments)
        {
            int end=segment.Address<0xC000&&!linear?0xC000:0xFFFA;
            if((long)segment.Address+segment.Bytes.Length>end)throw new InvalidDataException("Indirect segment crosses bank or CPU vectors");
        }
        for(int i=0;i<segments.Length;i++)for(int j=i+1;j<segments.Length;j++)
            if(segments[i].Bank==segments[j].Bank && segments[i].Address<segments[j].Address+segments[j].Bytes.Length && segments[j].Address<segments[i].Address+segments[i].Bytes.Length)
                throw new InvalidDataException("Indirect segments overlap");
        return layout;
    }
}
