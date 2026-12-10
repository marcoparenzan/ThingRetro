using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

/// <summary>Tests the teaching sources, not the older generated MARIA golden fixtures.</summary>
public sealed class SampleTests
{
    [Theory]
    [InlineData("backdrop")]
    [InlineData("dll")]
    [InlineData("sprites160a")]
    [InlineData("charmap")]
    [InlineData("mode160b")]
    [InlineData("mode320")]
    [InlineData("dli")]
    [InlineData("joystick")]
    [InlineData("tia-sound")]
    [InlineData("supergame")]
    [InlineData("pokey")]
    public void StagedSourceBuildsAndRuns120FramesWithoutTruncatedDma(string name)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "ThingVCS7800", "src", "Samples")))
            root = root.Parent;
        Assert.NotNull(root);
        string sources = Path.Combine(root.FullName, "ThingVCS7800", "src", "Samples");
        string manifest = Path.Combine(root.FullName, "ThingVCS7800", "src", "Samples", "manifests", name, Project.ManifestName);
        string folder = Path.Combine(Path.GetTempPath(), "thing7800-sample-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            // Stage exactly the entry source, common includes, and (for SuperGame) three window banks.
            File.Copy(Path.Combine(sources, name + ".asm"), Path.Combine(folder, name + ".asm"));
            foreach (string include in Directory.EnumerateFiles(sources, "*.inc"))
                File.Copy(include, Path.Combine(folder, Path.GetFileName(include)));
            File.WriteAllText(Path.Combine(folder, "atari7800.inc"), HardwareInclude.Text);
            if (name == "supergame")
                for (int bank = 0; bank < 3; bank++)
                    File.Copy(Path.Combine(sources, $"supergame-bank{bank}.asm"), Path.Combine(folder, $"supergame-bank{bank}.asm"));
            Assert.True(File.Exists(manifest), "Missing sample manifest: " + manifest);
            File.Copy(manifest, Path.Combine(folder, Project.ManifestName));
            var indexed = SampleProjects.Read(Path.Combine(root.FullName, "ThingVCS7800", "src", "Samples", "manifests", "samples.json"));
            Assert.Equal(11, indexed.Count);
            Assert.Single(indexed, item => item.Name == name);
            var project = new Project(name, folder);
            ManifestSchema.Validate(project.ReadText(Project.ManifestName));
            var built = new ProjectCompiler().Build(project, null);
            Assert.True(built.Succeeded, name + ": " + string.Join("\n", built.Messages.Select(m => m.Text)));
            byte[] image = project.ReadBytes("game.a78");
            Assert.Equal(128 + (name == "supergame" ? 65536 : 16384), image.Length);
            using var session = new WebSession();
            session.Load(image, name, false);
            var maria = Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip);
            var speaker = new CapturingSpeaker();
            if (name == "pokey") session.Computer.Board.Audio.Plug(speaker);
            for (int frame = 0; frame < 120; frame++)
            {
                session.Step();
                Assert.True(maria.TruncatedLines == 0, $"{name}, frame {frame}: {maria.TruncatedLines} truncated DMA lines");
            }
            if (name == "pokey") VerifyPokeyAudio(session, speaker);
            session.Present();
            Assert.Contains(Enumerable.Range(0, session.Frame.Length), i => i % 4 < 3 && session.Frame[i] != 0);
            if (name == "dli") Assert.NotEqual(0, session.Computer.Board.Read(0x2200));
            if (name == "supergame")
            {
                Assert.Equal(0x86, session.Computer.Board.Read(0x2210));
                Assert.Equal(0xff, session.Computer.Board.Read(0x2211));
                Assert.Equal(0, session.Computer.Board.Read(0x2400));
            }
        }
        finally { Directory.Delete(folder, true); }
    }

    sealed class CapturingSpeaker : ThingRetroEmu.Audio.ISpeaker
    {
        public int SampleRate => 44100;
        public List<short> Samples { get; } = [];
        public void Play(ReadOnlySpan<short> samples) { foreach (short sample in samples) Samples.Add(sample); }
    }

    static double Frequency(CapturingSpeaker speaker)
    {
        // One second, excluding startup/retune transients; count low-to-high edges.
        Assert.True(speaker.Samples.Count >= speaker.SampleRate);
        short[] samples = speaker.Samples.TakeLast(speaker.SampleRate).ToArray();
        Assert.Contains(samples, s => s != 0);
        Assert.True(samples.Distinct().Count() >= 2, "A constant DAC level is not a tone");
        double threshold = (samples.Min() + samples.Max()) / 2.0;
        return Enumerable.Range(1, samples.Length - 1).Count(i => samples[i - 1] <= threshold && samples[i] > threshold);
    }

    static void VerifyPokeyAudio(WebSession session, CapturingSpeaker speaker)
    {
        var board = session.Computer.Board;
        var cart = Assert.IsType<PokeyCartridge>(board.CartridgeSocket.Chip);
        Assert.True(cart.OscillatorTicks > 0);
        var tia = Assert.IsType<TiaInputs>(board.TiaInputSocket.Chip);
        Assert.Equal(0, tia.Audio.RegisterValue(0x19));
        Assert.Equal(0, tia.Audio.RegisterValue(0x1a));
        // ~999 Hz verifies the sample's AUDF1=31, AUDCTL=0, SKCTL=3 and pure-tone
        // AUDC1 setting behaviorally: POKEY reads are POT registers, not write readback.
        double original = Frequency(speaker);
        Assert.InRange(original, 950, 1050);
        speaker.Samples.Clear();
        board.Write(0x4000, 63); // Double the divider through the real cartridge bus.
        board.Write(0x4009, 0);
        for (int frame = 0; frame < 70; frame++) session.Step();
        double retuned = Frequency(speaker);
        Assert.InRange(retuned, 475, 525);
        Assert.InRange(original / retuned, 1.9, 2.1);
        board.Write(0x4001, 0xa0); // Volume zero; oscillator continues but board mix is silent.
        // Allow the real output coupling capacitor (16 Hz high-pass) to settle,
        // as well as draining its buffered samples. Muting is not instantaneous PCM zero.
        for (int frame = 0; frame < 20; frame++) session.Step();
        speaker.Samples.Clear();
        for (int frame = 0; frame < 3; frame++) session.Step();
        Assert.NotEmpty(speaker.Samples);
        Assert.All(speaker.Samples, sample => Assert.Equal(0, sample));
        board.Audio.Unplug(speaker);
    }
}
