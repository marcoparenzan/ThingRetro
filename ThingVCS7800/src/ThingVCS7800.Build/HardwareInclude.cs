namespace ThingVCS7800.WebStudio;

public static class HardwareInclude
{
    public static string Text { get; } = Read();
    static string Read()
    {
        using var stream = typeof(HardwareInclude).Assembly.GetManifestResourceStream("atari7800.inc")
            ?? throw new InvalidOperationException("Missing Atari hardware include");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
