namespace ThingVCS7800.WebStudio.Graphics;

public sealed record MariaConversionOptions
{
    public int Brightness { get; init; }
    public double Contrast { get; init; } = 1;
    public bool FloydSteinberg { get; init; }
    public bool ApproximatePalette { get; init; }
    public bool IsDefault => Brightness == 0 && Contrast == 1 && !FloydSteinberg && !ApproximatePalette;

    public void Validate()
    {
        if (Brightness is < -255 or > 255) throw new ArgumentOutOfRangeException(nameof(Brightness), "Brightness must be -255…255");
        if (!double.IsFinite(Contrast) || Contrast is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(Contrast), "Contrast must be finite and 0…4");
    }
}
