using Microsoft.Extensions.Configuration;
using ThingVCS7800.WebStudio;
namespace ThingVCS7800.Web.Tests;
public sealed class ExternalProjectTests
{
    [Fact]
    public void RegistrationPersistsWithoutCopyingAndCreatesOptionalManifest()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            string external = Path.Combine(root, "external");
            Directory.CreateDirectory(external);
            File.WriteAllText(Path.Combine(external, "game.s"), "; original");
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Studio:ProjectsFolder"] = Path.Combine(root, "projects") }).Build();
            var store = new ProjectStore(config);
            var project = store.ImportFolder("game", external, "game.s");
            Assert.Equal(Path.GetFullPath(external), project.Folder);
            Assert.Equal(project.Folder, new ProjectStore(config).Open("game").Folder);
            Assert.Equal("; original", project.ReadText("game.s"));
            Assert.Contains("game.s", project.ReadText(Project.ManifestName));
            Assert.Single(store.List());
            Assert.False(Directory.Exists(Path.Combine(store.Root, "game")));
            Assert.Throws<IOException>(() => store.ImportFolder("game", external, null));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
