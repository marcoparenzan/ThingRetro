using System.Buffers.Binary;
using System.Security.Cryptography;
using ThingRetroEmu.Audio;
using ThingRetroEmu.Video;
using ThingVCS;
using ThingVCS7800.A7800;

namespace ThingVCS7800.Tests;

public class GoldenFrameTests
{
    sealed class Samples : ISpeaker
    {
        public int SampleRate => 44100;
        public List<short> Values { get; } = [];

        public void Play(ReadOnlySpan<short> samples)
        {
            foreach (short sample in samples)
            {
                if (Values.Count < 1024)
                    Values.Add(sample);
            }
        }
    }

    // These baselines pin current software behaviour, not hardware truth.
    [Theory]
    [InlineData("backdrop", "1B26EE4ADD8EB80B315EBB2C55753D2B0A94B6973F27E7B3FE80BED815853DC0|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0")]
    [InlineData("direct", "F13B729987C6CE5BF0BB31073E2A24FD50F2F47C7232B73C370FFEF019300CCA|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0")]
    [InlineData("indirect", "F13B729987C6CE5BF0BB31073E2A24FD50F2F47C7232B73C370FFEF019300CCA|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0")]
    [InlineData("160B", "A25984F7099AAE10FBB60C0657A63AC4B13B86701F36856DB8A24E9D6AC1BFFB|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0")]
    [InlineData("320C", "096A13B611EEA35908F1A020C1553FDCF6E3A92AAC70D03D6D5383982B335DED|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0")]
    [InlineData("DLI", "F13B729987C6CE5BF0BB31073E2A24FD50F2F47C7232B73C370FFEF019300CCA|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|723")]
    [InlineData("TIA", "1B26EE4ADD8EB80B315EBB2C55753D2B0A94B6973F27E7B3FE80BED815853DC0|376F987D0908F62741B6F9F0F4E52A0C3514A04D5EC6D25EF8EEAA24D64F428B|356844|0|0")]
    public void BuiltInRomMatchesBaseline(string name, string expected)
    {
        byte[] rom = name switch
        {
            "backdrop" => DevelopmentRoms.Backdrop(),
            "direct" => DevelopmentRoms.DirectObjects(),
            "indirect" => DevelopmentRoms.IndirectObjects(),
            "160B" => DevelopmentRoms.WriteModeObjects(),
            "320C" => DevelopmentRoms.WriteModeObjects(3),
            "DLI" => DevelopmentRoms.DisplayListInterrupts(),
            "TIA" => DevelopmentRoms.TiaSound(),
            _ => throw new ArgumentException(name)
        };
        VerifyBaseline(rom, false, name, expected);
    }

    public sealed class LocalSummerGamesFactAttribute : FactAttribute
    {
        public LocalSummerGamesFactAttribute()
        {
            if (FindSummerGames() is null)
                Skip = "Optional owner ROM is absent; copyrighted ROMs are not supplied with tests.";
        }
    }

    static string? FindSummerGames()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "Summer Games (1987) (Atari) [!].a78");
            if (File.Exists(candidate))
                return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    [LocalSummerGamesFact]
    public void LocalSummerGamesMatchesBaseline()
    {
        string path = FindSummerGames() ?? throw new InvalidOperationException("Local ROM disappeared after test discovery.");
        VerifyBaseline(File.ReadAllBytes(path), true, "Summer Games",
            "8A7F4E29648DDD314A3003EB7945BF6B139816E54B2E81DF6B79A583B8B06A97|E5A00AA9991AC8A5EE3109844D84A55583BD20572AD3FFCD42792F3C36B183AD|356844|0|0");
    }

    static void VerifyBaseline(byte[] rom, bool a78, string name, string expected)
    {
        var host = new DevelopmentComputer();
        using var monitor = new BufferedMonitor();
        using var video = new MonitorCable(host.Board.Video, monitor);
        var samples = new Samples();
        using var audio = new AudioCable(host.Board.Audio, samples);
        if (a78)
            host.InsertImage(rom, true, allowKnownRamCorrection: true);
        else
            host.Insert(rom);
        var maria = Assert.IsType<Maria>(host.Board.MariaSocket.Chip);
        int budget = 200000;
        while (maria.Frames < 3 && budget-- > 0)
            host.Board.Tick();
        Assert.True(budget > 0);
        Assert.Equal(1024, samples.Values.Count);
        byte[] pcm = new byte[2048];
        for (int i = 0; i < samples.Values.Count; i++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), samples.Values[i]);
        string actual = string.Join("|", Convert.ToHexString(SHA256.HashData(monitor.Rgba())),
            Convert.ToHexString(SHA256.HashData(pcm)), host.Board.MasterClocks,
            maria.TruncatedLines, maria.DisplayListInterrupts);
        Assert.True(expected == actual, $"{name}: {actual}");
    }
}
