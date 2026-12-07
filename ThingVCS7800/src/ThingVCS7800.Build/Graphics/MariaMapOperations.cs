namespace ThingVCS7800.WebStudio.Graphics;

public static class MariaMapOperations
{
    public static bool WouldCrop(MariaTileSet set,int columns,int rows)
    {
        ValidateSize(columns,rows);set.Validate();
        return Enumerable.Range(0,set.Cells?.Count ?? set.Tiles.Count).Any(i=>i%set.Columns>=columns || i/set.Columns>=rows);
    }
    static void ValidateSize(int columns,int rows)
    {
        if(columns is < 1 or > 31 || rows is < 1 or > 30)throw new InvalidDataException("Map dimensions must be 1–31 columns and 1–30 rows");
    }
    public static void Resize(MariaTileSet set,int columns,int rows,int tile,int palette)
    {
        ValidateSize(columns,rows);set.Validate();
        if(tile<0||tile>=set.Tiles.Count||(set.Indirect && tile+set.CharacterWidth>set.Tiles.Count)||palette is < 0 or > 7)throw new InvalidDataException("Invalid map pen");
        var cells=new List<MariaCell>(columns*rows);
        for(int y=0;y<rows;y++)for(int x=0;x<columns;x++)
        {
            var old=y<set.RowCount && x<set.Columns?set.CellAt(y,x):new MariaCell(-1,palette);
            cells.Add(old.Tile>=0?old:new(tile,palette));
        }
        set.EnablePalettes();set.Columns=columns;set.Cells=cells;
    }
    public static void Paint(MariaTileSet set,int x,int y,int tile,int palette,bool fill)
    {
        set.Validate();
        if(set.Cells is null||x<0||x>=set.Columns||y<0||y>=set.RowCount||tile<0||tile>=set.Tiles.Count||(set.Indirect && tile+set.CharacterWidth>set.Tiles.Count)||palette is < 0 or > 7)throw new InvalidDataException("Invalid map paint operation");
        int start=y*set.Columns+x;if(start>=set.Cells.Count)return;
        var target=set.Cells[start];var replacement=new MariaCell(tile,palette);
        if(!fill){set.Cells[start]=replacement;return;}
        if(target==replacement)return;
        var queue=new Queue<int>();queue.Enqueue(start);
        while(queue.TryDequeue(out int index))
        {
            if(set.Cells[index]!=target)continue;
            set.Cells[index]=replacement;int column=index%set.Columns;
            if(column>0)queue.Enqueue(index-1);
            if(column+1<set.Columns && index+1<set.Cells.Count)queue.Enqueue(index+1);
            if(index>=set.Columns)queue.Enqueue(index-set.Columns);
            if(index+set.Columns<set.Cells.Count)queue.Enqueue(index+set.Columns);
        }
    }
    public static void Transform(MariaTileSet set,string operation,int tile,int palette,int dx=0,int dy=0)
    {
        set.Validate();
        if(operation is not ("mirror" or "flip" or "slide" or "clear"))throw new InvalidDataException("This transformation is not available for map cells");
        if(set.Cells is null)throw new InvalidDataException("Enable map first");
        Resize(set,set.Columns,set.RowCount,tile,palette);
        var old=set.Cells!.ToArray();int width=set.Columns,height=set.RowCount;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            int sx=operation=="mirror"?width-1-x:operation=="slide"?(x-dx%width+width)%width:x;
            int sy=operation=="flip"?height-1-y:operation=="slide"?(y-dy%height+height)%height:y;
            set.Cells[y*width+x]=operation=="clear"?new(tile,palette):old[sy*width+sx];
        }
    }
}
