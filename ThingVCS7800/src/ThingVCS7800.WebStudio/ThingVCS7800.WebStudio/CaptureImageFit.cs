using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.WebStudio;

public sealed record CaptureFitDimensions(int OriginalWidth, int OriginalHeight, int Width, int Height)
{
    public bool Resized => Width != OriginalWidth || Height != OriginalHeight;
    public string Confirmation => $"Original PNG: {OriginalWidth}×{OriginalHeight} pixels. Target: {Width}×{Height} pixels. " +
        (Resized ? "Opt in to fit-to-converter: lossy nearest-neighbor resize of the whole image, without cropping. Aspect ratio is approximated by tile-aligned dimensions. " : "No resize required. ");
}

/// <summary>Fits display pixels, not logical codec pixels. Strict conversion is deliberately separate.</summary>
public static class CaptureImageFit
{
    public static CaptureFitDimensions Plan(int width, int height, string mode)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (!MariaModeCodec.Supported(mode)) throw new InvalidDataException("Unsupported conversion mode");
        int tileWidth = MariaModeCodec.Width(mode) * MariaModeCodec.Scale(mode);
        if (width % tileWidth == 0 && height % 8 == 0 && width / tileWidth <= 31 && height / 8 <= 30 && (long)(width / tileWidth) * (height / 8) <= 256)
            return new(width, height, width, height);

        // Largest continuous uniform fit, then find the aligned rectangle closest to it.
        // Relative squared distance treats both axes equally and avoids preferring tiny exact-ratio images.
        double scale = Math.Min(1, Math.Min(31d * tileWidth / width, Math.Min(240d / height, Math.Sqrt(256d * tileWidth * 8 / ((double)width * height)))));
        double idealWidth = Math.Max(tileWidth, width * scale), idealHeight = Math.Max(8, height * scale);
        double best = double.PositiveInfinity;
        int targetWidth = tileWidth, targetHeight = 8;
        for (int columns = 1; columns <= 31 && columns * tileWidth <= Math.Max(width, tileWidth); columns++)
        for (int rows = 1; rows <= 30 && rows * 8 <= Math.Max(height, 8); rows++)
        {
            if (columns * rows > 256) continue;
            int w = columns * tileWidth, h = rows * 8;
            double score = Math.Pow(w / idealWidth - 1, 2) + Math.Pow(h / idealHeight - 1, 2);
            if (score < best || (score == best && w * h > targetWidth * targetHeight))
            {
                best = score; targetWidth = w; targetHeight = h;
            }
        }
        return new(width, height, targetWidth, targetHeight);
    }

    public static RgbImage Resize(RgbImage source, CaptureFitDimensions dimensions)
    {
        if (source.Width != dimensions.OriginalWidth || source.Height != dimensions.OriginalHeight)
            throw new ArgumentException("Fit dimensions do not match the source image");
        if (!dimensions.Resized) return source;
        var target = new RgbImage(dimensions.Width, dimensions.Height);
        // Sample pixel centers, preserving ARGB exactly (including fully transparent RGB).
        for (int y = 0; y < target.Height; y++)
        for (int x = 0; x < target.Width; x++)
            target[x, y] = source[(int)(((2L * x + 1) * source.Width) / (2L * target.Width)), (int)(((2L * y + 1) * source.Height) / (2L * target.Height))];
        return target;
    }
}
