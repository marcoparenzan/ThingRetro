using ThingRetroEmu.Audio;

namespace ThingVCS7800.A7800;

/// <summary>Single-owner browser audio queue. Overflow keeps the newest samples.</summary>
public sealed class AudioSampleBuffer : ISpeaker
{
    readonly short[] samples;
    int head;
    public int SampleRate { get; }
    public int Count { get; private set; }
    public int Capacity => samples.Length;
    public long DroppedSamples { get; private set; }

    public AudioSampleBuffer(int capacity = 17640, int sampleRate = 44100)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (sampleRate is < 8000 or > 192000)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        SampleRate = sampleRate;
        samples = new short[capacity];
    }

    public void Play(ReadOnlySpan<short> input)
    {
        foreach (short value in input)
        {
            if (Count == Capacity)
            {
                head = (head + 1) % Capacity;
                Count--;
                DroppedSamples++;
            }
            samples[(head + Count) % Capacity] = value;
            Count++;
        }
    }

    public int Read(Span<short> destination)
    {
        int length = Math.Min(destination.Length, Count);
        for (int index = 0; index < length; index++)
            destination[index] = samples[(head + index) % Capacity];
        head = (head + length) % Capacity;
        Count -= length;
        return length;
    }

    public void Clear()
    {
        head = Count = 0;
        DroppedSamples = 0;
    }
}
