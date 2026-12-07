using Microsoft.Extensions.Configuration;
namespace ThingVCS7800.Web.Tests;
public sealed class CommodoreImportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExternalSourceRegistersInPlaceAndPreservesManifest(bool c65)
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            string folder = Path.Combine(root, "external");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "game.s"), "; untouched");
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Studio:ProjectsFolder"] = Path.Combine(root, "projects") }).Build();
            string manifest;
            if (c65)
            {
                var store = new Thing65.WebStudio.ProjectStore(config);
                var project = store.ImportFolder("external", folder, "game.s");
                Assert.Equal(folder, new Thing65.WebStudio.ProjectStore(config).Open("external").Folder);
                Assert.Single(store.List());
                Assert.Throws<IOException>(() => store.ImportFolder("duplicate", folder, "game.s"));
                store.ImportFolder("alias", folder, null);
                manifest = project.ReadText(Thing65.WebStudio.Project.ManifestName);
            }
            else
            {
                var store = new Thing64.WebStudio.ProjectStore(config);
                var project = store.ImportFolder("external", folder, "game.s");
                Assert.Equal(folder, new Thing64.WebStudio.ProjectStore(config).Open("external").Folder);
                Assert.Single(store.List());
                Assert.Throws<IOException>(() => store.ImportFolder("duplicate", folder, "game.s"));
                store.ImportFolder("alias", folder, null);
                manifest = project.ReadText(Thing64.WebStudio.Project.ManifestName);
            }
            Assert.Contains("game.s", manifest);
            Assert.Equal("; untouched", File.ReadAllText(Path.Combine(folder, "game.s")));
            Assert.False(Directory.Exists(Path.Combine(root, "projects", "external")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
