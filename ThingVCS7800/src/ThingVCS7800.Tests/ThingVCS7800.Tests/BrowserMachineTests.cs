using System.Security.Cryptography;
using ThingRetroEmu.Video;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public sealed class BrowserMachineTests
{
    [Fact]
    public void InvalidLoadPreservesCartridgePauseStateAndStatus()
    {
        using var machine = new BrowserMachine();
        machine.Load(DevelopmentRoms.DirectObjects(), "demo.bin");
        machine.Frame(10);
        var cartridge = machine.Computer.Board.CartridgeSocket.Chip;
        string status = machine.Status;
        long clocks = machine.Computer.Board.MasterClocks;
        int queued = machine.QueuedSamples;
        Assert.Throws<InvalidDataException>(() => machine.Load([1, 2, 3], "broken.a78"));
        Assert.Same(cartridge, machine.Computer.Board.CartridgeSocket.Chip);
        Assert.Equal(status, machine.Status);
        Assert.Equal(clocks, machine.Computer.Board.MasterClocks);
        Assert.Equal(queued, machine.QueuedSamples);
    }

    [Fact]
    public void PauseResetAndZeroElapsedDoNotIntroduceClocks()
    {
        using var machine = new BrowserMachine();
        Assert.Equal(0, machine.Frame(50));
        machine.Load(DevelopmentRoms.Backdrop(), "demo.bin");
        Assert.Equal(0, machine.Frame(0));
        machine.Frame(10);
        long clocks = machine.Computer.Board.MasterClocks;
        machine.Pause(true);
        Assert.Equal(0, machine.Frame(50));
        Assert.Equal(clocks, machine.Computer.Board.MasterClocks);
        Assert.Equal(0, machine.QueuedSamples);
        machine.Pause(false);
        machine.Reset();
        Assert.Equal(0, machine.Computer.Board.MasterClocks);
        Assert.Equal(0, machine.QueuedSamples);
        Assert.True(machine.Frame(1) > 0);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1)]
    public void RejectsInvalidElapsedTime(double elapsed)
    {
        using var machine = new BrowserMachine();
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.Frame(elapsed));
    }

    [Fact]
    public void CatchupIsBoundedToFiftyMilliseconds()
    {
        using var machine = new BrowserMachine();
        machine.Load(DevelopmentRoms.Backdrop(), "demo.bin");
        machine.Frame(100000);
        Assert.InRange(machine.Computer.Board.MasterClocks,
            machine.Computer.Board.Timing.MasterClockHz / 20 - 6,
            machine.Computer.Board.Timing.MasterClockHz / 20 + 6);
    }

    [Theory]
    [InlineData(1, 0xef, 9, 8)]
    [InlineData(2, 0xfe, 11, 10)]
    public void BothJoysticksReachDirectionsAndNativeFirePins(int port, int directions, int fire1, int fire2)
    {
        using var machine = new BrowserMachine();
        var board = machine.Computer.Board;
        machine.Joystick(port, 1 | 16 | 32);
        Assert.Equal(directions, board.Read(0x280));
        board.Write(0x283, 0x14);
        board.Write(0x282, 0);
        Assert.Equal(0x80, board.Read((ushort)fire1) & 0x80);
        Assert.Equal(0x80, board.Read((ushort)fire2) & 0x80);
        machine.Joystick(port, 0);
        Assert.Equal(0, board.Read((ushort)fire1) & 0x80);
        Assert.Equal(0, board.Read((ushort)fire2) & 0x80);
    }

    [Fact]
    public void ConsolePauseContactIsNotTheEmulationPause()
    {
        using var machine = new BrowserMachine();
        machine.Load(DevelopmentRoms.Backdrop(), "demo.bin");
        machine.SetSwitch("pause", true);
        machine.SetSwitch("select", true);
        machine.SetSwitch("reset", true);
        machine.SetSwitch("leftDifficultyA", true);
        Assert.Equal(0x74, machine.Computer.Board.Console.Read7800Contacts());
        Assert.False(machine.Computer.Paused);
        machine.Pause(true);
        Assert.Equal(0x7f, machine.Computer.Board.Console.Read7800Contacts());
    }

    [Fact]
    public void AudioQueueMatchesCompletedSourceBlocksAndResetFlushesThem()
    {
        using var machine = new BrowserMachine(10000);
        machine.Load(DevelopmentRoms.TiaSound(), "tone.bin");
        machine.Frame(50);
        machine.Frame(50);
        long sourceClocks = machine.Computer.Board.MasterClocks / 4;
        long produced = sourceClocks * machine.SampleRate / machine.Computer.Board.Audio.ClockHz;
        int block = machine.SampleRate / 100;
        Assert.Equal(produced / block * block, machine.QueuedSamples);
        short[] samples = new short[machine.QueuedSamples];
        Assert.Equal(samples.Length, machine.TakeAudio(samples));
        Assert.Contains(samples, sample => sample != 0);
        Assert.Equal(0, machine.TakeAudio(samples));
        machine.Reset();
        Assert.Equal(0, machine.QueuedSamples);
    }

    [Theory]
    [InlineData(48000)]
    [InlineData(96000)]
    public void AudioCanFollowTheActualBrowserContextRate(int sampleRate)
    {
        using var machine = new BrowserMachine();
        machine.Load(DevelopmentRoms.TiaSound(), "tone.bin");
        machine.SetAudioSampleRate(sampleRate);
        Assert.Equal(sampleRate, machine.SampleRate);
        machine.Frame(50);
        long produced = (machine.Computer.Board.MasterClocks / 4) * sampleRate / machine.Computer.Board.Audio.ClockHz;
        int block = sampleRate / 100;
        Assert.Equal(produced / block * block, machine.QueuedSamples);
        int queued = machine.QueuedSamples;
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetAudioSampleRate(0));
        Assert.Equal(sampleRate, machine.SampleRate);
        Assert.Equal(queued, machine.QueuedSamples);
    }

    [Fact]
    public void BrowserOutputMatchesTheExistingThreeFrameGolden()
    {
        using var machine = new BrowserMachine();
        machine.Load(DevelopmentRoms.DirectObjects(), "demo.bin");
        var maria = machine.Computer.Board.MariaSocket.Chip!;
        for (int budget = 200000; maria.Frames < 3; budget--)
        {
            Assert.True(budget > 0);
            machine.Computer.Board.Tick();
        }
        Assert.Equal(320, machine.Width);
        Assert.Equal(242, machine.Height);
        Assert.Equal("F13B729987C6CE5BF0BB31073E2A24FD50F2F47C7232B73C370FFEF019300CCA",
            Convert.ToHexString(SHA256.HashData(machine.FrameRgba())));
    }

    [Fact]
    public void TvSystemUpdatesDimensionsAndDisposeDisconnectsOwnedCables()
    {
        var machine = new BrowserMachine();
        machine.SetTvSystem(VideoSystem.Pal);
        Assert.Equal(292, machine.Height);
        machine.Dispose();
        machine.Dispose();
        Assert.False(machine.Computer.Board.Audio.IsConnected);
        Assert.False(machine.Computer.Board.Video.IsConnected);
        Assert.True(machine.Computer.Board.ControlPort1.IsEmpty);
        Assert.True(machine.Computer.Board.ControlPort2.IsEmpty);
        Assert.Throws<ObjectDisposedException>(() => machine.Frame(1));
    }
}
