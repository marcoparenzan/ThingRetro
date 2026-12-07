using System.Diagnostics;
using ThingRetroEmu.Audio;
using ThingRetroEmu.Ports;
using ThingRetroEmu.Video;
using ThingVCS;

namespace ThingVCS7800.A7800;

/// <summary>Single-owner machine behind browser exports; no dependency on Blazor or JavaScript.</summary>
public sealed class BrowserMachine : IDisposable
{
    public const double MaximumElapsedMilliseconds = 50;
    readonly BufferedMonitor monitor = new();
    readonly MonitorCable videoCable;
    AudioCable audioCable;
    AudioSampleBuffer audio;
    readonly ThingRetroEmu.Ports.Joystick first = new();
    readonly ThingRetroEmu.Ports.Joystick second = new();
    bool disposed;
    string title = "No cartridge";

    public DevelopmentComputer Computer { get; } = new();
    public int Width => monitor.Width;
    public int Height => monitor.Height;
    public int SampleRate => audio.SampleRate;
    public long Frames => Computer.Board.MariaSocket.Chip?.Frames ?? 0;

    public void SetAudioSampleRate(int sampleRate)
    {
        CheckDisposed();
        // Validate before disconnecting; AudioPort resamples to the browser's actual rate.
        var replacement = new AudioSampleBuffer(Math.Max(1, (int)Math.Round(audio.Capacity * (double)sampleRate / audio.SampleRate)), sampleRate);
        audioCable.Dispose();
        audio = replacement;
        audioCable = new AudioCable(Computer.Board.Audio, audio);
    }
    public int QueuedSamples => audio.Count;
    public long DroppedSamples => audio.DroppedSamples;
    public string Status => $"{title} · {Computer.Board.Timing.System} · {(Computer.Paused ? "paused" : "running")}";

    public BrowserMachine(int audioCapacity = 17640)
    {
        audio = new AudioSampleBuffer(audioCapacity);
        videoCable = new MonitorCable(Computer.Board.Video, monitor);
        audioCable = new AudioCable(Computer.Board.Audio, audio);
        Computer.Board.ControlPort1.Plug(first);
        Computer.Board.ControlPort2.Plug(second);
        Present();
    }

    public string Load(byte[] bytes, string name, bool allowKnownCorrection = false)
    {
        CheckDisposed();
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (bytes.Length > 16 * 1024 * 1024 + 128)
            throw new ArgumentException("Cartridge exceeds 16 MiB.", nameof(bytes));
        bool a78 = name.EndsWith(".a78", StringComparison.OrdinalIgnoreCase)
            || (bytes.Length >= 128 && bytes.AsSpan(1, 9).SequenceEqual("ATARI7800"u8));
        // InsertImage validates before replacing the current cartridge. No broad header fallback.
        string loaded = Computer.InsertImage(bytes, a78,
            allowKnownRamCorrection: allowKnownCorrection && CartridgeImage.HasKnownMissingRam(bytes));
        title = string.IsNullOrWhiteSpace(loaded) ? name : loaded;
        ReleaseControls();
        FlushAudio();
        Present();
        return title;
    }

    /// <summary>Returns emulated seconds per wall second; zero when no clocks were advanced.</summary>
    public double Frame(double elapsedMilliseconds)
    {
        CheckDisposed();
        if (!double.IsFinite(elapsedMilliseconds) || elapsedMilliseconds < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds));
        long before = Computer.Board.MasterClocks;
        long start = Stopwatch.GetTimestamp();
        Computer.Advance(TimeSpan.FromMilliseconds(Math.Min(elapsedMilliseconds, MaximumElapsedMilliseconds)));
        long clocks = Computer.Board.MasterClocks - before;
        return clocks == 0 ? 0 : clocks / (double)Computer.Board.Timing.MasterClockHz
            / Math.Max(Stopwatch.GetElapsedTime(start).TotalSeconds, 1e-6);
    }

    public void Reset()
    {
        CheckDisposed();
        Computer.Reset();
        ReleaseControls();
        FlushAudio();
        Present();
    }

    public void Pause(bool paused)
    {
        CheckDisposed();
        Computer.Paused = paused;
        if (paused)
        {
            ReleaseControls();
            audio.Clear();
        }
    }

    public void SetSwitch(string name, bool down)
    {
        CheckDisposed();
        var contacts = Computer.Board.Console;
        switch (name)
        {
            case "pause": contacts.PausePressed = down; break;
            case "select": contacts.SelectPressed = down; break;
            case "reset": contacts.ResetPressed = down; break;
            case "leftDifficultyA": contacts.LeftDifficultyA = down; break;
            case "rightDifficultyA": contacts.RightDifficultyA = down; break;
            default: throw new ArgumentException("Unknown console switch.", nameof(name));
        }
    }

    public void SetTvSystem(VideoSystem system)
    {
        CheckDisposed();
        Computer.Board.Video.SystemSelection = system;
        FlushAudio();
        Present();
    }

    public void Joystick(int port, int bits)
    {
        CheckDisposed();
        if ((bits & ~0x3f) != 0)
            throw new ArgumentOutOfRangeException(nameof(bits));
        var joystick = port switch
        {
            1 => first,
            2 => second,
            _ => throw new ArgumentOutOfRangeException(nameof(port))
        };
        joystick.SetState((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0, (bits & 16) != 0);
        joystick.Fire2 = (bits & 32) != 0;
    }

    public byte[] FrameRgba()
    {
        CheckDisposed();
        return monitor.Rgba();
    }

    public int TakeAudio(Span<short> destination)
    {
        CheckDisposed();
        return audio.Read(destination);
    }

    public BrowserMemorySnapshot CaptureSnapshot()
    {
        CheckDisposed();
        var board = Computer.Board;
        var memory = new byte[65536];
        var valid = new byte[65536];
        for (int address = 0; address < memory.Length; address++)
        {
            if (board.InspectMemory((ushort)address) is byte value)
            {
                memory[address] = value;
                valid[address] = 1;
            }
        }
        var maria = board.MariaSocket.Chip as Maria;
        var riot = board.RiotSocket.Chip;
        var riotRam = new byte[128];
        if (riot is not null)
        {
            for (int address = 0; address < riotRam.Length; address++)
                riotRam[address] = riot.ReadRam(address);
        }
        return new(memory, valid, maria?.InspectRegisters() ?? new byte[32], riotRam,
            maria is not null, riot is not null, (board.CpuSocket.Chip as ThingMOS.MOS6502)?.InspectState(),
            board.InspectCartridgeBank());
    }

    public byte[] CaptureMemory() => CaptureSnapshot().ToBytes();

    public byte[] CaptureMariaRegisters()
    {
        CheckDisposed();
        return (Computer.Board.MariaSocket.Chip as Maria)?.InspectRegisters() ?? new byte[32];
    }

    void Present() => Computer.Board.Present(Computer.Board.MariaSocket.Chip!);
    void ReleaseControls()
    {
        first.ReleaseAll();
        second.ReleaseAll();
        Computer.Board.Console.ReleaseButtons();
    }

    void FlushAudio()
    {
        // Reconnect to discard partial resampling blocks after cartridge/reset/TV changes.
        audioCable.Dispose();
        audio.Clear();
        audioCable = new AudioCable(Computer.Board.Audio, audio);
    }

    void CheckDisposed() => ObjectDisposedException.ThrowIf(disposed, this);

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Computer.Paused = true;
        ReleaseControls();
        Computer.Board.ControlPort1.Unplug();
        Computer.Board.ControlPort2.Unplug();
        audioCable.Dispose();
        audio.Clear();
        videoCable.Dispose();
        monitor.Dispose();
    }
}
