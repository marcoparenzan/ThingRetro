using System.Text.Json;

namespace ThingVCS7800.WebStudio.Graphics;

public sealed class MariaSprite
{
    public string Name { get; set; } = "sprite_0";
    public string Mode { get; set; } = "160A";
    public int WidthBytes { get; set; } = 2;
    public int Height { get; set; } = 16;
    public int Palette { get; set; }
    public byte[] Data { get; set; } = new byte[32];
    public int PixelWidth => WidthBytes * MariaModeCodec.Width(Mode);
    public int DisplayWidth => PixelWidth * MariaModeCodec.Scale(Mode);
}
public sealed class MariaAnimation
{
    public string Name { get; set; } = "animation_0";
    public int Speed { get; set; } = 5; // ticks of 1/50 second, as in the Thing64 animation controls
    public List<int> Frames { get; set; } = [0];
    public int FrameAt(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (Speed is < 1 or > 255 || Frames.Count == 0) throw new InvalidOperationException("Animation requires a valid speed and at least one frame");
        return Frames[(int)((tick / Speed) % Frames.Count)];
    }
}
public sealed class MariaSpriteSheet
{
    public int Version { get; set; } = 1;
    public MariaTileSet Palette { get; set; } = new();
    public List<MariaSprite> Sprites { get; set; } = [new()];
    public List<MariaAnimation> Animations { get; set; } = [];
    public void Validate()
    {
        if (Palette is null || Sprites is null || Animations is null || Sprites.Any(s => s is null || s.Data is null) || Animations.Any(a => a is null || a.Frames is null)) throw new InvalidDataException("Missing sprite/animation data");
        Palette.Validate();
        if (Version != 1 || Sprites.Count is < 1 or > 64) throw new InvalidDataException("Sprite sheet requires version 1 and 1–64 sprites");
        if (Sprites.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != Sprites.Count) throw new InvalidDataException("Sprite names must be unique");
        foreach (var sprite in Sprites)
        {
            if (!Identifier(sprite.Name) || !MariaModeCodec.Supported(sprite.Mode) || sprite.WidthBytes is < 1 or > 31 || sprite.Height is < 1 or > 240 || sprite.Palette is < 0 or > 7 || sprite.Data.Length != sprite.WidthBytes * sprite.Height)
                throw new InvalidDataException("Invalid sprite name, mode, geometry, palette or byte count");
            if (sprite.Palette != 0 && Palette.Palettes is null) throw new InvalidDataException("Multiple palettes must be enabled before selecting a nonzero palette");
        }
        if (Sprites.Select(s => s.Name).Concat(Animations.Select(a => a.Name)).Distinct(StringComparer.Ordinal).Count() != Sprites.Count + Animations.Count) throw new InvalidDataException("Sprite and animation labels must be unique");
        if (Sprites.Sum(s => s.Data.Length) > 65536 || Animations.Count > 64) throw new InvalidDataException("Sprite sheet exceeds limits");
        foreach (var animation in Animations)
            if (!Identifier(animation.Name) || animation.Speed is < 1 or > 255 || animation.Frames.Count is < 1 or > 256 || animation.Frames.Any(f => f < 0 || f >= Sprites.Count)) throw new InvalidDataException("Invalid animation speed or frame reference");
    }
    static bool Identifier(string? name) => name is { Length: > 0 and <= 64 } && (char.IsAsciiLetter(name[0]) || name[0] == '_') && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
    public string Json() { Validate(); return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }); }
    public static MariaSpriteSheet Parse(string text)
    {
        if (text.Length > 196608) throw new InvalidDataException("Sprite asset exceeds 192 KiB");
        var sheet = JsonSerializer.Deserialize<MariaSpriteSheet>(text) ?? throw new InvalidDataException("Empty sprite sheet");
        sheet.Validate(); return sheet;
    }
    public MariaTileSet TileSet(int index)
    {
        Validate(); var sprite = Sprites[index];
        if ((sprite.Height + 7) / 8 * sprite.WidthBytes > 256) throw new InvalidDataException("Preview tile capacity exceeded");
        var set = new MariaTileSet { Mode = sprite.Mode, Columns = sprite.WidthBytes, ActivePalette = sprite.Palette,
            Colors = (byte[])Palette.Colors.Clone(), Palettes = Palette.Palettes?.Select(p => (byte[])p.Clone()).ToList(), Tiles = [] };
        for (int row = 0; row < (sprite.Height + 7) / 8; row++) for (int column = 0; column < sprite.WidthBytes; column++)
        {
            var tile = new byte[8];
            for (int y = 0; y < 8 && row * 8 + y < sprite.Height; y++) tile[y] = sprite.Data[(row * 8 + y) * sprite.WidthBytes + column];
            set.Tiles.Add(tile);
        }
        return set;
    }
    public string Preview(int index)
    {
        Validate(); var sprite = Sprites[index]; var image = new RgbImage(sprite.DisplayWidth, sprite.Height);
        for (int y = 0; y < sprite.Height; y++) for (int x = 0; x < sprite.DisplayWidth; x++)
        {
            int byteAt = y * sprite.WidthBytes + x / (MariaModeCodec.Width(sprite.Mode) * MariaModeCodec.Scale(sprite.Mode));
            int pixel = x / MariaModeCodec.Scale(sprite.Mode) % MariaModeCodec.Width(sprite.Mode);
            byte color = Palette.ColorForIndex(MariaModeCodec.RegisterIndex(sprite.Data[byteAt], pixel, sprite.Palette, sprite.Mode));
            image[x,y] = (uint)ThingVCS.Maria.ApproximateArgb(color);
        }
        return "data:image/png;base64," + Convert.ToBase64String(Png.Write(image));
    }
    public int[] Decode(int index)
    {
        var sprite = Sprites[index]; var pixels = new int[sprite.PixelWidth * sprite.Height]; int width = MariaModeCodec.Width(sprite.Mode);
        for (int y = 0; y < sprite.Height; y++) for (int column = 0; column < sprite.WidthBytes; column++)
        {
            var tile = new byte[8]; tile[0] = sprite.Data[y * sprite.WidthBytes + column];
            var row = MariaModeCodec.Decode(tile, sprite.Mode);
            Array.Copy(row, 0, pixels, y * sprite.PixelWidth + column * width, width);
        }
        return pixels;
    }
    public void Encode(int index, int[] pixels)
    {
        var sprite = Sprites[index]; if (pixels.Length != sprite.PixelWidth * sprite.Height) throw new ArgumentException("Pixel dimensions mismatch");
        int width = MariaModeCodec.Width(sprite.Mode); var data = new byte[sprite.Data.Length];
        for (int y = 0; y < sprite.Height; y++) for (int column = 0; column < sprite.WidthBytes; column++)
        {
            var tile = new int[width * 8]; Array.Copy(pixels, y * sprite.PixelWidth + column * width, tile, 0, width);
            data[y * sprite.WidthBytes + column] = MariaModeCodec.Encode(tile, sprite.Mode)[0];
        }
        sprite.Data = data;
    }
    public void Transform(int index, string operation, int dx = 0, int dy = 0)
    {
        var sprite = Sprites[index]; var pixels = Decode(index); var result = new int[pixels.Length];
        if (sprite.Mode == "320D") dx *= 2;
        for (int y = 0; y < sprite.Height; y++) for (int x = 0; x < sprite.PixelWidth; x++)
        {
            int sx = operation == "mirror" ? sprite.PixelWidth - x - 1 : (x - dx % sprite.PixelWidth + sprite.PixelWidth) % sprite.PixelWidth;
            int sy = operation == "flip" ? sprite.Height - y - 1 : (y - dy % sprite.Height + sprite.Height) % sprite.Height;
            result[y * sprite.PixelWidth + x] = operation == "clear" ? 0 : pixels[sy * sprite.PixelWidth + sx];
        }
        Encode(index, result);
    }
    public void Paint(int index, int x, int y, int code, bool fill = false)
    {
        Validate(); var sprite = Sprites[index];
        if (x < 0 || x >= sprite.PixelWidth || y < 0 || y >= sprite.Height || code < 0 || code >= MariaModeCodec.Codes(sprite.Mode)) throw new ArgumentOutOfRangeException();
        var source = Decode(index); var pixels = (int[])source.Clone();
        if (!fill) MariaModeCodec.Paint(pixels, y * sprite.PixelWidth + x, code, sprite.Mode);
        else
        {
            int old = source[y * sprite.PixelWidth + x];
            var queue = new Queue<(int X, int Y)>(); queue.Enqueue((x,y)); var visited = new HashSet<int>();
            while (queue.TryDequeue(out var cell))
            {
                if (cell.X < 0 || cell.X >= sprite.PixelWidth || cell.Y < 0 || cell.Y >= sprite.Height) continue;
                int at = cell.Y * sprite.PixelWidth + cell.X;
                if (!visited.Add(at) || source[at] != old) continue;
                MariaModeCodec.Paint(pixels, at, code, sprite.Mode);
                queue.Enqueue((cell.X-1,cell.Y)); queue.Enqueue((cell.X+1,cell.Y)); queue.Enqueue((cell.X,cell.Y-1)); queue.Enqueue((cell.X,cell.Y+1));
            }
        }
        Encode(index, pixels);
    }
    public void Delete(int index)
    {
        if (Sprites.Count == 1) throw new InvalidOperationException("Keep at least one sprite");
        Sprites.RemoveAt(index);
        foreach (var animation in Animations) animation.Frames = animation.Frames.Where(f => f != index).Select(f => f > index ? f - 1 : f).ToList();
        Animations.RemoveAll(a => a.Frames.Count == 0);
    }
}
