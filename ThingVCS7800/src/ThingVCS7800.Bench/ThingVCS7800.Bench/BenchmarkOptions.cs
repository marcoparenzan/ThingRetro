using System.Globalization;

namespace ThingVCS7800.Bench;

public sealed record BenchmarkOptions(bool Pal, int Repetitions, string Output, string? Only, string? ExportDemo = null)
{
    public static BenchmarkOptions Parse(string[] arguments)
    {
        bool pal = false;
        int repetitions = 1;
        string output = @"D:\Dev\BuildArtifacts\logs\vcs7800-bench.txt";
        string? only = null;
        string? exportDemo = null;
        foreach (string argument in arguments)
        {
            if (argument == "--pal")
                pal = true;
            else if (argument.StartsWith("--repeat=", StringComparison.Ordinal))
            {
                if (!int.TryParse(argument[9..], NumberStyles.None, CultureInfo.InvariantCulture, out repetitions)
                    || repetitions is < 1 or > 5)
                    throw new ArgumentException("--repeat must be between 1 and 5.");
            }
            else if (argument.StartsWith("--output=", StringComparison.Ordinal) && argument.Length > 9)
                output = argument[9..];
            else if (argument.StartsWith("--export-demo=", StringComparison.Ordinal) && argument.Length > 14)
                exportDemo = argument[14..];
            else if (argument.StartsWith("--only=", StringComparison.Ordinal) && argument.Length > 7)
                only = argument[7..];
            else
                throw new ArgumentException($"Unknown or empty option: {argument}");
        }
        return new(pal, repetitions, output, only, exportDemo);
    }
}
