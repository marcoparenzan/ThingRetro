using System.Globalization;
using System.Runtime.InteropServices;
using ThingVCS;
using ThingVCS7800.Bench;

BenchmarkOptions options;
try
{
    options = BenchmarkOptions.Parse(args);
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
    return;
}
if (options.ExportDemo is not null)
{
    string demoPath = Path.GetFullPath(options.ExportDemo);
    Directory.CreateDirectory(Path.GetDirectoryName(demoPath)!);
    File.WriteAllBytes(demoPath, DevelopmentRoms.DirectObjects());
    Console.WriteLine($"Synthetic direct-object fixture: {demoPath}");
    return;
}
var lines = new List<string>
{
    $"UTC: {DateTime.UtcNow:O}",
    $"Runtime: {RuntimeInformation.FrameworkDescription}; {RuntimeInformation.OSDescription}; {RuntimeInformation.ProcessArchitecture}",
    $"30 warm-up frames, 600 measured frames; {options.Repetitions} repetition(s); video and 44100 Hz audio connected.",
    "Use Release desktop JIT. Nominal real-time reference: 60 NTSC / 50 PAL.",
    "CPU time is process-wide (includes runtime/JIT/GC threads); cores = CPU seconds / wall seconds, not whole-PC utilization.",
    "CPU time resolution can be coarse for short runs. CPU-normalized fps is not real-time throughput.",
    "Allocations are current-thread and GC counts process-wide, sampled before process diagnostics.",
    "name | round | wall s | CPU s | CPU cores | fps/CPU s | wall fps | real-time | Tick/s | master clocks | allocated bytes | GC 0/1/2"
};
string suffix = options.Pal ? "PAL" : "NTSC";
var cases = new List<(string Name, byte[] Rom, bool A78)>
{
    ("backdrop", DevelopmentRoms.Backdrop(), false),
    ("direct", DevelopmentRoms.DirectObjects(), false),
    ("indirect", DevelopmentRoms.IndirectObjects(), false),
    ("160B", DevelopmentRoms.WriteModeObjects(), false),
    ("320C", DevelopmentRoms.WriteModeObjects(3), false),
    ("DLI", DevelopmentRoms.DisplayListInterrupts(activeLines: options.Pal ? 292 : 242), false),
    ("TIA", DevelopmentRoms.TiaSound(), false)
};
var directory = new DirectoryInfo(AppContext.BaseDirectory);
string? summer = null;
while (directory is not null)
{
    string candidate = Path.Combine(directory.FullName, "Summer Games (1987) (Atari) [!].a78");
    if (File.Exists(candidate))
    {
        summer = candidate;
        break;
    }
    directory = directory.Parent;
}
if (summer is not null)
    cases.Add(("Summer Games (local)", File.ReadAllBytes(summer), true));
else
    lines.Add("Summer Games: skipped; optional owner ROM absent. No ROMs are distributed.");
if (options.Only is not null)
    cases = cases.Where(item => item.Name.StartsWith(options.Only, StringComparison.OrdinalIgnoreCase)).ToList();
if (cases.Count == 0)
{
    Console.Error.WriteLine("No available fixture matches --only.");
    Environment.ExitCode = 1;
    return;
}
for (int round = 1; round <= options.Repetitions; round++)
{
    // Alternate order to avoid always measuring the same fixture first.
    var ordered = round % 2 == 0 ? cases.AsEnumerable().Reverse() : cases;
    foreach (var item in ordered)
    {
        var result = FrameBenchmark.Run(item.Name, item.Rom, item.A78, pal: options.Pal);
        string cpuFps = result.FramesPerCpuSecond?.ToString("F2", CultureInfo.InvariantCulture) ?? "n/a";
        string line = string.Create(CultureInfo.InvariantCulture,
            $"{item.Name} {suffix} | {round} | {result.Seconds:F3} | {result.CpuSeconds:F3} | {result.CpuCoresUsed:F3} | {cpuFps} | {result.FramesPerSecond:F2} | {result.RealTimeRatio:F2}x | {result.TicksPerSecond:F0} | {result.MasterClocks} | {result.AllocatedBytes} | {result.Gen0}/{result.Gen1}/{result.Gen2}");
        lines.Add(line);
        Console.WriteLine(line);
    }
}
string output = Path.GetFullPath(options.Output);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllLines(output, lines);
Console.WriteLine($"Report: {output}");
