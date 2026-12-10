namespace ThingVCS7800.WebStudio.Graphics;

public sealed record MariaConversion(MariaTileSet Tiles, int ChangedPairs, int Columns, int Rows);

// PNG is interpreted at display width: two adjacent source pixels become one 160A pixel.
// The legacy fixed-palette path is kept exact; advanced processing is explicitly opt-in.
public sealed class MariaImageConverter
{
    public MariaConversion Convert(RgbImage image, string mode = "160A", MariaConversionOptions? options = null)
    {
        options?.Validate();
        if (options is { IsDefault: false }) return MariaAdvancedQuantizer.Convert(image, mode, options);
        if (mode == "320A") return Convert320(image);
        if (mode != "160A") return ConvertPacked(image, mode);
        if (image.Width % 8 != 0 || image.Height % 8 != 0)
            throw new InvalidDataException("160A conversion requires PNG dimensions divisible by 8; no cropping is performed");
        int columns = image.Width / 8, rows = image.Height / 8;
        if ((long)columns * rows is < 1 or > 256) throw new InvalidDataException("160A conversion supports at most 256 tiles");
        var set = new MariaTileSet { Tiles = [], Columns = columns };
        uint[] colors = set.Colors.Select(c => (uint)ThingVCS.Maria.ApproximateArgb(c) & 0xFFFFFF).ToArray();
        int changed = 0;
        for (int ty = 0; ty < rows; ty++) for (int tx = 0; tx < columns; tx++)
        {
            var pixels = new int[32];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 4; x++)
            {
                uint a = image[tx * 8 + x * 2, ty * 8 + y], b = image[tx * 8 + x * 2 + 1, ty * 8 + y];
                // Transparent pixels map to background, as code zero is transparent in MARIA.
                if ((a >> 24) < 128) a = colors[0]; else a &= 0xFFFFFF;
                if ((b >> 24) < 128) b = colors[0]; else b &= 0xFFFFFF;
                int code = Enumerable.Range(0, 4).MinBy(c => Distance(a, colors[c]) + Distance(b, colors[c]));
                pixels[y * 4 + x] = code;
                if (a != colors[code] || b != colors[code]) changed++;
            }
            set.Tiles.Add(MariaTileSet.Encode(pixels));
        }
        return new(set, changed, columns, rows);
    }
    static MariaConversion Convert320(RgbImage image)
    {
        if (image.Width % 8 != 0 || image.Height % 8 != 0)
            throw new InvalidDataException("320A conversion requires dimensions divisible by 8; no cropping is performed");
        int columns = image.Width / 8, rows = image.Height / 8;
        if ((long)columns * rows is < 1 or > 256) throw new InvalidDataException("320A conversion supports at most 256 tiles");
        var set = new MariaTileSet { Mode = "320A", Tiles = [], Columns = columns };
        uint[] colors = [ (uint)ThingVCS.Maria.ApproximateArgb(set.Colors[0]) & 0xFFFFFF, (uint)ThingVCS.Maria.ApproximateArgb(set.Colors[2]) & 0xFFFFFF ];
        int changed = 0;
        for (int ty = 0; ty < rows; ty++) for (int tx = 0; tx < columns; tx++)
        {
            var pixels = new int[64];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            {
                uint pixel = image[tx * 8 + x, ty * 8 + y];
                if ((pixel >> 24) < 128) pixel = colors[0]; else pixel &= 0xFFFFFF;
                int code = Distance(pixel, colors[0]) <= Distance(pixel, colors[1]) ? 0 : 1;
                pixels[y * 8 + x] = code;
                if (pixel != colors[code]) changed++;
            }
            set.Tiles.Add(MariaTileSet.Encode(pixels, "320A"));
        }
        return new(set, changed, columns, rows);
    }
    static MariaConversion ConvertPacked(RgbImage image, string mode)
    {
        if (!MariaModeCodec.Supported(mode)) throw new InvalidDataException("Unsupported conversion mode");
        var set = new MariaTileSet { Mode = mode, Tiles = [] };
        int width = set.DisplayWidth, scale = MariaModeCodec.Scale(mode);
        if (image.Width % width != 0 || image.Height % 8 != 0) throw new InvalidDataException($"{mode} requires width divisible by {width} and height divisible by 8; no cropping");
        int columns = image.Width / width, rows = image.Height / 8;
        if ((long)columns * rows is < 1 or > 256) throw new InvalidDataException("Conversion supports at most 256 tiles");
        set.Columns = columns;
        var rendered = new uint[256, width];
        for (int data = 0; data < 256; data++) for (int x = 0; x < width; x++)
            rendered[data, x] = (uint)ThingVCS.Maria.ApproximateArgb(set.PixelColor((byte)data, x / scale, 0)) & 0xffffff;
        int changed = 0;
        for (int ty = 0; ty < rows; ty++) for (int tx = 0; tx < columns; tx++)
        {
            var tile = new byte[8];
            for (int y = 0; y < 8; y++)
            {
                var source = new uint[width];
                for (int x = 0; x < width; x++)
                {
                    uint pixel = image[tx * width + x, ty * 8 + y];
                    source[x] = pixel >> 24 < 128 ? (uint)ThingVCS.Maria.ApproximateArgb(set.Colors[0]) & 0xffffff : pixel & 0xffffff;
                }
                long bestScore = long.MaxValue; int best = 0;
                for (int data = 0; data < 256; data++)
                {
                    long score = 0;
                    for (int x = 0; x < width; x++) score += Distance(source[x], rendered[data, x]);
                    if (score < bestScore) { bestScore = score; best = data; }
                }
                tile[y] = (byte)best;
                for (int x = 0; x < width; x++) if (source[x] != rendered[best, x]) changed++;
            }
            set.Tiles.Add(tile);
        }
        return new(set, changed, columns, rows);
    }
    static int Distance(uint a, uint b)
    {
        int dr = (int)(a >> 16 & 255) - (int)(b >> 16 & 255), dg = (int)(a >> 8 & 255) - (int)(b >> 8 & 255), db = (int)(a & 255) - (int)(b & 255);
        return dr * dr + dg * dg + db * db;
    }
    public (string Path, MariaConversion Result) Save(Project project, string source, string mode = "160A", MariaConversionOptions? options = null)
    {
        if (!source.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Select a PNG");
        var result = Convert(Png.Read(project.ReadBytes(source)), mode, options);
        string path = source[..^4] + (mode == "160A" ? ".maria.json" : "." + mode.ToLowerInvariant() + ".maria.json");
        // Explicitly never overwrite an existing hand-edited tile set.
        using (var output = new StreamWriter(new FileStream(project.FullPath(path), FileMode.CreateNew, FileAccess.Write))) output.Write(result.Tiles.Json());
        return (path, result);
    }
}
