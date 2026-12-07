using ThingVCS7800.WebStudio.Graphics;

namespace ThingVCS7800.WebStudio;

/// <summary>Strict by default; fitting a whole capture requires explicit opt-in and UI confirmation.</summary>
public static class CaptureAssetWriter
{
    public sealed class PreparedCapture
    {
        internal PreparedCapture(string source, string mode, RgbImage image, CaptureFitDimensions dimensions)
        { Source = source; Mode = mode; Image = image; Dimensions = dimensions; }
        internal string Source { get; }
        internal string Mode { get; }
        internal RgbImage Image { get; }
        public CaptureFitDimensions Dimensions { get; }
    }

    // Read and plan only: no resampling, quantization or writes before the user confirms.
    public static PreparedCapture PrepareFit(Project project, string source, string mode)
    {
        if (!source.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Select a PNG");
        var image = Png.Read(project.ReadBytes(source));
        return new(source, mode, image, CaptureImageFit.Plan(image.Width, image.Height, mode));
    }

    public static (string Path, MariaConversion Result) Save(Project project, PreparedCapture prepared, MariaImageConverter converter, MariaConversionOptions? options = null)
    {
        var result = converter.Convert(CaptureImageFit.Resize(prepared.Image, prepared.Dimensions), prepared.Mode, options);
        // Confirm previewability before creating any output.
        _ = new MariaPreviewBuilder().Build(result.Tiles, "Capture");
        return WriteUnique(project, prepared.Source, prepared.Mode, result);
    }

    public static (string Path, MariaConversion Result) Save(Project project, string source, string mode, MariaImageConverter converter, bool fitToConverter = false, MariaConversionOptions? options = null)
    {
        options?.Validate();
        if (fitToConverter) return Save(project, PrepareFit(project, source, mode), converter, options);
        if (!source.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Select a PNG");
        var result = converter.Convert(Png.Read(project.ReadBytes(source)), mode, options);
        return WriteUnique(project, source, mode, result);
    }

    static (string Path, MariaConversion Result) WriteUnique(Project project, string source, string mode, MariaConversion result)
    {
        string stem = source[..^4] + (mode == "160A" ? "" : "." + mode.ToLowerInvariant());
        string json = result.Tiles.Json();
        for (int suffix = 0; ; suffix++)
        {
            string path = stem + (suffix == 0 ? "" : $"-{suffix}") + ".maria.json";
            FileStream output;
            try { output = new FileStream(project.FullPath(path), FileMode.CreateNew, FileAccess.Write); }
            catch (IOException) when (File.Exists(project.FullPath(path))) { continue; }
            using (var writer = new StreamWriter(output)) writer.Write(json);
            return (path, result);
        }
    }
}
