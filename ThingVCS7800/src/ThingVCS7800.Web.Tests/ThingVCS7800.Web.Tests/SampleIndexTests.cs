using ThingVCS7800.WebStudio;

namespace ThingVCS7800.Web.Tests;

public sealed class SampleIndexTests
{
    [Theory]
    [InlineData("../outside/thingvcs7800.json")]
    [InlineData("src/test/other.json")]
    public void RejectsUnconfinedManifest(string entry)
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string file = Path.Combine(folder, "samples.json");
            File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new { samples = new[] { entry } }));
            Assert.Throws<InvalidDataException>(() => SampleProjects.Read(file));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void ReadsSampleDirectoriesAndRejectsDuplicates()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string file = Path.Combine(folder, "samples.json");
            File.WriteAllText(file, "{\"samples\":[\"src/test/thingvcs7800.json\"]}");
            Assert.Equal("test", Assert.Single(SampleProjects.Read(file)).Name);
            File.WriteAllText(file, "{\"samples\":[\"src/test/thingvcs7800.json\",\"src/test/thingvcs7800.json\"]}");
            Assert.Throws<InvalidDataException>(() => SampleProjects.Read(file));
        }
        finally { Directory.Delete(folder, true); }
    }
}
