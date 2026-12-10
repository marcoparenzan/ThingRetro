using System.Text.Json;
namespace ThingVCS7800.Web.Tests;
public sealed class CommodoreEditorSettingsTests
{
    [Fact]
    public void SourcesBasicAndCustomExtensions()
    {
        var defaults = ThingCommodore.Build.EditorSettings.Default;
        Assert.True(defaults.IsSource("game.S"));
        Assert.True(defaults.IsSource("game.a65"));
        Assert.True(defaults.IsBuildSource("game.bas"));
        Assert.False(defaults.IsSource("game.bas"));
        Assert.Equal("asm6502", defaults.Language("game.s"));
        using var doc = JsonDocument.Parse("""{"editor":{"sourceExtensions":[".src"],"startupFile":"src/game.src"}}""");
        var settings = ThingCommodore.Build.EditorSettings.FromManifest(doc.RootElement);
        Assert.True(settings.IsSource("game.src"));
        Assert.False(settings.IsSource("game.asm"));
        Assert.Equal("src/game.src", settings.StartupFile);
    }
    [Theory]
    [InlineData("{\"editor\":{\"startupFile\":\"../game.s\"}}")]
    [InlineData("{\"editor\":{\"sourceExtensions\":[\"s\"]}}")]
    public void InvalidConfigurationIsRejected(string json)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.Throws<InvalidDataException>(() => ThingCommodore.Build.EditorSettings.FromManifest(doc.RootElement));
    }
}
