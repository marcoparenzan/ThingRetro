namespace ThingVCS7800.WebStudio.Graphics;

/// <summary>Opt-in quantization. Exhaustive byte search preserves MARIA's shared-bit constraints.
/// Palette inference uses a bounded nearest-hardware-color histogram, not an optimal palette solver.</summary>
internal static class MariaAdvancedQuantizer
{
    static uint Color(byte value) => (uint)ThingVCS.Maria.ApproximateArgb(value) & 0xffffff;
    static double Channel(uint value, int channel) => value >> (16 - 8 * channel) & 255;

    public static MariaConversion Convert(RgbImage image, string mode, MariaConversionOptions options)
    {
        if (!MariaModeCodec.Supported(mode)) throw new InvalidDataException("Unsupported conversion mode");
        int width = MariaModeCodec.Width(mode) * MariaModeCodec.Scale(mode);
        if (image.Width % width != 0 || image.Height % 8 != 0)
            throw new InvalidDataException($"{mode} requires width divisible by {width} and height divisible by 8; no cropping");
        int columns = image.Width / width, rows = image.Height / 8;
        if ((long)columns * rows is < 1 or > 256) throw new InvalidDataException("Conversion supports at most 256 tiles");
        var set = new MariaTileSet { Mode = mode, Columns = columns, Tiles = Enumerable.Range(0, columns * rows).Select(_ => new byte[8]).ToList() };
        int length = image.Width * image.Height;
        var transparent = new bool[length];
        var source = new double[length, 3];
        for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++)
        {
            int at = y * image.Width + x; uint pixel = image[x, y];
            transparent[at] = pixel >> 24 < 128;
            for (int c = 0; c < 3; c++) source[at, c] = transparent[at] ? Channel(Color(0), c)
                : Math.Clamp(Math.Round((Channel(pixel, c) - 127.5) * options.Contrast + 127.5 + options.Brightness, MidpointRounding.AwayFromZero), 0, 255);
        }
        if (options.ApproximatePalette) SelectPalette(set, source, transparent);
        var rendered = new double[256, width, 3];
        var background = new bool[256, width];
        for (int data = 0; data < 256; data++) for (int x = 0; x < width; x++)
        {
            int register = MariaModeCodec.RegisterIndex((byte)data, x / MariaModeCodec.Scale(mode), 0, mode);
            background[data, x] = (register & 3) == 0;
            uint color = Color(set.ColorForIndex(register));
            for (int c = 0; c < 3; c++) rendered[data, x, c] = Channel(color, c);
        }
        var errors = new double[length, 3];
        int changed = 0;
        // Raster order across the whole image, not per tile: diffusion crosses tile edges.
        for (int y = 0; y < image.Height; y++) for (int tx = 0; tx < columns; tx++)
        {
            int start = y * image.Width + tx * width;
            double bestScore = double.PositiveInfinity; int best = 0;
            for (int data = 0; data < 256; data++)
            {
                double score = 0; var carry = new double[3];
                for (int x = 0; x < width; x++)
                {
                    int at = start + x;
                    if (transparent[at])
                    {
                        if (!background[data, x]) { score = double.PositiveInfinity; break; }
                        Array.Clear(carry); continue;
                    }
                    for (int c = 0; c < 3; c++)
                    {
                        double adjusted = Math.Clamp(source[at, c] + errors[at, c] + carry[c], 0, 255);
                        double residual = adjusted - rendered[data, x, c];
                        score += residual * residual;
                        carry[c] = options.FloydSteinberg ? residual * 7 / 16 : 0;
                    }
                }
                // Ascending byte order is the deterministic tie break.
                if (score < bestScore) { bestScore = score; best = data; }
            }
            set.Tiles[y / 8 * columns + tx][y % 8] = (byte)best;
            for (int x = 0; x < width; x++)
            {
                int at = start + x; bool different = false;
                for (int c = 0; c < 3; c++)
                {
                    different |= source[at, c] != rendered[best, x, c];
                    if (!options.FloydSteinberg || transparent[at]) continue;
                    double residual = Math.Clamp(source[at, c] + errors[at, c], 0, 255) - rendered[best, x, c];
                    Diffuse(tx * width + x + 1, y, c, residual * 7 / 16);
                    Diffuse(tx * width + x - 1, y + 1, c, residual * 3 / 16);
                    Diffuse(tx * width + x, y + 1, c, residual * 5 / 16);
                    Diffuse(tx * width + x + 1, y + 1, c, residual / 16);
                }
                if (mode != "160A" && different) changed++;
            }
            if (mode == "160A") for (int x = 0; x < width; x += 2)
            {
                bool different = false;
                for (int c = 0; c < 3; c++) different |= source[start + x, c] != rendered[best, x, c] || source[start + x + 1, c] != rendered[best, x + 1, c];
                if (different) changed++;
            }
        }
        return new(set, changed, columns, rows);

        void Diffuse(int x, int y, int c, double error)
        {
            if (x < 0 || x >= image.Width || y >= image.Height) return;
            int at = y * image.Width + x;
            if (!transparent[at]) errors[at, c] += error;
        }
    }

    static void SelectPalette(MariaTileSet set, double[,] source, bool[] transparent)
    {
        var histogram = new int[256];
        for (int at = 0; at < transparent.Length; at++)
        {
            if (transparent[at]) continue;
            double best = double.PositiveInfinity; int nearest = 0;
            for (int value = 0; value < 256; value++)
            {
                uint color = Color((byte)value); double score = 0;
                for (int c = 0; c < 3; c++) { double d = source[at, c] - Channel(color, c); score += d * d; }
                if (score < best) { best = score; nearest = value; }
            }
            histogram[nearest]++;
        }
        // Background stays $00. Select up to three distinct RGB colors; unfilled slots retain defaults.
        var selected = new HashSet<uint> { Color(0) };
        int slot = set.Mode == "320A" ? 2 : 1;
        foreach (int value in Enumerable.Range(0, 256).Where(v => histogram[v] > 0).OrderByDescending(v => histogram[v]).ThenBy(v => v))
        {
            if (!selected.Add(Color((byte)value))) continue;
            set.Colors[slot++] = (byte)value;
            if (set.Mode == "320A" || slot == 4) break;
        }
    }
}
