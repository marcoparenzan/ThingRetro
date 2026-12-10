using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public sealed class AudioSocketLifetimeTests
{
    class LegacyAudio : IAudioCartridgePinout
    {
        public int Samples { get; private set; }
        public double AudioLevel => .5;
        public byte Read(ushort address) => 0xff;
        public void Write(ushort address, byte value) { }
        public void TickAudio() => Samples++;
    }

    sealed class MasterAudio : LegacyAudio, IMasterClockedAudioCartridge
    {
        public int MasterTicks { get; private set; }
        public int ClockHz { get; private set; }
        public Action? OnClock { get; set; }
        public void TickMasterClock(int boardClockHz)
        {
            MasterTicks++;
            ClockHz = boardClockHz;
            OnClock?.Invoke();
        }
    }

    sealed class AudioTia : ITiaInputPinout, ITiaAudioPinout
    {
        public Func<bool> Fire1High { get; set; } = () => true;
        public Func<bool> Fire2High { get; set; } = () => true;
        public int Clocks { get; private set; }
        public Action? OnClock { get; set; }
        public double AudioLevel => .5;
        public byte ReadRegister(int register, byte openBus) => openBus;
        public void WriteRegister(int register, byte value) { }
        public void Tick() { }
        public void Reset() { }
        public void TickAudio()
        {
            Clocks++;
            OnClock?.Invoke();
        }
    }

    [Fact]
    public void MasterClockReplacementTakesEffectWithinTheCpuSlot()
    {
        var board = new Board();
        var first = new MasterAudio();
        var second = new MasterAudio();
        first.OnClock = () =>
        {
            board.CartridgeSocket.Remove();
            board.CartridgeSocket.Insert(second);
        };
        board.CartridgeSocket.Insert(first);
        board.Tick();
        Assert.Equal(1, first.MasterTicks);
        Assert.Equal(3, second.MasterTicks);
        Assert.Equal(board.Timing.MasterClockHz, second.ClockHz);
        Assert.Equal(0, first.Samples);
        Assert.Equal(0, second.Samples);
        board.CartridgeSocket.Remove();
        board.Tick();
        Assert.Equal(3, second.MasterTicks);
    }

    [Fact]
    public void LegacyAudioStopsOnDisconnectAndReconnects()
    {
        var board = new Board();
        var first = new LegacyAudio();
        board.CartridgeSocket.Insert(first);
        board.Tick();
        Assert.Equal(1, first.Samples);
        board.CartridgeSocket.Remove();
        board.Tick();
        Assert.Equal(1, first.Samples);
        var second = new LegacyAudio();
        board.CartridgeSocket.Insert(second);
        board.Tick();
        Assert.Equal(1, second.Samples);
    }

    [Fact]
    public void TiaRemovedDuringAudioClockIsNotCalledAgainInThatSlot()
    {
        var board = new Board();
        var tia = new AudioTia();
        tia.OnClock = () => board.TiaInputSocket.Remove();
        board.TiaInputSocket.Insert(tia);
        board.Tick();
        Assert.Equal(1, tia.Clocks);
        var replacement = new AudioTia();
        board.TiaInputSocket.Insert(replacement);
        board.Tick();
        Assert.Equal(4, replacement.Clocks);
        Assert.Equal(1, tia.Clocks);
    }
}
