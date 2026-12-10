using System.Diagnostics;
using ThingRetroEmu.Audio;
using ThingRetroEmu.Video;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Bench;

public sealed record BenchmarkResult(string Name, int Frames, double Seconds, long Ticks, long MasterClocks,
    long AllocatedBytes, int Gen0, int Gen1, int Gen2, int NominalFrameRate, double CpuSeconds = 0)
{
    public double FramesPerSecond => Frames / Seconds;
    public double RealTimeRatio => FramesPerSecond / NominalFrameRate;
    public double TicksPerSecond => Ticks / Seconds;
    public double CpuCoresUsed => CpuSeconds / Seconds;
    public double? FramesPerCpuSecond => CpuSeconds > 0 ? Frames / CpuSeconds : null;
}

public static class FrameBenchmark
{
    sealed class Sink : ISpeaker
    {
        public int SampleRate => 44100;
        public void Play(ReadOnlySpan<short> samples) { }
    }

    public static BenchmarkResult Run(string name, byte[] rom, bool a78, int frames = 600, bool pal = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frames);
        var computer = new DevelopmentComputer();
        using var monitor = new BufferedMonitor();
        using var video = new MonitorCable(computer.Board.Video, monitor);
        using var audio = new AudioCable(computer.Board.Audio, new Sink());
        if (a78)
            computer.InsertImage(rom, true, allowKnownRamCorrection: true);
        else
            computer.Insert(rom);
        if (pal)
            computer.Board.Video.SystemSelection = VideoSystem.Pal;
        var maria = computer.Board.MariaSocket.Chip ?? throw new InvalidOperationException("MARIA is missing.");
        // Warm the same machine and its attached video/audio path before recording counters.
        Advance(computer.Board, maria, 30);
        using var process = Process.GetCurrentProcess();
        TimeSpan cpuStart = process.TotalProcessorTime;
        long clocks = computer.Board.MasterClocks;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        int gen0 = GC.CollectionCount(0);
        int gen1 = GC.CollectionCount(1);
        int gen2 = GC.CollectionCount(2);
        long start = Stopwatch.GetTimestamp();
        long ticks = Advance(computer.Board, maria, frames);
        double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
        // Snapshot allocation/GC counters before querying process diagnostics.
        long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        int collections0 = GC.CollectionCount(0) - gen0;
        int collections1 = GC.CollectionCount(1) - gen1;
        int collections2 = GC.CollectionCount(2) - gen2;
        process.Refresh();
        double cpuSeconds = (process.TotalProcessorTime - cpuStart).TotalSeconds;
        return new(name, frames, seconds, ticks, computer.Board.MasterClocks - clocks,
            allocatedBytes, collections0, collections1, collections2, pal ? 50 : 60, cpuSeconds);
    }

    static long Advance(Board board, IMariaPinout maria, int frames)
    {
        long target = maria.Frames + frames;
        long ticks = 0;
        long limit = (long)frames * 100000;
        while (maria.Frames < target)
        {
            if (++ticks > limit)
                throw new InvalidOperationException("Frame budget exhausted.");
            board.Tick();
        }
        return ticks;
    }
}
