using System.Buffers.Binary;
using System.Text.Json;
using ThingVCS;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class PokeyBuildTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "pokey-build-" + Guid.NewGuid().ToString("N"));
    readonly Project project;
    public PokeyBuildTests() { Directory.CreateDirectory(folder); project = new("compatibility", folder); }
    public void Dispose() => Directory.Delete(folder, true);

    void Prepare(string mapper, int size, object? address)
    {
        var manifest = new Dictionary<string, object> { ["target"] = "Atari7800", ["source"] = "main.asm", ["output"] = "game.a78", ["mapper"] = mapper, ["romSize"] = size };
        if (address is not null) manifest["pokeyAddress"] = address;
        project.WriteText("main.asm", "* = $c000\nreset:\n sei\nloop:\n jmp loop\n* = $fffa\n.word reset, reset, reset\n");
        if (mapper == "Linear" && size == 32768)
            project.WriteText("main.asm", "* = $8000\n.byte 0\n" + project.ReadText("main.asm"));
        if (mapper != "Linear")
        {
            var banks = Enumerable.Range(0, size / 16384 - 1).Select(i => $"bank{i}.asm").Append("main.asm").ToArray();
            manifest["banks"] = banks;
            for (int i = 0; i < banks.Length - 1; i++) project.WriteText(banks[i], $"* = $8000\n.byte {40 + i}\n");
        }
        project.WriteText(Project.ManifestName, JsonSerializer.Serialize(manifest));
    }

    [Theory]
    [InlineData("Linear", 16384, 1)]
    [InlineData("Linear", 32768, 1)]
    [InlineData("SuperGame", 65536, 3)]
    [InlineData("SuperGame", 131072, 3)]
    public void OptInHeaderDiagnosticsAndCoreAgree(string mapper, int size, int flags)
    {
        Prepare(mapper, size, 16384);
        ManifestSchema.Validate(project.ReadText(Project.ManifestName));
        var report = new ProjectCompiler().Build(project, null);
        Assert.True(report.Succeeded, string.Join("\n", report.Messages.Select(m => m.Text)));
        var bytes = project.ReadBytes("game.a78");
        Assert.Equal(size + 128, bytes.Length);
        Assert.Equal((uint)size, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(49, 4)));
        Assert.Equal(flags, BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(53, 2)));
        Assert.NotNull(report.Diagnostics);
        Assert.True(report.Diagnostics.LayoutMatches);
        Assert.True(report.Diagnostics.MatchesFile(bytes));
        Assert.Contains(report.Messages, m => m.Text.Contains($"A78 flags ${flags:X4}") && m.Text.Contains("$4000") && m.Text.Contains("not cycle-exact"));
        var parsed = CartridgeImage.Parse(bytes, true);
        Assert.False(parsed.UsesLegacyFallback);
        var cart = Assert.IsType<PokeyCartridge>(parsed.CreateCartridge());
        cart.Write(0x4001, 0x1f);
        Assert.Equal(.25, cart.AudioLevel);
        Assert.Equal(0x78, cart.Read(0xc000)); // SEI: fixed ROM remains visible.
        if (mapper == "SuperGame") { cart.Write(0x8000, 1); Assert.Equal(41, cart.Read(0x8000)); }
    }

    [Theory]
    [InlineData("Linear", 16384, 0)]
    [InlineData("Linear", 32768, 0)]
    [InlineData("SuperGame", 65536, 2)]
    [InlineData("SuperGame", 131072, 2)]
    [InlineData("SuperGameRam", 65536, 6)]
    [InlineData("SuperGameRam", 131072, 6)]
    public void OmittedAndZeroProduceIdenticalCartridges(string mapper, int size, int flags)
    {
        Prepare(mapper, size, null);
        var compiler = new ProjectCompiler();
        Assert.True(compiler.Build(project, null).Succeeded);
        byte[] original = project.ReadBytes("game.a78");
        Prepare(mapper, size, 0);
        var report = compiler.Build(project, null);
        Assert.True(report.Succeeded);
        Assert.Equal(original, project.ReadBytes("game.a78"));
        Assert.DoesNotContain(report.Messages, m => m.Text.StartsWith("POKEY:"));
        var parsed = CartridgeImage.Parse(original, true);
        Assert.Equal(flags, parsed.MapperFlags);
        Assert.IsNotType<PokeyCartridge>(parsed.CreateCartridge());
    }

    [Theory]
    [InlineData("SuperGameRam", 65536, 16384, "overlapping RAM")]
    [InlineData("SuperGameRam", 131072, 16384, "overlapping RAM")]
    [InlineData("Linear", 16384, 1104, "pokeyAddress")]
    [InlineData("Linear", 32768, 2048, "pokeyAddress")]
    [InlineData("SuperGame", 65536, 32768, "pokeyAddress")]
    [InlineData("Linear", 49152, 16384, "romSize")]
    public void RejectionPreservesOutputAndReportsReason(string mapper, int size, int address, string reason)
    {
        Prepare("Linear", 16384, null);
        var compiler = new ProjectCompiler(); Assert.True(compiler.Build(project, null).Succeeded);
        byte[] original = project.ReadBytes("game.a78");
        Prepare(mapper, size, address);
        var error = Assert.Throws<InvalidDataException>(() => ManifestSchema.Validate(project.ReadText(Project.ManifestName)));
        Assert.Contains(reason, error.Message);
        var report = compiler.Build(project, null);
        Assert.False(report.Succeeded);
        Assert.Contains(report.Messages, m => m.Text.Contains(reason));
        Assert.Equal(original, project.ReadBytes("game.a78"));
    }
}
