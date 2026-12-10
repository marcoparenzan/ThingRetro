namespace ThingVCS;

public interface ITiaAudioPinout
{
    double AudioLevel { get; }
    void TickAudio(); // One board master clock, independent of CPU HALT.
}

public sealed record TiaAudioPhase(long MasterClock,int Phase,double Level);

/// <summary>Separate divider/output phases; waveform internals and analogue output remain approximate.</summary>
public sealed class TiaAudio
{
    sealed class Channel
    {
        public int Control, Frequency, Volume, Counter, Divide31, Divide3;
        public int Poly4 = 15, Poly5 = 31, Poly9 = 511;
        public bool High, ClockEnabled;
        public void Reset()
        {
            Control = Frequency = Volume = Counter = Divide31 = Divide3 = 0;
            Poly4 = 15; Poly5 = 31; Poly9 = 511; High = ClockEnabled = false;
        }
        static int Shift(int value, int tap, int bits) =>
            (value >> 1) | (((value ^ (value >> tap)) & 1) << (bits - 1));
        public void Phase0()
        {
            // Compare AUDF here; changes after this phase do not cancel the pending pulse.
            ClockEnabled = Counter == Frequency;
            Counter = ClockEnabled || Counter == 31 ? 0 : Counter + 1;
        }
        public void Phase1()
        {
            if (Control is 0 or 11) { High = true; return; }
            if (!ClockEnabled) return;
            if (Control >= 12 && ++Divide3 < 3) return;
            Divide3 = 0;
            Poly5 = Shift(Poly5, 2, 5);
            Divide31 = (Divide31 + 1) % 31;
            bool gate = (Control & 2) == 0 || ((Control & 1) == 0
                ? Divide31 is 0 or 18 : (Poly5 & 1) != 0);
            if (!gate) return;
            if ((Control & 4) != 0) High = !High;
            else if ((Control & 8) != 0)
            {
                if (Control == 8) { Poly9 = Shift(Poly9, 4, 9); High = (Poly9 & 1) != 0; }
                else High = (Poly5 & 1) != 0;
            }
            else { Poly4 = Shift(Poly4, 1, 4); High = (Poly4 & 1) != 0; }
        }
    }
    readonly Channel[] channels = [new(), new()];
    int masterPosition;
    public Action<TiaAudioPhase>? PhaseTrace { get; set; }
    public long AudioClocks { get; private set; }
    public long DividerClocks { get; private set; }
    public long MasterClocks { get; private set; }
    public int MasterPosition => masterPosition;
    // Mean interval only: phase-1 events have alternating 224/232-master-clock spacing.
    // Phase events follow the Stella scheduler reference, not a measured 7800 trace.
    public const int MasterClocksPerAudioClock = 228;
    public double AudioLevel
    {
        get
        {
            // Two fixed channels: no enumerable or iterator in the sample path.
            var first = channels[0];
            var second = channels[1];
            double left = (first.Control is 0 or 11 || first.High) ? first.Volume / 30.0 : 0;
            double right = (second.Control is 0 or 11 || second.High) ? second.Volume / 30.0 : 0;
            return left + right;
        }
    }
    public byte RegisterValue(int register) => register switch
    {
        0x15 or 0x16 => (byte)channels[register - 0x15].Control,
        0x17 or 0x18 => (byte)channels[register - 0x17].Frequency,
        0x19 or 0x1a => (byte)channels[register - 0x19].Volume,
        _ => throw new ArgumentOutOfRangeException(nameof(register))
    };
    public void WriteRegister(int register, byte value)
    {
        switch (register)
        {
            case 0x15: case 0x16: channels[register - 0x15].Control = value & 15; break;
            case 0x17: case 0x18: channels[register - 0x17].Frequency = value & 31; break;
            case 0x19: case 0x1a: channels[register - 0x19].Volume = value & 15; break;
        }
    }
    public void Tick()
    {
        MasterClocks++;
        masterPosition++;
        // TIA color clocks 9/81 and 37/149, sampled after clocks 10/82 and 38/150.
        if (masterPosition is 20 or 164)
        {
            DividerClocks++;
            foreach (var channel in channels) channel.Phase0();
            PhaseTrace?.Invoke(new(MasterClocks,0,AudioLevel));
        }
        if (masterPosition is 76 or 300)
        {
            AudioClocks++;
            foreach (var channel in channels) channel.Phase1();
            PhaseTrace?.Invoke(new(MasterClocks,1,AudioLevel));
        }
        if(masterPosition==456)masterPosition=0;
    }
    public static long ExpectedAudioClocks(long masterClocks)
    {
        if(masterClocks<0)throw new ArgumentOutOfRangeException(nameof(masterClocks));
        long complete=masterClocks/456, remaining=masterClocks%456;
        return complete*2+(remaining>=76?1:0)+(remaining>=300?1:0);
    }
    public void Reset() { masterPosition = 0; MasterClocks = DividerClocks = AudioClocks = 0; foreach (var channel in channels) channel.Reset(); }
}
