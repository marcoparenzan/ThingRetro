using System.Security.Cryptography;
using ThingVCS;
using ThingVCS7800.Web;
using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class MariaSampleTests
{
    public static TheoryData<string, string> Samples => new()
    {
        { "mode160a", "090E41CA4EE6803AE49D23C0DFB0317E223A250DA6FEFB8F3A84DFCC1624DEFB" }, { "mode160b", "63805D964A58F2B858CC3D9327482857C7332567AD5FE82D0A339ECF8EB99C49" },
        { "mode320a", "4A8BC365E6871E1C35521BD4D5346C98B7C66AACBE8D12E352EEA2CAEFE81905" }, { "mode320b", "CDAEE78404A74B8AC0FC3C97EEC757331A8F07353083B277827227D8E800B5AF" },
        { "mode320c", "4A8BC365E6871E1C35521BD4D5346C98B7C66AACBE8D12E352EEA2CAEFE81905" }, { "mode320d", "77B505E4DF82DDD9C3308356F689C0E17A1A901D86335E114C0EC1AF1390F13F" }
    };
    [Theory]
    [MemberData(nameof(Samples))]
    public void SampleBuildsRuns120FramesAndMatchesGolden(string name, string expected)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "ThingVCS7800", "samples"))) root = root.Parent;
        Assert.NotNull(root);
        string source = Path.Combine(root.FullName, "ThingVCS7800", "samples", "src", name);
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var file in Directory.EnumerateFiles(source)) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            var project = new Project(name, folder);
            ManifestSchema.Validate(project.ReadText(Project.ManifestName));
            var built = project.Build(null);
            Assert.True(built.Succeeded, string.Join("\n", built.Messages.Select(m => m.Text)));
            using var session = new WebSession();
            session.Load(project.ReadBytes("game.a78"), name, false);
            for (int i = 0; i < 120; i++) session.Step();
            session.Present();
            Assert.Equal(0, Assert.IsType<Maria>(session.Computer.Board.MariaSocket.Chip).TruncatedLines);
            byte[] frame = session.Frame;
            Assert.Contains(Enumerable.Range(0, frame.Length), i => i % 4 < 3 && frame[i] != 0);
            string hash = Convert.ToHexString(SHA256.HashData(frame));
            Assert.True(hash == expected, name + ": " + hash);
        }
        finally { Directory.Delete(folder, true); }
    }
}
